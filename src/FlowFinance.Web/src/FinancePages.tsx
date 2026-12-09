import { Fragment, useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import {
  apiRequestWithSession,
  type CashFlow,
  type Company,
  type Expense,
  type Party,
  type Revenue,
} from './api'

type PageProps = {
  token: string
  companies: Company[]
  onUnauthorized: () => void
}

const monthNames = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
]
const moneyFormatter = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const dateFormatter = new Intl.DateTimeFormat('pt-BR')

function today() {
  const date = new Date()
  return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 10)
}

function formatMoney(value: number) {
  return moneyFormatter.format(value)
}

function formatDate(value: string) {
  return dateFormatter.format(new Date(`${value}T00:00:00`))
}

function errorMessage(error: unknown, fallback: string) {
  return error instanceof Error ? error.message : fallback
}

function statusClass(status: string) {
  if (status === 'Paga' || status === 'Recebida') return 'status-success'
  if (status === 'Vencida') return 'status-overdue'
  if (status.startsWith('Parcialmente')) return 'status-partial'
  return ''
}

function CompanyFilter({
  companies,
  value,
  onChange,
}: {
  companies: Company[]
  value: string
  onChange: (value: string) => void
}) {
  return (
    <label>
      Empresa
      <select value={value} onChange={(event) => onChange(event.target.value)}>
        <option value="">Todas as empresas</option>
        {companies.filter((company) => company.active).map((company) => (
          <option key={company.id} value={company.id}>{company.name}</option>
        ))}
      </select>
    </label>
  )
}

function PeriodFilters({
  companies,
  companyId,
  setCompanyId,
  year,
  setYear,
  month,
  setMonth,
}: {
  companies: Company[]
  companyId: string
  setCompanyId: (value: string) => void
  year: number
  setYear: (value: number) => void
  month: number
  setMonth: (value: number) => void
}) {
  return (
    <div className="filters">
      <CompanyFilter companies={companies} value={companyId} onChange={setCompanyId} />
      <label>
        Mês
        <select value={month} onChange={(event) => setMonth(Number(event.target.value))}>
          {monthNames.map((name, index) => <option key={name} value={index + 1}>{name}</option>)}
        </select>
      </label>
      <label>
        Ano
        <input type="number" min={2000} max={2100} value={year}
          onChange={(event) => setYear(Number(event.target.value))} />
      </label>
    </div>
  )
}

