import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { GlobalWorkerOptions, getDocument } from 'pdfjs-dist'
import workerSource from 'pdfjs-dist/build/pdf.worker.min.mjs?url'
import {
  apiBlobRequestWithSession,
  apiRequestWithSession,
  type Company,
  type ClientContract,
  type FinancialCycle,
  type InvoiceImport,
  type InvoiceImportSummary,
  type Party,
} from './api'

GlobalWorkerOptions.workerSrc = workerSource

type Props = {
  token: string
  companies: Company[]
  onUnauthorized: () => void
}

type InvoiceDraft = {
  companyId: string
  clientId: string
  description: string
  reference: string
  competence: string
  issuedOn: string
  expectedReceiptDate: string
  grossAmount: string
  withheldAmount: string
  notes: string
}

const today = () => new Date().toISOString().slice(0, 10)
const date = new Intl.DateTimeFormat('pt-BR')

function blankDraft(companyId: string): InvoiceDraft {
  return {
    companyId,
    clientId: '',
    description: '',
    reference: '',
    competence: today(),
    issuedOn: '',
    expectedReceiptDate: today(),
    grossAmount: '',
    withheldAmount: '0',
    notes: '',
  }
}

function friendlyError(error: unknown) {
  return error instanceof Error ? error.message : 'Não foi possível concluir a operação.'
}

function findSuggestion(text: string, pattern: RegExp) {
  const match = pattern.exec(text)
  return match?.[1]?.replace(/\s+/g, ' ').trim() ?? ''
}

function parseBrazilianDate(value?: string | null) {
  if (!value) return ''
  const match = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(value)
  return match ? `${match[3]}-${match[2]}-${match[1]}` : ''
}

function parseBrazilianAmount(value?: string | null) {
  if (!value) return ''
  const parsed = Number(value.replace(/\./g, '').replace(',', '.'))
  return Number.isFinite(parsed) ? parsed.toFixed(2) : ''
}

function parseClosingCompetence(text: string) {
  const match = /compet(?:e|ê)ncia(?:\s+das\s+horas)?\s*:?\s*(\d{2})\/(\d{4})/i.exec(text)
  return match ? `${match[2]}-${match[1]}-01` : ''
}

function parseClosingReceiptDate(text: string) {
  const match = /pagamento\s*:?\s*(?:dia\s+\d+\s*[-–]\s*)?(\d{2})\/(\d{2})\/(\d{4})/i.exec(text)
    ?? /condi(?:ç|c)ão\s+de\s+pagamento.*?(\d{2})\/(\d{2})\/(\d{4})/i.exec(text)
  return match ? `${match[3]}-${match[2]}-${match[1]}` : ''
}

function parseClosingAmount(text: string) {
  const match = /total\s+do\s+pedido\s+[\d.]+,\d{2}\s+R?\$?\s*([\d.]+,\d{2})/i.exec(text)
    ?? /valor\s+total\s*:?\s*R?\$?\s*([\d.]+,\d{2})/i.exec(text)
  return parseBrazilianAmount(match?.[1])
}

function parseHoursForBeneficiary(text: string, name: string) {
  const pattern = new RegExp(`${name}.*?(\\d{1,4},\\d{2})\\s+\\d{1,3},\\d{2}\\s+R?\\$`, 'gi')
  return [...text.matchAll(pattern)].reduce((total, match) => total + Number.parseFloat(match[1].replace('.', '').replace(',', '.')), 0)
}

