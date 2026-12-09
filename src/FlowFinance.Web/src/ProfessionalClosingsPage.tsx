import { Fragment, useCallback, useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import {
  apiRequestWithSession,
  type Professional,
  type ProfessionalClosing,
  type ProfessionalRule,
} from './api'

type Props = {
  token: string
  onUnauthorized: () => void
}

type LineDraft = {
  type: 'Hours' | 'Project' | 'Additional' | 'Deduction'
  description: string
  compensationRuleId: string
  quantity: string
  unitAmount: string
  justification: string
}

const today = () => new Date().toISOString().slice(0, 10)
const money = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const date = new Intl.DateTimeFormat('pt-BR')
const monthNames = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
]

function errorMessage(error: unknown) {
  return error instanceof Error ? error.message : 'Não foi possível concluir a operação.'
}

function blankLine(type: LineDraft['type'] = 'Hours'): LineDraft {
  return {
    type,
    description: '',
    compensationRuleId: '',
    quantity: '1',
    unitAmount: '',
    justification: '',
  }
}

function statusLabel(status: string) {
  if (status === 'Draft') return 'Em preparação'
  if (status === 'Approved') return 'Aprovado'
  if (status === 'Paid') return 'Pago'
  return status
}

function lineLabel(type: string) {
  switch (type) {
    case 'MonthlyFixed': return 'Fixo mensal'
    case 'Benefit': return 'Benefício'
    case 'Hours': return 'Horas'
    case 'Project': return 'Projeto'
    case 'Additional': return 'Adicional'
    case 'Deduction': return 'Desconto'
    default: return type
  }
}