export function PartiesPage({
  kind,
  token,
  onUnauthorized,
}: PageProps & { kind: 'clients' | 'suppliers' }) {
  const endpoint = kind === 'clients' ? '/api/clients' : '/api/suppliers'
  const singular = kind === 'clients' ? 'cliente' : 'fornecedor'
  const [parties, setParties] = useState<Party[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)
  const [showForm, setShowForm] = useState(false)
  const [editing, setEditing] = useState<Party | null>(null)
  const [name, setName] = useState('')
  const [taxId, setTaxId] = useState('')
  const [email, setEmail] = useState('')
  const [phone, setPhone] = useState('')
  const [active, setActive] = useState(true)

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      setParties(await apiRequestWithSession<Party[]>(endpoint, token, onUnauthorized))
    } catch (requestError) {
      setError(errorMessage(requestError, `Não foi possível carregar ${singular}s.`))
    } finally {
      setLoading(false)
    }
  }, [endpoint, onUnauthorized, singular, token])

  useEffect(() => { void load() }, [load])

  function openCreate() {
    setEditing(null)
    setName('')
    setTaxId('')
    setEmail('')
    setPhone('')
    setActive(true)
    setFormError('')
    setShowForm(true)
  }

  function openEdit(party: Party) {
    setEditing(party)
    setName(party.name)
    setTaxId(party.taxId ?? '')
    setEmail(party.email ?? '')
    setPhone(party.phone ?? '')
    setActive(party.active)
    setFormError('')
    setShowForm(true)
  }

  async function save(event: FormEvent) {
    event.preventDefault()
    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<Party>(
        editing ? `${endpoint}/${editing.id}` : endpoint,
        token,
        onUnauthorized,
        {
          method: editing ? 'PUT' : 'POST',
          body: JSON.stringify({ name, taxId: taxId || null, email: email || null, phone: phone || null, active }),
        },
      )
      setShowForm(false)
      setEditing(null)
      await load()
    } catch (requestError) {
      setFormError(errorMessage(requestError, `Não foi possível salvar o ${singular}.`))
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <header className="topbar">
        <div><p className="eyebrow">CADASTROS</p><h1>{kind === 'clients' ? 'Clientes' : 'Fornecedores'}</h1></div>
        <button className="primary" onClick={openCreate}>Novo {singular}</button>
      </header>
      {error && <p className="form-error page-error" role="alert">{error}</p>}
      <section className="table-card">
        <table>
          <thead><tr><th>Nome</th><th>CPF/CNPJ</th><th>E-mail</th><th>Telefone</th><th>Status</th><th></th></tr></thead>
          <tbody>
            {loading ? (
              <tr><td colSpan={6} className="table-message">Carregando...</td></tr>
            ) : parties.length === 0 ? (
              <tr><td colSpan={6} className="table-message">Nenhum {singular} cadastrado.</td></tr>
            ) : parties.map((party) => (
              <tr key={party.id}>
                <td><strong>{party.name}</strong></td>
                <td>{party.taxId || '-'}</td>
                <td>{party.email || '-'}</td>
                <td>{party.phone || '-'}</td>
                <td><span className={`status${party.active ? ' active' : ''}`}>{party.active ? 'Ativo' : 'Inativo'}</span></td>
                <td><button className="table-action" type="button" onClick={() => openEdit(party)}>Editar</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
      {showForm && (
        <div className="modal-backdrop" onMouseDown={() => !saving && setShowForm(false)}>
          <section className="modal" onMouseDown={(event) => event.stopPropagation()}>
            <h2>{editing ? `Editar ${singular}` : `Novo ${singular}`}</h2>
            <form onSubmit={save}>
              <label>Nome<input value={name} onChange={(event) => setName(event.target.value)} required minLength={2} maxLength={160} /></label>
              <label>CPF/CNPJ<input value={taxId} onChange={(event) => setTaxId(event.target.value)} maxLength={18} /></label>
              <label>E-mail<input value={email} onChange={(event) => setEmail(event.target.value)} type="email" maxLength={160} /></label>
              <label>Telefone<input value={phone} onChange={(event) => setPhone(event.target.value)} maxLength={30} /></label>
              <label className="checkbox-label">
                <input type="checkbox" checked={active} onChange={(event) => setActive(event.target.checked)} />
                Cadastro ativo
              </label>
              {formError && <p className="form-error" role="alert">{formError}</p>}
              <div className="form-actions">
                <button type="button" className="secondary" onClick={() => setShowForm(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
    </>
  )
}

type RevenueForm = {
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

function emptyRevenueForm(companyId: string): RevenueForm {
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

export function RevenuesPage({ token, companies, onUnauthorized }: PageProps) {
  const now = new Date()
  const [year, setYear] = useState(now.getFullYear())
  const [month, setMonth] = useState(now.getMonth() + 1)
  const [companyId, setCompanyId] = useState('')
  const [revenues, setRevenues] = useState<Revenue[]>([])
  const [clients, setClients] = useState<Party[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)
  const [showForm, setShowForm] = useState(false)
  const [form, setForm] = useState<RevenueForm>(() => emptyRevenueForm(companies.find((x) => x.active)?.id ?? ''))
  const [requestId, setRequestId] = useState('')
  const [paymentFor, setPaymentFor] = useState<Revenue | null>(null)
  const [paymentRequestId, setPaymentRequestId] = useState('')
  const [paymentAmount, setPaymentAmount] = useState('')
  const [paymentDate, setPaymentDate] = useState(today())
  const [paymentNotes, setPaymentNotes] = useState('')
  const [expandedId, setExpandedId] = useState('')

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    const query = new URLSearchParams({ year: String(year), month: String(month) })
    if (companyId) query.set('companyId', companyId)
    try {
      const [revenueData, clientData] = await Promise.all([
        apiRequestWithSession<Revenue[]>(`/api/revenues?${query}`, token, onUnauthorized),
        apiRequestWithSession<Party[]>('/api/clients', token, onUnauthorized),
      ])
      setRevenues(revenueData)
      setClients(clientData)
    } catch (requestError) {
      setError(errorMessage(requestError, 'Não foi possível carregar as receitas.'))
    } finally {
      setLoading(false)
    }
  }, [companyId, month, onUnauthorized, token, year])

  useEffect(() => { void load() }, [load])

  function openCreate() {
    setForm(emptyRevenueForm(companies.find((x) => x.active)?.id ?? ''))
    setRequestId(crypto.randomUUID())
    setFormError('')
    setShowForm(true)
  }

  async function saveRevenue(event: FormEvent) {
    event.preventDefault()
    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<Revenue>('/api/revenues', token, onUnauthorized, {
        method: 'POST',
        body: JSON.stringify({
          companyId: form.companyId,
          clientId: form.clientId,
          description: form.description,
          reference: form.reference || null,
          competence: form.competence,
          issuedOn: form.issuedOn || null,
          expectedReceiptDate: form.expectedReceiptDate,
          grossAmount: Number(form.grossAmount),
          withheldAmount: Number(form.withheldAmount || 0),
          notes: form.notes || null,
          requestId,
        }),
      })
      setShowForm(false)
      await load()
    } catch (requestError) {
      setFormError(errorMessage(requestError, 'Não foi possível salvar a receita.'))
    } finally {
      setSaving(false)
    }
  }

  function openPayment(revenue: Revenue) {
    setPaymentFor(revenue)
    setPaymentRequestId(crypto.randomUUID())
    setPaymentAmount(revenue.pendingAmount.toFixed(2))
    setPaymentDate(today())
    setPaymentNotes('')
    setFormError('')
  }

  async function saveReceipt(event: FormEvent) {
    event.preventDefault()
    if (!paymentFor) return
    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<Revenue>(
        `/api/revenues/${paymentFor.id}/receipts`,
        token,
        onUnauthorized,
        {
          method: 'POST',
          body: JSON.stringify({
            amount: Number(paymentAmount),
            receivedOn: paymentDate,
            notes: paymentNotes || null,
            requestId: paymentRequestId,
          }),
        },
      )
      setPaymentFor(null)
      await load()
    } catch (requestError) {
      setFormError(errorMessage(requestError, 'Não foi possível registrar o recebimento.'))
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <header className="topbar">
        <div><p className="eyebrow">FINANCEIRO</p><h1>Receitas</h1></div>
        <button className="primary" onClick={openCreate}>Nova receita</button>
      </header>
      <PeriodFilters companies={companies} companyId={companyId} setCompanyId={setCompanyId}
        year={year} setYear={setYear} month={month} setMonth={setMonth} />
      {error && <p className="form-error page-error" role="alert">{error}</p>}
      <section className="table-card scroll-card">
        <table className="wide-table">
          <thead><tr><th>Competência</th><th>Empresa / Cliente</th><th>Descrição</th><th>Previsto</th><th>Recebido</th><th>Pendente</th><th>Status</th><th>Histórico</th><th></th></tr></thead>
          <tbody>
            {loading ? (
              <tr><td colSpan={9} className="table-message">Carregando receitas...</td></tr>
            ) : revenues.length === 0 ? (
              <tr><td colSpan={9} className="table-message">Nenhuma receita nesta competência.</td></tr>
            ) : revenues.map((revenue) => (
              <Fragment key={revenue.id}>
                <tr>
                  <td>{formatDate(revenue.competence)}</td>
                  <td><strong>{revenue.companyName}</strong><small className="table-subtext">{revenue.clientName}</small></td>
                  <td>{revenue.description}<small className="table-subtext">Recebimento previsto: {formatDate(revenue.expectedReceiptDate)}</small></td>
                  <td>{formatMoney(revenue.expectedAmount)}</td>
                  <td>{formatMoney(revenue.receivedAmount)}</td>
                  <td>{formatMoney(revenue.pendingAmount)}</td>
                  <td><span className={`status ${statusClass(revenue.status)}`}>{revenue.status}</span></td>
                  <td><button className="table-action" onClick={() => setExpandedId(expandedId === revenue.id ? '' : revenue.id)}>
                    {revenue.receipts.length} lançamento(s)
                  </button></td>
                  <td>{revenue.pendingAmount > 0 && <button className="table-action" onClick={() => openPayment(revenue)}>Receber</button>}</td>
                </tr>
                {expandedId === revenue.id && (
                  <tr><td colSpan={9} className="history-cell">
                    {revenue.receipts.length === 0 ? 'Nenhum recebimento registrado.' : revenue.receipts.map((receipt) => (
                      <span key={receipt.id}>{formatDate(receipt.receivedOn)} — {formatMoney(receipt.amount)}{receipt.notes ? ` (${receipt.notes})` : ''}</span>
                    ))}
                  </td></tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </section>
      {showForm && (
        <div className="modal-backdrop" onMouseDown={() => !saving && setShowForm(false)}>
          <section className="modal modal-wide" onMouseDown={(event) => event.stopPropagation()}>
            <h2>Nova receita</h2>
            <form onSubmit={saveRevenue}>
              <div className="form-grid">
                <label>Empresa<select value={form.companyId} onChange={(event) => setForm({ ...form, companyId: event.target.value })} required>
                  <option value="">Selecione</option>{companies.filter((x) => x.active).map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
                </select></label>
                <label>Cliente<select value={form.clientId} onChange={(event) => setForm({ ...form, clientId: event.target.value })} required>
                  <option value="">Selecione</option>{clients.filter((x) => x.active).map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
                </select></label>
                <label className="full-width">Descrição<input value={form.description} onChange={(event) => setForm({ ...form, description: event.target.value })} required minLength={2} maxLength={200} /></label>
                <label>Referência<input value={form.reference} onChange={(event) => setForm({ ...form, reference: event.target.value })} maxLength={80} /></label>
                <label>Competência<input type="date" value={form.competence} onChange={(event) => setForm({ ...form, competence: event.target.value })} required /></label>
                <label>Data de emissão<input type="date" value={form.issuedOn} onChange={(event) => setForm({ ...form, issuedOn: event.target.value })} /></label>
                <label>Recebimento previsto<input type="date" value={form.expectedReceiptDate} onChange={(event) => setForm({ ...form, expectedReceiptDate: event.target.value })} required /></label>
                <label>Valor bruto<input type="number" value={form.grossAmount} onChange={(event) => setForm({ ...form, grossAmount: event.target.value })} min="0.01" step="0.01" required /></label>
                <label>Retenções<input type="number" value={form.withheldAmount} onChange={(event) => setForm({ ...form, withheldAmount: event.target.value })} min="0" step="0.01" required /></label>
                <label className="full-width">Observações<input value={form.notes} onChange={(event) => setForm({ ...form, notes: event.target.value })} maxLength={1000} /></label>
              </div>
              {formError && <p className="form-error" role="alert">{formError}</p>}
              <div className="form-actions">
                <button type="button" className="secondary" onClick={() => setShowForm(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar receita'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
      {paymentFor && (
        <div className="modal-backdrop" onMouseDown={() => !saving && setPaymentFor(null)}>
          <section className="modal" onMouseDown={(event) => event.stopPropagation()}>
            <h2>Registrar recebimento</h2>
            <p className="muted">{paymentFor.description} · Saldo: {formatMoney(paymentFor.pendingAmount)}</p>
            <form onSubmit={saveReceipt}>
              <label>Valor recebido<input type="number" value={paymentAmount} onChange={(event) => setPaymentAmount(event.target.value)} min="0.01" max={paymentFor.pendingAmount} step="0.01" required /></label>
              <label>Data do recebimento<input type="date" value={paymentDate} onChange={(event) => setPaymentDate(event.target.value)} required /></label>
              <label>Observações<input value={paymentNotes} onChange={(event) => setPaymentNotes(event.target.value)} maxLength={1000} /></label>
              {formError && <p className="form-error" role="alert">{formError}</p>}
              <div className="form-actions">
                <button type="button" className="secondary" onClick={() => setPaymentFor(null)} disabled={saving}>Cancelar</button>
                <button type="submit" className="primary" disabled={saving}>{saving ? 'Salvando...' : 'Registrar'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
    </>
  )
}

type ExpenseForm = {
  companyId: string
  supplierId: string
  description: string
  category: string
  competence: string
  dueDate: string
  amount: string
  notes: string
}

function emptyExpenseForm(companyId: string): ExpenseForm {
  return {
    companyId,
    supplierId: '',
    description: '',
    category: '',
    competence: today(),
    dueDate: today(),
    amount: '',
    notes: '',
  }
}

const expenseCategories = ['Operacional', 'Impostos', 'Pessoal', 'Infraestrutura', 'Marketing', 'Serviços', 'Outros']

export function ExpensesPage({ token, companies, onUnauthorized }: PageProps) {
  const now = new Date()
  const [year, setYear] = useState(now.getFullYear())
  const [month, setMonth] = useState(now.getMonth() + 1)
  const [companyId, setCompanyId] = useState('')
  const [expenses, setExpenses] = useState<Expense[]>([])
  const [suppliers, setSuppliers] = useState<Party[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)
  const [showForm, setShowForm] = useState(false)
  const [form, setForm] = useState<ExpenseForm>(() => emptyExpenseForm(companies.find((x) => x.active)?.id ?? ''))
  const [requestId, setRequestId] = useState('')
  const [paymentFor, setPaymentFor] = useState<Expense | null>(null)
  const [paymentRequestId, setPaymentRequestId] = useState('')
  const [paymentAmount, setPaymentAmount] = useState('')
  const [paymentDate, setPaymentDate] = useState(today())
  const [paymentNotes, setPaymentNotes] = useState('')
  const [expandedId, setExpandedId] = useState('')

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    const query = new URLSearchParams({ year: String(year), month: String(month) })
    if (companyId) query.set('companyId', companyId)
    try {
      const [expenseData, supplierData] = await Promise.all([
        apiRequestWithSession<Expense[]>(`/api/expenses?${query}`, token, onUnauthorized),
        apiRequestWithSession<Party[]>('/api/suppliers', token, onUnauthorized),
      ])
      setExpenses(expenseData)
      setSuppliers(supplierData)
    } catch (requestError) {
      setError(errorMessage(requestError, 'Não foi possível carregar as despesas.'))
    } finally {
      setLoading(false)
    }
  }, [companyId, month, onUnauthorized, token, year])

  useEffect(() => { void load() }, [load])

  function openCreate() {
    setForm(emptyExpenseForm(companies.find((x) => x.active)?.id ?? ''))
    setRequestId(crypto.randomUUID())
    setFormError('')
    setShowForm(true)
  }

  async function saveExpense(event: FormEvent) {
    event.preventDefault()
    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<Expense>('/api/expenses', token, onUnauthorized, {
        method: 'POST',
        body: JSON.stringify({
          companyId: form.companyId,
          supplierId: form.supplierId || null,
          description: form.description,
          category: form.category,
          competence: form.competence,
          dueDate: form.dueDate,
          amount: Number(form.amount),
          notes: form.notes || null,
          requestId,
        }),
      })
      setShowForm(false)
      await load()
    } catch (requestError) {
      setFormError(errorMessage(requestError, 'Não foi possível salvar a despesa.'))
    } finally {
      setSaving(false)
    }
  }

  function openPayment(expense: Expense) {
    setPaymentFor(expense)
    setPaymentRequestId(crypto.randomUUID())
    setPaymentAmount(expense.pendingAmount.toFixed(2))
    setPaymentDate(today())
    setPaymentNotes('')
    setFormError('')
  }

  async function savePayment(event: FormEvent) {
    event.preventDefault()
    if (!paymentFor) return
    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<Expense>(
        `/api/expenses/${paymentFor.id}/payments`,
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
      setPaymentFor(null)
      await load()
    } catch (requestError) {
      setFormError(errorMessage(requestError, 'Não foi possível registrar o pagamento.'))
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <header className="topbar">
        <div><p className="eyebrow">FINANCEIRO</p><h1>Despesas</h1></div>
        <button className="primary" onClick={openCreate}>Nova despesa</button>
      </header>
      <PeriodFilters companies={companies} companyId={companyId} setCompanyId={setCompanyId}
        year={year} setYear={setYear} month={month} setMonth={setMonth} />
      {error && <p className="form-error page-error" role="alert">{error}</p>}
      <section className="table-card scroll-card">
        <table className="wide-table">
          <thead><tr><th>Competência</th><th>Empresa / Fornecedor</th><th>Descrição / Categoria</th><th>Valor</th><th>Pago</th><th>Pendente</th><th>Status</th><th>Histórico</th><th></th></tr></thead>
          <tbody>
            {loading ? (
              <tr><td colSpan={9} className="table-message">Carregando despesas...</td></tr>
            ) : expenses.length === 0 ? (
              <tr><td colSpan={9} className="table-message">Nenhuma despesa nesta competência.</td></tr>
            ) : expenses.map((expense) => (
              <Fragment key={expense.id}>
                <tr>
                  <td>{formatDate(expense.competence)}</td>
                  <td><strong>{expense.companyName}</strong><small className="table-subtext">{expense.supplierName || 'Sem fornecedor'}</small></td>
                  <td>{expense.description}<small className="table-subtext">{expense.category} · Vencimento: {formatDate(expense.dueDate)}</small></td>
                  <td>{formatMoney(expense.amount)}</td>
                  <td>{formatMoney(expense.paidAmount)}</td>
                  <td>{formatMoney(expense.pendingAmount)}</td>
                  <td><span className={`status ${statusClass(expense.status)}`}>{expense.status}</span></td>
                  <td><button className="table-action" onClick={() => setExpandedId(expandedId === expense.id ? '' : expense.id)}>
                    {expense.payments.length} lançamento(s)
                  </button></td>
                  <td>{expense.pendingAmount > 0 && <button className="table-action" onClick={() => openPayment(expense)}>Pagar</button>}</td>
                </tr>
                {expandedId === expense.id && (
                  <tr><td colSpan={9} className="history-cell">
                    {expense.payments.length === 0 ? 'Nenhum pagamento registrado.' : expense.payments.map((payment) => (
                      <span key={payment.id}>{formatDate(payment.paidOn)} — {formatMoney(payment.amount)}{payment.notes ? ` (${payment.notes})` : ''}</span>
                    ))}
                  </td></tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </section>
      {showForm && (
        <div className="modal-backdrop" onMouseDown={() => !saving && setShowForm(false)}>
          <section className="modal modal-wide" onMouseDown={(event) => event.stopPropagation()}>
            <h2>Nova despesa</h2>
            <form onSubmit={saveExpense}>
              <div className="form-grid">
                <label>Empresa<select value={form.companyId} onChange={(event) => setForm({ ...form, companyId: event.target.value })} required>
                  <option value="">Selecione</option>{companies.filter((x) => x.active).map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
                </select></label>
                <label>Fornecedor<select value={form.supplierId} onChange={(event) => setForm({ ...form, supplierId: event.target.value })}>
                  <option value="">Sem fornecedor</option>{suppliers.filter((x) => x.active).map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
                </select></label>
                <label className="full-width">Descrição<input value={form.description} onChange={(event) => setForm({ ...form, description: event.target.value })} required minLength={2} maxLength={200} /></label>
                <label>Categoria<select value={form.category} onChange={(event) => setForm({ ...form, category: event.target.value })} required>
                  <option value="">Selecione</option>{expenseCategories.map((category) => <option key={category}>{category}</option>)}
                </select></label>
                <label>Competência<input type="date" value={form.competence} onChange={(event) => setForm({ ...form, competence: event.target.value })} required /></label>
                <label>Vencimento<input type="date" value={form.dueDate} onChange={(event) => setForm({ ...form, dueDate: event.target.value })} required /></label>
                <label>Valor<input type="number" value={form.amount} onChange={(event) => setForm({ ...form, amount: event.target.value })} min="0.01" step="0.01" required /></label>
                <label className="full-width">Observações<input value={form.notes} onChange={(event) => setForm({ ...form, notes: event.target.value })} maxLength={1000} /></label>
              </div>
              {formError && <p className="form-error" role="alert">{formError}</p>}
              <div className="form-actions">
                <button type="button" className="secondary" onClick={() => setShowForm(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar despesa'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
      {paymentFor && (
        <div className="modal-backdrop" onMouseDown={() => !saving && setPaymentFor(null)}>
          <section className="modal" onMouseDown={(event) => event.stopPropagation()}>
            <h2>Registrar pagamento</h2>
            <p className="muted">{paymentFor.description} · Saldo: {formatMoney(paymentFor.pendingAmount)}</p>
            <form onSubmit={savePayment}>
              <label>Valor pago<input type="number" value={paymentAmount} onChange={(event) => setPaymentAmount(event.target.value)} min="0.01" max={paymentFor.pendingAmount} step="0.01" required /></label>
              <label>Data do pagamento<input type="date" value={paymentDate} onChange={(event) => setPaymentDate(event.target.value)} required /></label>
              <label>Observações<input value={paymentNotes} onChange={(event) => setPaymentNotes(event.target.value)} maxLength={1000} /></label>
              {formError && <p className="form-error" role="alert">{formError}</p>}
              <div className="form-actions">
                <button type="button" className="secondary" onClick={() => setPaymentFor(null)} disabled={saving}>Cancelar</button>
                <button type="submit" className="primary" disabled={saving}>{saving ? 'Salvando...' : 'Registrar'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
    </>
  )
}

export function CashFlowPage({ token, companies, onUnauthorized }: PageProps) {
  const now = new Date()
  const [year, setYear] = useState(now.getFullYear())
  const [month, setMonth] = useState(now.getMonth() + 1)
  const [companyId, setCompanyId] = useState('')
  const [view, setView] = useState('consolidated')
  const [cashFlow, setCashFlow] = useState<CashFlow | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    const query = new URLSearchParams({ year: String(year), month: String(month), view })
    if (companyId) query.set('companyId', companyId)
    try {
      setCashFlow(await apiRequestWithSession<CashFlow>(`/api/cashflow?${query}`, token, onUnauthorized))
    } catch (requestError) {
      setError(errorMessage(requestError, 'Não foi possível carregar o fluxo de caixa.'))
    } finally {
      setLoading(false)
    }
  }, [companyId, month, onUnauthorized, token, view, year])

  useEffect(() => { void load() }, [load])

  return (
    <>
      <header className="topbar">
        <div><p className="eyebrow">FINANCEIRO</p><h1>Fluxo de Caixa</h1></div>
      </header>
      <PeriodFilters companies={companies} companyId={companyId} setCompanyId={setCompanyId}
        year={year} setYear={setYear} month={month} setMonth={setMonth} />
      <div className="cashflow-controls">
        <label>
          Visão
          <select value={view} onChange={(event) => setView(event.target.value)}>
            <option value="realized">Realizado</option>
            <option value="projected">Previsto</option>
            <option value="consolidated">Consolidado</option>
          </select>
        </label>
        <p className="muted">O previsto considera somente saldos pendentes; não representa dinheiro já disponível.</p>
      </div>
      {error && <p className="form-error page-error" role="alert">{error}</p>}
      {cashFlow && (
        <section className="summary-cards">
          <article><span>Saldo inicial</span><strong>{formatMoney(cashFlow.startingBalance)}</strong></article>
          <article><span>Entradas {view === 'realized' ? 'realizadas' : view === 'projected' ? 'previstas' : 'totais'}</span><strong>{formatMoney(cashFlow.totalInflows)}</strong></article>
          <article><span>Saídas {view === 'realized' ? 'realizadas' : view === 'projected' ? 'previstas' : 'totais'}</span><strong>{formatMoney(cashFlow.totalOutflows)}</strong></article>
          <article><span>Variação do período</span><strong>{formatMoney(cashFlow.net)}</strong></article>
          <article><span>{view === 'projected' ? 'Saldo projetado' : 'Disponível acumulado'}</span><strong>{formatMoney(cashFlow.availableAmount)}</strong></article>
          <article><span>Comprometido pendente</span><strong>{formatMoney(cashFlow.committedAmount)}</strong></article>
        </section>
      )}
      <section className="table-card scroll-card">
        <table className="wide-table">
          <thead><tr><th>Data</th><th>Movimentações</th><th>Entradas realizadas</th><th>Entradas previstas</th><th>Saídas realizadas</th><th>Saídas previstas</th><th>Entradas na visão</th><th>Saídas na visão</th><th>Saldo do dia</th><th>Saldo acumulado</th></tr></thead>
          <tbody>
            {loading ? (
              <tr><td colSpan={10} className="table-message">Carregando fluxo de caixa...</td></tr>
            ) : !cashFlow || cashFlow.days.length === 0 ? (
              <tr><td colSpan={10} className="table-message">Nenhuma movimentação neste período.</td></tr>
            ) : cashFlow.days.map((day) => (
              <tr key={day.date}>
                <td>{formatDate(day.date)}</td>
                <td className="cashflow-events-cell">
                  {day.events.map((event, index) => (
                    <span className="cashflow-event" key={`${event.date}-${event.kind}-${event.description}-${event.amount}-${event.isRealized}-${index}`}>
                      <strong>{event.description}</strong>
                      <small>{event.companyName} · {event.kind} · {event.isRealized ? 'Realizado' : 'Previsto'}</small>
                      <b className={event.direction === 'Entrada' ? 'cashflow-in' : 'cashflow-out'}>
                        {event.direction === 'Entrada' ? '+' : '−'}{formatMoney(event.amount)}
                      </b>
                    </span>
                  ))}
                </td>
                <td>{formatMoney(day.realizedInflows)}</td>
                <td>{formatMoney(day.projectedInflows)}</td>
                <td>{formatMoney(day.realizedOutflows)}</td>
                <td>{formatMoney(day.projectedOutflows)}</td>
                <td>{formatMoney(day.inflows)}</td>
                <td>{formatMoney(day.outflows)}</td>
                <td><strong>{formatMoney(day.net)}</strong></td>
                <td><strong>{formatMoney(day.cumulativeBalance)}</strong></td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </>
  )
}