export function InvoiceImportPage({ token, companies, onUnauthorized }: Props) {
  const [clients, setClients] = useState<Party[]>([])
  const [contracts, setContracts] = useState<ClientContract[]>([])
  const [imports, setImports] = useState<InvoiceImportSummary[]>([])
  const [file, setFile] = useState<File | null>(null)
  const [filePreviewUrl, setFilePreviewUrl] = useState('')
  const [activeImport, setActiveImport] = useState<InvoiceImport | null>(null)
  const [draft, setDraft] = useState<InvoiceDraft>(() => blankDraft(companies.find((x) => x.active)?.id ?? ''))
  const [loading, setLoading] = useState(true)
  const [processingPdf, setProcessingPdf] = useState(false)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [success, setSuccess] = useState('')
  const [closingPreview, setClosingPreview] = useState<FinancialCycle | null>(null)
  const [previewingClosing, setPreviewingClosing] = useState(false)
  const [showText, setShowText] = useState(false)
  const fileInput = useRef<HTMLInputElement>(null)
  const closingPreviewRef = useRef<HTMLDivElement>(null)

  const loadImports = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      const [importList, clientList, contractList] = await Promise.all([
        apiRequestWithSession<InvoiceImportSummary[]>('/api/invoice-imports', token, onUnauthorized),
        apiRequestWithSession<Party[]>('/api/clients?active=true', token, onUnauthorized),
        apiRequestWithSession<ClientContract[]>('/api/contracts', token, onUnauthorized),
      ])
      setImports(importList)
      setClients(clientList)
      setContracts(contractList)
    } catch (requestError) {
      setError(friendlyError(requestError))
    } finally {
      setLoading(false)
    }
  }, [onUnauthorized, token])

  useEffect(() => { void loadImports() }, [loadImports])

  useEffect(() => {
    if (closingPreview) closingPreviewRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }, [closingPreview])

  useEffect(() => {
    if (!file) {
      setFilePreviewUrl('')
      return
    }
    const url = URL.createObjectURL(file)
    setFilePreviewUrl(url)
    return () => URL.revokeObjectURL(url)
  }, [file])

  async function extractPdfText(selectedFile: File) {
    const loadingTask = getDocument({ data: await selectedFile.arrayBuffer() })
    try {
      const document = await loadingTask.promise
      if (document.numPages > 50) {
        throw new Error('O PDF deve conter no máximo 50 páginas.')
      }

      const pages: string[] = []
      for (let pageNumber = 1; pageNumber <= document.numPages; pageNumber += 1) {
        const page = await document.getPage(pageNumber)
        const content = await page.getTextContent()
        const pageText = content.items
          .map((item) => 'str' in item && typeof item.str === 'string' ? item.str : '')
          .filter(Boolean)
          .join(' ')
        pages.push(pageText)
      }
      return { text: pages.join('\n').slice(0, 50000), pageCount: pages.length }
    } finally {
      await loadingTask.destroy()
    }
  }

  function applyImport(invoiceImport: InvoiceImport) {
    setActiveImport(invoiceImport)
    const description = invoiceImport.suggestedServiceDescription ??
      findSuggestion(invoiceImport.extractedText, /(?:discrimina[cç][aã]o dos servi[cç]os|descri[cç][aã]o dos servi[cç]os)\s*:?\s*(.{2,200}?)(?=\s+(?:c[oó]digo|valor|ISS|tomador|prestador|reten[cç][aã]o)\b|$)/i)
    const isPurchaseOrder = /pedido\s+de\s+compra|PCS[-\s]/i.test(invoiceImport.extractedText)
    const dateSuggestion = parseBrazilianDate(invoiceImport.suggestedIssueDate)
    const competenceSuggestion = isPurchaseOrder
      ? parseClosingCompetence(invoiceImport.extractedText)
      : dateSuggestion
    const amountSuggestion = isPurchaseOrder
      ? parseClosingAmount(invoiceImport.extractedText)
      : parseBrazilianAmount(invoiceImport.suggestedGrossAmount)
    setDraft({
      ...blankDraft(companies.find((x) => x.active)?.id ?? ''),
      reference: invoiceImport.suggestedNumber ?? '',
      description,
      competence: competenceSuggestion || today(),
      issuedOn: dateSuggestion,
      expectedReceiptDate: isPurchaseOrder ? parseClosingReceiptDate(invoiceImport.extractedText) || today() : today(),
      grossAmount: amountSuggestion,
      notes: '',
    })
    setSuccess('')
    setFormError('')
  }

  async function previewClosing() {
    if (!activeImport) return
    setPreviewingClosing(true)
    setFormError('')
    try {
      const normalizedText = activeImport.extractedText.replace(/\s+/g, ' ')
      const contract = contracts.find((item) => item.status === 'Active' && /cetrel/i.test(`${item.clientName} ${item.name}`))
      if (!contract) throw new Error('Não encontrei um contrato ativo da Cetrel.')
      const competence = new Date(`${draft.competence}T00:00:00`)
      const schedule = contract.receiptSchedules.find((item) =>
        item.effectiveFrom <= draft.competence && (!item.effectiveTo || item.effectiveTo >= draft.competence),
      ) ?? contract.receiptSchedules[0]
      if (!schedule) throw new Error('O contrato da Cetrel não possui regra de recebimento.')

      const lineInputs = contract.lines.filter((line) => line.active && line.amountType === 'Hours').map((line) => {
        const beneficiaryName = line.name.replace(/^linha\s+/i, '').trim()
        const hours = parseHoursForBeneficiary(normalizedText, beneficiaryName)
        if (hours <= 0) throw new Error(`Não consegui identificar as horas da linha ${line.name}.`)
        return { contractLineId: line.id, hours, amount: null }
      })

      const result = await apiRequestWithSession<FinancialCycle>('/api/financial-cycles/draft/preview', token, onUnauthorized, {
        method: 'POST',
        body: JSON.stringify({
          year: competence.getFullYear(),
          month: competence.getMonth() + 1,
          contractId: contract.id,
          receiptScheduleId: schedule.id,
          receivedAmount: Number(draft.grossAmount),
          receivedOn: draft.expectedReceiptDate,
          lineInputs,
          payments: [],
          notes: `Prévia gerada do documento ${draft.reference || activeImport.fileName}.`,
        }),
      })
      setClosingPreview(result)
      setSuccess('Prévia do fechamento da Cetrel gerada. Nada foi gravado no financeiro.')
    } catch (requestError) {
      setFormError(friendlyError(requestError))
    } finally {
      setPreviewingClosing(false)
    }
  }

  async function uploadPdf(event: FormEvent) {
    event.preventDefault()
    if (!file) {
      setError('Selecione uma NFS-e em PDF.')
      return
    }
    if (file.size > 10 * 1024 * 1024) {
      setError('O arquivo deve ter no máximo 10 MB.')
      return
    }

    setProcessingPdf(true)
    setError('')
    setSuccess('')
    setFormError('')
    try {
      const { text, pageCount } = await extractPdfText(file)
      const formData = new FormData()
      formData.append('file', file)
      formData.append('extractedText', text)
      formData.append('pageCount', String(pageCount))
      const invoiceImport = await apiRequestWithSession<InvoiceImport>(
        '/api/invoice-imports',
        token,
        onUnauthorized,
        { method: 'POST', body: formData },
      )
      applyImport(invoiceImport)
      if (!text.trim()) {
        setSuccess('PDF salvo. Não há texto selecionável; preencha os dados manualmente e confira o documento.')
      } else {
        setSuccess('PDF lido localmente. Confira os campos sugeridos antes de importar a receita.')
      }
      setFile(null)
      if (fileInput.current) fileInput.current.value = ''
      await loadImports()
    } catch (requestError) {
      setError(friendlyError(requestError))
    } finally {
      setProcessingPdf(false)
    }
  }

  async function openReview(id: string) {
    setError('')
    setFormError('')
    setSuccess('')
    try {
      const invoiceImport = await apiRequestWithSession<InvoiceImport>(
        `/api/invoice-imports/${id}`,
        token,
        onUnauthorized,
      )
      applyImport(invoiceImport)
    } catch (requestError) {
      setError(friendlyError(requestError))
    }
  }

  async function downloadPdf(id: string, fileName: string) {
    setError('')
    try {
      const blob = await apiBlobRequestWithSession(
        `/api/invoice-imports/${id}/file`,
        token,
        onUnauthorized,
      )
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = fileName
      link.click()
      URL.revokeObjectURL(url)
    } catch (requestError) {
      setError(friendlyError(requestError))
    }
  }

  async function confirmImport(event: FormEvent) {
    event.preventDefault()
    if (!activeImport) return

    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<InvoiceImportSummary>(
        `/api/invoice-imports/${activeImport.id}/confirm`,
        token,
        onUnauthorized,
        {
          method: 'POST',
          body: JSON.stringify({
            companyId: draft.companyId,
            clientId: draft.clientId,
            description: draft.description,
            reference: draft.reference || null,
            competence: draft.competence,
            issuedOn: draft.issuedOn || null,
            expectedReceiptDate: draft.expectedReceiptDate,
            grossAmount: Number(draft.grossAmount),
            withheldAmount: Number(draft.withheldAmount || 0),
            notes: draft.notes || null,
          }),
        },
      )
      setActiveImport(null)
      setDraft(blankDraft(companies.find((x) => x.active)?.id ?? ''))
      setSuccess('Nota fiscal importada e receita registrada com sucesso.')
      await loadImports()
    } catch (requestError) {
      setFormError(friendlyError(requestError))
    } finally {
      setSaving(false)
    }
  }

  const pendingImports = imports.filter((item) => item.status === 'Review')
  const isClosingDocument = activeImport ? /pedido\s+de\s+compra|PCS[-\s]/i.test(activeImport.extractedText) : false
  const importStage = closingPreview ? 3 : activeImport ? 2 : 1

  return (
    <>
      <header className="page-heading">
        <div>
          <p className="eyebrow">FINANCEIRO · DOCUMENTOS</p>
          <h1>Importar documento</h1>
          <p className="page-lead">O PDF é processado neste dispositivo. Revise os dados extraídos antes de criar a receita.</p>
        </div>
      </header>
      {error && <p className="alert alert-error" role="alert">{error}</p>}
      {success && <p className="alert alert-success" role="status">{success}</p>}

      <nav className="import-flow-steps" aria-label="Etapas da importação">
        {['Importar', 'Revisar', 'Prévia'].map((label, index) => <div className={`import-flow-step ${importStage === index + 1 ? 'active' : importStage > index + 1 ? 'done' : ''}`} key={label}><span>{importStage > index + 1 ? '✓' : index + 1}</span><strong>{label}</strong><small>{index === 0 ? 'Escolha o documento' : index === 1 ? 'Confira os dados extraídos' : 'Veja o impacto antes de gravar'}</small></div>)}
      </nav>

      <div className="import-layout">
        <section className="panel import-panel">
          <div className="panel-header">
            <div><h2>Nova importação</h2><p>PDF pesquisável · até 10 MB e 50 páginas</p></div>
            <span className="secure-label"><span aria-hidden="true">⌑</span> Processamento local</span>
          </div>
          <form onSubmit={uploadPdf}>
            <div className={`upload-zone${file ? ' upload-selected' : ''}`}>
              <input
                ref={fileInput}
                type="file"
                accept="application/pdf,.pdf"
                onChange={(event) => {
                  setFile(event.target.files?.[0] ?? null)
                  setActiveImport(null)
                  setClosingPreview(null)
                  setError('')
                }}
              />
              <div className="upload-symbol" aria-hidden="true">PDF</div>
              <strong>{file ? file.name : 'Selecione uma nota fiscal de serviço'}</strong>
              <span>{file ? `${(file.size / (1024 * 1024)).toFixed(2)} MB` : 'Arraste ou escolha um arquivo PDF (máx. 10 MB)'}</span>
              {filePreviewUrl && <a className="text-button" href={filePreviewUrl} target="_blank" rel="noreferrer">Visualizar PDF selecionado</a>}
              <button type="button" className="button button-outline" onClick={() => fileInput.current?.click()}>
                Escolher PDF
              </button>
            </div>
            <p className="inline-hint">O texto é extraído localmente no navegador. PDFs digitalizados sem texto podem ser cadastrados manualmente após o envio seguro ao servidor.</p>
            <button type="submit" className="button button-primary import-submit" disabled={!file || processingPdf}>
              {processingPdf ? 'Lendo documento...' : 'Ler e revisar documento'}
            </button>
          </form>
        </section>

        <section className="panel import-history-panel">
          <div className="panel-header">
            <div><h2>Importações recentes</h2><p>Rascunhos podem ser retomados; PDFs já importados não são duplicados.</p></div>
            <span className="count-pill">{pendingImports.length} para revisar</span>
          </div>
          <div className="import-list">
            {loading ? <p className="empty-row">Carregando importações...</p> : imports.length === 0 ? (
              <p className="empty-row">Nenhum PDF importado ainda.</p>
            ) : imports.slice(0, 8).map((item) => (
              <article className="import-list-item" key={item.id}>
                <div className="document-icon" aria-hidden="true">PDF</div>
                <div className="import-list-copy">
                  <strong>{item.fileName}</strong>
                  <span>{date.format(new Date(item.createdAt))} · {item.pageCount} pág.</span>
                </div>
                <span className={`tag ${item.status === 'Imported' ? 'tag-green' : 'tag-amber'}`}>
                  {item.status === 'Imported' ? 'Importada' : 'Revisar'}
                </span>
                <div className="row-actions">
                  {item.status === 'Review' && <button className="text-button" onClick={() => void openReview(item.id)}>Retomar</button>}
                  <button className="icon-button" aria-label={`Baixar ${item.fileName}`} title="Baixar PDF"
                    onClick={() => void downloadPdf(item.id, item.fileName)}>↓</button>
                </div>
              </article>
            ))}
          </div>
        </section>
      </div>

      {activeImport && (
        <section className="panel review-panel">
          <div className="panel-header">
            <div><p className="eyebrow">REVISÃO OBRIGATÓRIA</p><h2>{activeImport.fileName}</h2>
              <p>As sugestões são automáticas. Confira cada campo com a nota original.</p></div>
            <div className="review-actions">
              <button className="button button-outline button-small" onClick={() => void downloadPdf(activeImport.id, activeImport.fileName)}>Baixar original</button>
              <button className="button button-quiet button-small" onClick={() => setActiveImport(null)}>Fechar</button>
            </div>
          </div>
          {!activeImport.extractedText.trim() && (
            <p className="alert alert-warning">Não foi possível extrair texto desta nota. O PDF pode ser uma imagem digitalizada; preencha os dados manualmente.</p>
          )}
          {isClosingDocument && (
            <div className="closing-document-banner">
              <span className="closing-document-icon" aria-hidden="true">↗</span>
              <div><strong>Documento de fechamento identificado</strong><p>Este pedido será usado para calcular a prévia da Cetrel. Nenhuma receita ou movimentação de caixa será criada nesta etapa.</p></div>
              <span className="status status-partial">Somente prévia</span>
            </div>
          )}
          {isClosingDocument && <p className="closing-form-note">A prévia usa automaticamente o contrato ativo da Cetrel e a regra de recebimento cadastrada. Confira somente competência, valor e data prevista.</p>}
          <form onSubmit={confirmImport}>
            <div className="form-grid">
              <label>Empresa<select value={draft.companyId} onChange={(event) => setDraft({ ...draft, companyId: event.target.value })} required>
                <option value="">Selecione</option>{companies.filter((item) => item.active).map((item) =>
                  <option value={item.id} key={item.id}>{item.name}</option>)}
              </select></label>
              <label>Cliente / tomador<select value={draft.clientId} onChange={(event) => setDraft({ ...draft, clientId: event.target.value })} required>
                <option value="">Selecione</option>{clients.filter((item) => item.active).map((item) =>
                  <option value={item.id} key={item.id}>{item.name}</option>)}
              </select></label>
              <label className="field-span">Descrição do serviço<input value={draft.description} onChange={(event) => setDraft({ ...draft, description: event.target.value })} required minLength={2} maxLength={200} /></label>
              <label>Número da NFS-e / referência<input value={draft.reference} onChange={(event) => setDraft({ ...draft, reference: event.target.value })} maxLength={80} /></label>
              <label>Competência<input type="date" value={draft.competence} onChange={(event) => setDraft({ ...draft, competence: event.target.value })} required /></label>
              <label>Data de emissão<input type="date" value={draft.issuedOn} onChange={(event) => setDraft({ ...draft, issuedOn: event.target.value })} /></label>
              <label>Recebimento previsto<input type="date" value={draft.expectedReceiptDate} onChange={(event) => setDraft({ ...draft, expectedReceiptDate: event.target.value })} required /></label>
              <label>Valor bruto<input type="number" value={draft.grossAmount} onChange={(event) => setDraft({ ...draft, grossAmount: event.target.value })} min="0.01" step="0.01" required /></label>
              <label>Retenções<input type="number" value={draft.withheldAmount} onChange={(event) => setDraft({ ...draft, withheldAmount: event.target.value })} min="0" step="0.01" required /></label>
              <label className="field-span">Observações<input value={draft.notes} onChange={(event) => setDraft({ ...draft, notes: event.target.value })} maxLength={1000} /></label>
            </div>
            <div className="text-preview">
              <button type="button" className="text-button" aria-expanded={showText} onClick={() => setShowText(!showText)}>
                {showText ? 'Ocultar texto extraído' : 'Conferir texto extraído'}
              </button>
              {showText && <pre>{activeImport.extractedText || 'Nenhum texto pesquisável foi encontrado no PDF.'}</pre>}
            </div>
            {formError && <p className="alert alert-error" role="alert">{formError}</p>}
            <div className="review-submit">
              <span>Ao confirmar, a receita e o vínculo com o PDF serão salvos juntos.</span>
              <button
                type={isClosingDocument ? 'button' : 'submit'}
                className="button button-primary"
                disabled={saving || previewingClosing}
                onClick={isClosingDocument ? () => void previewClosing() : undefined}
              >
                {isClosingDocument ? (previewingClosing ? 'Calculando prévia...' : 'Gerar prévia do fechamento') : saving ? 'Importando...' : 'Confirmar e criar receita'}
              </button>
            </div>
          </form>
          {closingPreview && (
            <div className="closing-preview-card" ref={closingPreviewRef}>
              <div><p className="eyebrow">PRÉVIA DO FECHAMENTO</p><h3>{closingPreview.clientName} · {closingPreview.competence.slice(0, 7)}</h3></div>
              <div className="closing-preview-summary">
                <span>Previsto <strong>{new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(closingPreview.expectedGrossAmount ?? 0)}</strong></span>
                <span>Recebido <strong>{new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(closingPreview.receivedAmount)}</strong></span>
                <span>Sobra <strong>{new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(closingPreview.ownerRemainder ?? 0)}</strong></span>
              </div>
              {closingPreview.pendingItems.length > 0 && <p className="alert alert-warning">Pendências: {closingPreview.pendingItems.join(' ')}</p>}
              <p className="inline-hint">Prévia calculada em modo transacional. O ciclo ainda não foi aprovado nem lançado no caixa.</p>
            </div>
          )}
        </section>
      )}
    </>
  )
}