export function ProfessionalClosingsPage({ token, onUnauthorized }: Props) {
  const now = new Date()
  const [year, setYear] = useState(now.getFullYear())
  const [month, setMonth] = useState(now.getMonth() + 1)
  const [closings, setClosings] = useState<ProfessionalClosing[]>([])
  const [professionals, setProfessionals] = useState<Professional[]>([])
  const [loading, setLoading] = useState(true)
  const [generating, setGenerating] = useState(false)
  const [error, setError] = useState('')
  const [actionError, setActionError] = useState('')
  const [expandedId, setExpandedId] = useState('')
  const [lineFor, setLineFor] = useState<ProfessionalClosing | null>(null)
  const [lineDraft, setLineDraft] = useState<LineDraft>(blankLine())
  const [lineRequestId, setLineRequestId] = useState('')
  const [paymentFor, setPaymentFor] = useState<ProfessionalClosing | null>(null)
  const [paymentRequestId, setPaymentRequestId] = useState('')
  const [paymentAmount, setPaymentAmount] = useState('')
  const [paymentDate, setPaymentDate] = useState(today())
  const [paymentNotes, setPaymentNotes] = useState('')
  const [approveFor, setApproveFor] = useState<ProfessionalClosing | null>(null)
  const [saving, setSaving] = useState(false)

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    const query = `year=${year}&month=${month}`
    try {
      const [closingData, professionalData] = await Promise.all([
        apiRequestWithSession<ProfessionalClosing[]>(`/api/professional-closings?${query}`, token, onUnauthorized),
        apiRequestWithSession<Professional[]>('/api/professionals?active=true', token, onUnauthorized),
      ])
      setClosings(closingData)
      setProfessionals(professionalData)
    } catch (requestError) {
      setError(errorMessage(requestError))
    } finally {
      setLoading(false)
    }
  }, [month, onUnauthorized, token, year])

  useEffect(() => { void load() }, [load])

  const totals = useMemo(() => ({
    calculated: closings.reduce((sum, closing) => sum + closing.calculatedAmount, 0),
    approved: closings.reduce((sum, closing) => sum + (closing.approvedAmount ?? 0), 0),
    paid: closings.reduce((sum, closing) => sum + closing.paidAmount, 0),
    pending: closings.reduce((sum, closing) => sum + closing.pendingAmount, 0),
  }), [closings])

  async function generateClosings() {
    setGenerating(true)
    setError('')
    try {
      setClosings(await apiRequestWithSession<ProfessionalClosing[]>(
        '/api/professional-closings/generate',
        token,
        onUnauthorized,
        { method: 'POST', body: JSON.stringify({ year, month }) },
      ))
    } catch (requestError) {
      setError(errorMessage(requestError))
    } finally {
      setGenerating(false)
    }
  }

  function openLine(closing: ProfessionalClosing, type: LineDraft['type'] = 'Hours') {
    setLineFor(closing)
    setLineDraft(blankLine(type))
    setLineRequestId(crypto.randomUUID())
    setActionError('')
  }

  function availableRules(closing: ProfessionalClosing, type: LineDraft['type']): ProfessionalRule[] {
    const professional = professionals.find((item) => item.id === closing.professionalId)
    const targetType = type === 'Hours' ? 'Hourly' : type
    const period = `${closing.year}-${String(closing.month).padStart(2, '0')}-`
    const periodStart = `${period}01`
    const periodEnd = `${period}${new Date(closing.year, closing.month, 0).getDate()}`
    return professional?.rules.filter((rule) =>
      rule.type === targetType &&
      rule.effectiveFrom <= periodEnd &&
      (!rule.effectiveTo || rule.effectiveTo >= periodStart)) ?? []
  }

  async function saveLine(event: FormEvent) {
    event.preventDefault()
    if (!lineFor) return
    setSaving(true)
    setActionError('')
    try {
      const updated = await apiRequestWithSession<ProfessionalClosing>(
        `/api/professional-closings/${lineFor.id}/lines`,
        token,
        onUnauthorized,
        {
          method: 'POST',
          body: JSON.stringify({
            ...lineDraft,
            compensationRuleId: lineDraft.compensationRuleId || null,
            quantity: Number(lineDraft.quantity),
            unitAmount: Number(lineDraft.unitAmount),
            justification: lineDraft.justification || null,
            requestId: lineRequestId,
          }),
        },
      )
      setClosings((current) => current.map((closing) => closing.id === updated.id ? updated : closing))
      setLineFor(null)
    } catch (requestError) {
      setActionError(errorMessage(requestError))
    } finally {
      setSaving(false)
    }
  }

  async function approveClosing() {
    if (!approveFor) return
    setSaving(true)
    setActionError('')
    try {
      const updated = await apiRequestWithSession<ProfessionalClosing>(
        `/api/professional-closings/${approveFor.id}/approve`,
        token,
        onUnauthorized,
        { method: 'POST' },
      )
      setClosings((current) => current.map((closing) => closing.id === updated.id ? updated : closing))
      setApproveFor(null)
    } catch (requestError) {
      setActionError(errorMessage(requestError))
    } finally {
      setSaving(false)
    }
  }

  function openPayment(closing: ProfessionalClosing) {
    setPaymentFor(closing)
    setPaymentRequestId(crypto.randomUUID())
    setPaymentAmount(closing.pendingAmount.toFixed(2))
    setPaymentDate(today())
    setPaymentNotes('')
    setActionError('')
  }

  async function savePayment(event: FormEvent) {
    event.preventDefault()
    if (!paymentFor) return
    setSaving(true)
    setActionError('')
    try {
      const updated = await apiRequestWithSession<ProfessionalClosing>(
        `/api/professional-closings/${paymentFor.id}/payments`,
        token,
        onUnauthorized,
        {
          method: 'POST',
          body: JSON.stringify({
            amount: Number(paymentAmount),
            paidOn: paymentDate,
            notes: paymentNotes || null,
            requestId: paymentRequestId,
          }),
        },
      )
      setClosings((current) => current.map((closing) => closing.id === updated.id ? updated : closing))
      setPaymentFor(null)
    } catch (requestError) {
      setActionError(errorMessage(requestError))
    } finally {
      setSaving(false)
    }
  }

  function updateLineType(type: LineDraft['type']) {
    setLineDraft({ ...blankLine(type), description: lineDraft.description })
  }

  function updateRule(ruleId: string) {
    const rule = lineFor ? availableRules(lineFor, lineDraft.type).find((item) => item.id === ruleId) : undefined
    setLineDraft({
      ...lineDraft,
      compensationRuleId: ruleId,
      unitAmount: rule ? rule.amount.toString() : lineDraft.unitAmount,
      description: rule ? rule.name : lineDraft.description,
    })
  }

  return (
    <>
      <header className="page-heading">
        <div>
          <p className="eyebrow">EQUIPE · FOLHA</p>
          <h1>Fechamento mensal</h1>
          <p className="page-lead">Regras, memória de cálculo, aprovação e pagamentos em um só lugar.</p>
        </div>
        <button className="button button-primary" onClick={() => void generateClosings()}
          disabled={generating || loading || professionals.length === 0}>
          {generating ? 'Gerando...' : 'Gerar fechamentos'}
        </button>
      </header>

      <section className="panel period-panel">
        <div className="period-heading">
          <div><p className="eyebrow">COMPETÊNCIA</p><h2>{monthNames[month - 1]} de {year}</h2></div>
          <div className="period-controls">
            <label>Mês<select value={month} onChange={(event) => setMonth(Number(event.target.value))}>
              {monthNames.map((name, index) => <option value={index + 1} key={name}>{name}</option>)}
            </select></label>
            <label>Ano<input type="number" min="2000" max="2100" value={year} onChange={(event) => setYear(Number(event.target.value))} /></label>
          </div>
        </div>
      </section>

      {error && <p className="alert alert-error" role="alert">{error}</p>}

      <section className="summary-grid summary-four">
        <article className="summary-card"><span>Em preparação</span><strong>{money.format(totals.calculated)}</strong><small>Valor calculado</small></article>
        <article className="summary-card"><span>Aprovado</span><strong>{money.format(totals.approved)}</strong><small>Valor autorizado</small></article>
        <article className="summary-card"><span>Pago</span><strong>{money.format(totals.paid)}</strong><small>Pagamentos registrados</small></article>
        <article className="summary-card summary-accent"><span>Pendente</span><strong>{money.format(totals.pending)}</strong><small>Saldo a pagar</small></article>
      </section>

      <section className="panel">
        <div className="panel-header">
          <div><h2>Fechamentos da competência</h2><p>{closings.length} profissional(is) incluído(s)</p></div>
          <span className="count-pill">{closings.filter((item) => item.status !== 'Paid').length} em aberto</span>
        </div>
        <div className="data-table-wrap">
          <table className="data-table closing-table">
            <thead><tr><th>Profissional</th><th>Prazo</th><th>Calculado</th><th>Aprovado</th><th>Pago</th><th>Pendente</th><th>Status</th><th></th></tr></thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={8} className="empty-row">Carregando fechamentos...</td></tr>
              ) : closings.length === 0 ? (
                <tr><td colSpan={8} className="empty-row">
                  {professionals.length === 0
                    ? 'Cadastre profissionais e regras de remuneração para iniciar.'
                    : 'Nenhum fechamento criado. Gere os fechamentos para esta competência.'}
                </td></tr>
              ) : closings.map((closing) => (
                <Fragment key={closing.id}>
                  <tr>
                    <td><strong className="person-name">{closing.professionalName}</strong><small>{closing.contractType}</small></td>
                    <td>{closing.dueDate ? date.format(new Date(`${closing.dueDate}T00:00:00`)) : 'A definir'}<small>{closing.paymentDeadlineDescription}</small></td>
                    <td>{money.format(closing.calculatedAmount)}</td>
                    <td>{closing.approvedAmount == null ? '—' : money.format(closing.approvedAmount)}</td>
                    <td>{money.format(closing.paidAmount)}</td>
                    <td><strong>{money.format(closing.pendingAmount)}</strong></td>
                    <td><span className={`tag ${closing.status === 'Paid' ? 'tag-green' : closing.status === 'Approved' ? 'tag-blue' : 'tag-amber'}`}>
                      {statusLabel(closing.status)}
                    </span></td>
                    <td><div className="row-actions">
                      <button className="text-button" onClick={() => setExpandedId(expandedId === closing.id ? '' : closing.id)}>Memória</button>
                      {closing.status === 'Draft' && <button className="text-button" onClick={() => { setApproveFor(closing); setActionError('') }}>Aprovar</button>}
                      {closing.status === 'Approved' && closing.pendingAmount > 0 &&
                        <button className="text-button" onClick={() => openPayment(closing)}>Pagar</button>}
                    </div></td>
                  </tr>
                  {expandedId === closing.id && (
                    <tr><td colSpan={8} className="expanded-cell">
                      <div className="expanded-heading">
                        <div><strong>Memória de cálculo</strong><small>Fechamento em {date.format(new Date(`${closing.closingDate}T00:00:00`))}</small></div>
                        {closing.status === 'Draft' && (
                          <div className="row-actions">
                            <button className="button button-small button-outline" onClick={() => openLine(closing, 'Hours')}>＋ Horas</button>
                            <button className="button button-small button-outline" onClick={() => openLine(closing, 'Project')}>＋ Projeto</button>
                            <button className="button button-small button-outline" onClick={() => openLine(closing, 'Additional')}>＋ Adicional / desconto</button>
                          </div>
                        )}
                      </div>
                      {closing.lines.length === 0 ? <p className="muted-cell">Sem itens no cálculo.</p> : (
                        <div className="calculation-list">
                          {closing.lines.map((line) => (
                            <div className={`calculation-row ${line.type === 'Deduction' ? 'deduction-row' : ''}`} key={line.id}>
                              <span><b>{lineLabel(line.type)}</b><small>{line.description}</small></span>
                              <span>{line.quantity} × {money.format(line.unitAmount)}</span>
                              <strong>{line.type === 'Deduction' ? '−' : ''}{money.format(line.amount)}</strong>
                              {line.justification && <small className="calculation-note">{line.justification}</small>}
                            </div>
                          ))}
                          <div className="calculation-total"><span>{closing.status === 'Draft' ? 'Total calculado' : 'Valor aprovado'}</span>
                            <strong>{money.format(closing.approvedAmount ?? closing.calculatedAmount)}</strong></div>
                        </div>
                      )}
                      {closing.payments.length > 0 && (
                        <div className="payment-history">
                          <strong>Pagamentos registrados</strong>
                          {closing.payments.map((payment) => (
                            <span key={payment.id}>{date.format(new Date(`${payment.paidOn}T00:00:00`))} · {money.format(payment.amount)}
                              {payment.notes ? ` · ${payment.notes}` : ''}</span>
                          ))}
                        </div>
                      )}
                    </td></tr>
                  )}
                </Fragment>
              ))}
            </tbody>
          </table>
        </div>
        <p className="panel-footnote">O 5º dia útil considera fins de semana e feriados nacionais/bancários; feriados locais ainda não são configurados.</p>
      </section>

      {lineFor && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setLineFor(null)}>
          <section className="dialog" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">MEMÓRIA DE CÁLCULO</p><h2>Novo item · {lineFor.professionalName}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setLineFor(null)}>×</button>
            </div>
            <form onSubmit={saveLine}>
              <label>Tipo
                <select value={lineDraft.type} onChange={(event) => updateLineType(event.target.value as LineDraft['type'])}>
                  <option value="Hours">Horas aprovadas / extra</option><option value="Project">Projeto</option>
                  <option value="Additional">Adicional</option><option value="Deduction">Desconto</option>
                </select>
              </label>
              {availableRules(lineFor, lineDraft.type).length > 0 && (
                <label>Regra de remuneração
                  <select value={lineDraft.compensationRuleId} onChange={(event) => updateRule(event.target.value)}>
                    <option value="">Informar valor neste fechamento</option>
                    {availableRules(lineFor, lineDraft.type).map((rule) => (
                      <option key={rule.id} value={rule.id}>{rule.name} · {money.format(rule.amount)}</option>
                    ))}
                  </select>
                </label>
              )}
              <label>Descrição<input value={lineDraft.description} onChange={(event) => setLineDraft({ ...lineDraft, description: event.target.value })} required minLength={2} maxLength={200} /></label>
              <div className="form-grid">
                <label>{lineDraft.type === 'Hours' ? 'Horas aprovadas' : 'Quantidade'}
                  <input type="number" value={lineDraft.quantity} onChange={(event) => setLineDraft({ ...lineDraft, quantity: event.target.value })}
                    min="0.01" step="0.25" required />
                </label>
                <label>Valor unitário
                  <input type="number" value={lineDraft.unitAmount} onChange={(event) => setLineDraft({ ...lineDraft, unitAmount: event.target.value })}
                    min="0.01" step="0.01" required disabled={Boolean(lineDraft.compensationRuleId)} />
                </label>
              </div>
              <label>Justificativa {lineDraft.type === 'Additional' || lineDraft.type === 'Deduction' ? '(obrigatória)' : '(opcional)'}
                <textarea value={lineDraft.justification} onChange={(event) => setLineDraft({ ...lineDraft, justification: event.target.value })}
                  maxLength={500} required={lineDraft.type === 'Additional' || lineDraft.type === 'Deduction'} rows={3} />
              </label>
              {actionError && <p className="alert alert-error" role="alert">{actionError}</p>}
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setLineFor(null)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>{saving ? 'Salvando...' : 'Adicionar item'}</button>
              </div>
            </form>
          </section>
        </div>
      )}

      {approveFor && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setApproveFor(null)}>
          <section className="dialog dialog-compact" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">APROVAÇÃO</p><h2>Confirmar fechamento?</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setApproveFor(null)}>×</button>
            </div>
            <p className="dialog-copy">O valor de <strong>{money.format(approveFor.calculatedAmount)}</strong> para {approveFor.professionalName} será aprovado. A memória ficará bloqueada para edição; apenas pagamentos poderão ser adicionados.</p>
            {actionError && <p className="alert alert-error" role="alert">{actionError}</p>}
            <div className="dialog-actions">
              <button className="button button-outline" onClick={() => setApproveFor(null)} disabled={saving}>Voltar</button>
              <button className="button button-primary" onClick={() => void approveClosing()} disabled={saving}>{saving ? 'Aprovando...' : 'Aprovar valor'}</button>
            </div>
          </section>
        </div>
      )}

      {paymentFor && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setPaymentFor(null)}>
          <section className="dialog" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">PAGAMENTO</p><h2>Registrar pagamento</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setPaymentFor(null)}>×</button>
            </div>
            <p className="dialog-copy">{paymentFor.professionalName} · saldo pendente de {money.format(paymentFor.pendingAmount)}.</p>
            <form onSubmit={savePayment}>
              <label>Valor pago<input type="number" value={paymentAmount} onChange={(event) => setPaymentAmount(event.target.value)}
                min="0.01" max={paymentFor.pendingAmount} step="0.01" required /></label>
              <label>Data do pagamento<input type="date" value={paymentDate} onChange={(event) => setPaymentDate(event.target.value)} required /></label>
              <label>Observações<textarea value={paymentNotes} onChange={(event) => setPaymentNotes(event.target.value)} maxLength={1000} rows={2} /></label>
              {actionError && <p className="alert alert-error" role="alert">{actionError}</p>}
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setPaymentFor(null)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>{saving ? 'Registrando...' : 'Registrar pagamento'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
    </>
  )
}
