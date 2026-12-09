import { useCallback, useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import {
  apiRequestWithSession,
  type Company,
  type LegacyPaymentReview,
} from './api'

type Props = {
  token: string
  companies: Company[]
  onUnauthorized: () => void
}

type Decision = 'Include' | 'Exclude'

const money = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const date = new Intl.DateTimeFormat('pt-BR')
const monthNames = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
]

function errorMessage(error: unknown) {
  return error instanceof Error ? error.message : 'Não foi possível concluir a operação.'
}

export function LegacyPaymentReviewsPage({ token, companies, onUnauthorized }: Props) {
  const now = new Date()
  const [year, setYear] = useState(now.getFullYear())
  const [month, setMonth] = useState(now.getMonth() + 1)
  const [payments, setPayments] = useState<LegacyPaymentReview[]>([])
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [editing, setEditing] = useState<LegacyPaymentReview | null>(null)
  const [decision, setDecision] = useState<Decision>('Include')
  const [companyId, setCompanyId] = useState('')
  const [matchedExpensePaymentId, setMatchedExpensePaymentId] = useState('')
  const [justification, setJustification] = useState('')

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      const data = await apiRequestWithSession<LegacyPaymentReview[]>(
        `/api/legacy-payment-reviews?year=${year}&month=${month}`,
        token,
        onUnauthorized,
      )
      setPayments(data)
    } catch (requestError) {
      setError(errorMessage(requestError))
    } finally {
      setLoading(false)
    }
  }, [month, onUnauthorized, token, year])

  useEffect(() => { void load() }, [load])

  const totals = useMemo(() => ({
    pending: payments.filter((payment) => payment.status === 'Pending').length,
    included: payments.filter((payment) => payment.status === 'Include').length,
    excluded: payments.filter((payment) => payment.status === 'Exclude').length,
    amountIncluded: payments
      .filter((payment) => payment.status === 'Include')
      .reduce((sum, payment) => sum + payment.amount, 0),
  }), [payments])

  function openReview(payment: LegacyPaymentReview) {
    setEditing(payment)
    setDecision(payment.status === 'Exclude' ? 'Exclude' : 'Include')
    setCompanyId(payment.companyId ?? '')
    setMatchedExpensePaymentId(payment.matchedExpensePaymentId ?? '')
    setJustification(payment.decisionJustification ?? '')
    setError('')
  }

  async function saveReview(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!editing) return
    setSaving(true)
    setError('')
    try {
      const updated = await apiRequestWithSession<LegacyPaymentReview>(
        `/api/legacy-payment-reviews/${editing.professionalPaymentId}`,
        token,
        onUnauthorized,
        {
          method: 'PUT',
          body: JSON.stringify({
            decision,
            companyId: decision === 'Include' ? companyId || null : null,
            matchedExpensePaymentId:
              decision === 'Include' ? matchedExpensePaymentId || null : null,
            justification: justification.trim(),
          }),
        },
      )
      setPayments((current) => current.map((payment) =>
        payment.professionalPaymentId === updated.professionalPaymentId ? updated : payment))
      setEditing(null)
    } catch (requestError) {
      setError(errorMessage(requestError))
    } finally {
      setSaving(false)
    }
  }

  function selectCandidate(value: string) {
    setMatchedExpensePaymentId(value)
    const candidate = editing?.candidates.find((item) => item.expensePaymentId === value)
    if (candidate) setCompanyId(candidate.companyId)
  }

  return (
    <>
      <header className="page-heading">
        <div>
          <p className="eyebrow">EQUIPE · CONFERÊNCIA</p>
          <h1>Pagamentos antigos</h1>
          <p className="page-lead">
            Revise pagamentos profissionais do fechamento legado antes de incluí-los no caixa.
          </p>
        </div>
      </header>

      <section className="panel period-panel">
        <div className="period-heading">
          <div><p className="eyebrow">DATA DO PAGAMENTO</p><h2>{monthNames[month - 1]} de {year}</h2></div>
          <div className="period-controls">
            <label>Mês<select value={month} onChange={(event) => setMonth(Number(event.target.value))}>
              {monthNames.map((name, index) => <option value={index + 1} key={name}>{name}</option>)}
            </select></label>
            <label>Ano<input type="number" min="2000" max="2100" value={year}
              onChange={(event) => setYear(Number(event.target.value))} /></label>
          </div>
        </div>
      </section>

      {error && <p className="alert alert-error" role="alert">{error}</p>}

      <section className="summary-grid summary-four">
        <article className="summary-card"><span>Aguardando revisão</span><strong>{totals.pending}</strong><small>Sem efeito no caixa</small></article>
        <article className="summary-card"><span>Incluídos</span><strong>{totals.included}</strong><small>{money.format(totals.amountIncluded)} no caixa</small></article>
        <article className="summary-card"><span>Excluídos</span><strong>{totals.excluded}</strong><small>Despesa correspondente mantida</small></article>
        <article className="summary-card summary-accent"><span>Pagamentos listados</span><strong>{payments.length}</strong><small>Competência pela data paga</small></article>
      </section>

      <section className="panel">
        <div className="panel-header">
          <div><h2>Pagamentos profissionais registrados</h2><p>Correspondências sugeridas exigem data e valor exatos; nenhuma é aplicada automaticamente.</p></div>
          <span className="count-pill">{totals.pending} pendente(s)</span>
        </div>
        <div className="data-table-wrap">
          <table className="data-table">
            <thead><tr><th>Profissional</th><th>Fechamento</th><th>Data paga</th><th>Valor</th><th>Conferência</th><th>Empresa / despesa vinculada</th><th></th></tr></thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={7} className="empty-row">Carregando pagamentos...</td></tr>
              ) : payments.length === 0 ? (
                <tr><td colSpan={7} className="empty-row">Nenhum pagamento profissional nesta competência.</td></tr>
              ) : payments.map((payment) => {
                const candidate = payment.candidates.find((item) =>
                  item.expensePaymentId === payment.matchedExpensePaymentId)
                return (
                  <tr key={payment.professionalPaymentId}>
                    <td><strong className="person-name">{payment.professionalName}</strong>{payment.notes && <small>{payment.notes}</small>}</td>
                    <td>{monthNames[payment.closingMonth - 1]} de {payment.closingYear}</td>
                    <td>{date.format(new Date(`${payment.paidOn}T00:00:00`))}</td>
                    <td><strong>{money.format(payment.amount)}</strong></td>
                    <td><span className={`tag ${payment.status === 'Include' ? 'tag-green' : payment.status === 'Exclude' ? 'tag-muted' : 'tag-amber'}`}>
                      {payment.status === 'Include' ? 'Incluído' : payment.status === 'Exclude' ? 'Excluído' : 'Pendente'}
                    </span></td>
                    <td>{candidate
                      ? <>{candidate.companyName}<small>{candidate.expenseDescription}</small></>
                      : payment.companyId
                        ? companies.find((company) => company.id === payment.companyId)?.name ?? 'Empresa vinculada'
                        : '—'}</td>
                    <td><button className="text-button" onClick={() => openReview(payment)}>
                      {payment.status === 'Pending' ? 'Revisar' : 'Editar revisão'}
                    </button></td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
        <p className="panel-footnote">
          Ao incluir, o pagamento profissional entra no caixa; se você associar uma despesa candidata,
          essa saída duplicada é omitida. Sem associação, informe a empresa responsável.
        </p>
      </section>

      {editing && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setEditing(null)}>
          <section className="dialog" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">REVISÃO INDIVIDUAL</p><h2>{editing.professionalName}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setEditing(null)}>×</button>
            </div>
            <p className="dialog-copy">
              Pagamento de <strong>{money.format(editing.amount)}</strong> em{' '}
              {date.format(new Date(`${editing.paidOn}T00:00:00`))}. A seleção de uma despesa
              correspondente elimina somente essa duplicidade no fluxo de caixa.
            </p>
            <form onSubmit={saveReview}>
              <label>Decisão
                <select value={decision} onChange={(event) => setDecision(event.target.value as Decision)}>
                  <option value="Include">Incluir o pagamento profissional no caixa</option>
                  <option value="Exclude">Excluir o pagamento profissional do caixa</option>
                </select>
              </label>
              {decision === 'Include' && (
                <>
                  <label>Pagamento de despesa correspondente (opcional)
                    <select value={matchedExpensePaymentId} onChange={(event) => selectCandidate(event.target.value)}>
                      <option value="">Não há despesa correspondente</option>
                      {editing.candidates.map((candidate) => (
                        <option key={candidate.expensePaymentId} value={candidate.expensePaymentId}>
                          {candidate.companyName} · {candidate.expenseDescription} · {money.format(candidate.amount)}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>Empresa do pagamento
                    <select value={companyId} onChange={(event) => setCompanyId(event.target.value)} required>
                      <option value="">Selecione</option>
                      {companies.map((company) => (
                        <option key={company.id} value={company.id}>{company.name}</option>
                      ))}
                    </select>
                  </label>
                  <p className="panel-footnote">
                    Sugestões são pagamentos de despesa com mesma data e valor. A vinculação só acontece após salvar.
                  </p>
                </>
              )}
              <label>Justificativa da decisão
                <textarea value={justification} onChange={(event) => setJustification(event.target.value)}
                  minLength={2} maxLength={1000} rows={3} required />
              </label>
              {error && <p className="alert alert-error" role="alert">{error}</p>}
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setEditing(null)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>
                  {saving ? 'Salvando...' : 'Salvar revisão'}
                </button>
              </div>
            </form>
          </section>
        </div>
      )}
    </>
  )
}
