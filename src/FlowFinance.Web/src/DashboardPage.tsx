import { useCallback, useEffect, useState } from 'react'
import {
  apiRequestWithSession,
  type CashFlow,
  type Expense,
  type Revenue,
} from './api'

type Props = {
  token: string
  onUnauthorized: () => void
  onNavigate: (page: string) => void
}

const money = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const date = new Intl.DateTimeFormat('pt-BR')
const monthNames = [
  'janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho',
  'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro',
]

function localDate(value: string) {
  return date.format(new Date(`${value}T00:00:00`))
}

export function DashboardPage({ token, onUnauthorized, onNavigate }: Props) {
  const [now] = useState(() => new Date())
  const [cashflow, setCashflow] = useState<CashFlow | null>(null)
  const [revenues, setRevenues] = useState<Revenue[]>([])
  const [expenses, setExpenses] = useState<Expense[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    const query = `year=${now.getFullYear()}&month=${now.getMonth() + 1}`
    try {
      const [flow, revenueData, expenseData] = await Promise.all([
        apiRequestWithSession<CashFlow>(`/api/cashflow?${query}&view=consolidated`, token, onUnauthorized),
        apiRequestWithSession<Revenue[]>(`/api/revenues?${query}`, token, onUnauthorized),
        apiRequestWithSession<Expense[]>(`/api/expenses?${query}`, token, onUnauthorized),
      ])
      setCashflow(flow)
      setRevenues(revenueData)
      setExpenses(expenseData)
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'Não foi possível carregar o resumo financeiro.')
    } finally {
      setLoading(false)
    }
  }, [now, onUnauthorized, token])

  useEffect(() => { void load() }, [load])

  const pendingReceivables = revenues.reduce((sum, item) => sum + item.pendingAmount, 0)
  const pendingPayables = expenses.reduce((sum, item) => sum + item.pendingAmount, 0)
  const recentEntries = [
    ...revenues.slice(0, 3).map((item) => ({
      id: item.id,
      title: item.description,
      detail: `${item.clientName} · ${localDate(item.competence)}`,
      amount: item.expectedAmount,
      kind: 'inflow' as const,
      status: item.status,
    })),
    ...expenses.slice(0, 3).map((item) => ({
      id: item.id,
      title: item.description,
      detail: `${item.supplierName || item.companyName} · ${localDate(item.competence)}`,
      amount: -item.amount,
      kind: 'outflow' as const,
      status: item.status,
    })),
  ].slice(0, 5)

  return (
    <>
      <header className="page-heading dashboard-heading">
        <div>
          <p className="eyebrow">{now.toLocaleDateString('pt-BR', { weekday: 'long' }).toUpperCase()}</p>
          <h1>Olá, administrador</h1>
          <p className="page-lead">Aqui está o resumo financeiro de {monthNames[now.getMonth()]}.</p>
        </div>
        <button className="button button-primary" onClick={() => onNavigate('revenues')}>＋ Novo lançamento</button>
      </header>

      {error && <p className="alert alert-error" role="alert">{error}</p>}

      <section className="summary-grid">
        <article className="summary-card summary-main">
          <div className="summary-card-top"><span>Saldo consolidado do mês</span><span className="summary-icon">↗</span></div>
          <strong>{loading ? '—' : money.format(cashflow?.net ?? 0)}</strong>
          <small>Valores realizados + saldos ainda previstos</small>
        </article>
        <article className="summary-card">
          <div className="summary-card-top"><span>A receber</span><span className="metric-dot dot-blue" /></div>
          <strong>{loading ? '—' : money.format(pendingReceivables)}</strong>
          <small>{revenues.length} receita(s) nesta competência</small>
        </article>
        <article className="summary-card">
          <div className="summary-card-top"><span>A pagar</span><span className="metric-dot dot-orange" /></div>
          <strong>{loading ? '—' : money.format(pendingPayables)}</strong>
          <small>{expenses.length} despesa(s) nesta competência</small>
        </article>
        <article className="summary-card">
          <div className="summary-card-top"><span>Profissionais</span><span className="metric-dot dot-gold" /></div>
          <strong>Fechamento</strong>
          <button className="inline-link" onClick={() => onNavigate('closings')}>Abrir competência →</button>
        </article>
      </section>

      <div className="dashboard-grid">
        <section className="panel">
          <div className="panel-header">
            <div><h2>Movimentações recentes</h2><p>Receitas e despesas da competência atual</p></div>
            <button className="text-button" onClick={() => onNavigate('revenues')}>Ver receitas →</button>
          </div>
          {recentEntries.length === 0 && !loading ? (
            <div className="empty-dashboard"><span aria-hidden="true">⌁</span><strong>Seu mês começa aqui</strong><p>Cadastre uma receita ou despesa para acompanhar o fluxo.</p></div>
          ) : (
            <div className="activity-list">
              {recentEntries.map((entry) => (
                <article className="activity-row" key={`${entry.kind}-${entry.id}`}>
                  <span className={`activity-icon ${entry.kind}`} aria-hidden="true">{entry.kind === 'inflow' ? '↙' : '↗'}</span>
                  <div className="activity-copy"><strong>{entry.title}</strong><span>{entry.detail}</span></div>
                  <div className="activity-amount"><strong className={entry.kind}>{money.format(entry.amount)}</strong><span>{entry.status}</span></div>
                </article>
              ))}
            </div>
          )}
        </section>

        <section className="panel cashflow-widget">
          <div className="panel-header">
            <div><h2>Fluxo de caixa</h2><p>Visão do período</p></div>
            <button className="icon-button" aria-label="Abrir fluxo de caixa" onClick={() => onNavigate('cashflow')}>↗</button>
          </div>
          <div className="cashflow-widget-total"><span>Entradas previstas e realizadas</span><strong>{loading ? '—' : money.format(cashflow?.totalInflows ?? 0)}</strong></div>
          <div className="mini-bar"><span style={{ width: `${cashflow?.totalInflows ? 100 : 0}%` }} /></div>
          <div className="cashflow-widget-total"><span>Saídas previstas e realizadas</span><strong>{loading ? '—' : money.format(cashflow?.totalOutflows ?? 0)}</strong></div>
          <div className="mini-bar mini-bar-orange"><span style={{ width: `${cashflow?.totalOutflows ? 72 : 0}%` }} /></div>
          <p className="panel-footnote">Previsto não significa dinheiro disponível.</p>
          <button className="button button-outline button-full" onClick={() => onNavigate('cashflow')}>Ver fluxo de caixa</button>
        </section>
      </div>
    </>
  )
}
