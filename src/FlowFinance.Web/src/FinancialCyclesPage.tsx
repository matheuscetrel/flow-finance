import { useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { apiRequestWithSession, type ClientContract, type Company, type FinancialCycle } from './api'

type Props = { token: string; companies: Company[]; onUnauthorized: () => void }
type Values = Record<string, string>
const money = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const today = () => new Date().toISOString().slice(0, 10)
const message = (error: unknown) => error instanceof Error ? error.message : 'Não foi possível concluir a operação.'

export function FinancialCyclesPage({ token, onUnauthorized }: Props) {
  const now = new Date()
  const [year, setYear] = useState(now.getFullYear()), [month, setMonth] = useState(now.getMonth() + 1)
  const [contracts, setContracts] = useState<ClientContract[]>([]), [saved, setSaved] = useState<FinancialCycle[]>([])
  const [contractId, setContractId] = useState(''), [scheduleId, setScheduleId] = useState('')
  const [receivedAmount, setReceivedAmount] = useState(''), [receivedOn, setReceivedOn] = useState(today())
  const [lineValues, setLineValues] = useState<Values>({}), [paymentValues, setPaymentValues] = useState<Values>({})
  const [step, setStep] = useState<1 | 2 | 3>(1), [preview, setPreview] = useState<FinancialCycle | null>(null)
  const [busy, setBusy] = useState(false), [error, setError] = useState(''), [success, setSuccess] = useState('')
  const selected = contracts.find(x => x.id === contractId)
  const active = useMemo(() => contracts.filter(x => x.status === 'Active'), [contracts])
  const fixedExpected = selected?.lines.filter(x => x.active && x.amountType === 'Fixed').reduce((s, x) => s + (x.fixedAmount ?? 0), 0) ?? 0

  useEffect(() => {
    Promise.all([
      apiRequestWithSession<ClientContract[]>('/api/contracts', token, onUnauthorized),
      apiRequestWithSession<FinancialCycle[]>(`/api/financial-cycles?competence=${year}-${String(month).padStart(2, '0')}-01`, token, onUnauthorized),
    ]).then(([a, b]) => { setContracts(a); setSaved(b) }).catch(e => setError(message(e)))
  }, [month, onUnauthorized, token, year])

  function reset() {
    setContractId(''); setScheduleId(''); setReceivedAmount(''); setReceivedOn(today()); setLineValues({});
    setPaymentValues({}); setPreview(null); setStep(1); setError('')
  }

  function payload(withPayments: boolean) {
    if (!selected) throw new Error('Selecione um recebimento.')
    return { year, month, contractId, receiptScheduleId: scheduleId, receivedAmount: Number(receivedAmount.replace(',', '.')), receivedOn,
      lineInputs: selected.lines.filter(x => x.amountType !== 'Fixed').map(line => ({ contractLineId: line.id,
        hours: line.amountType === 'Hours' ? Number((lineValues[line.id] ?? '').replace(',', '.')) : null,
        amount: line.amountType === 'Variable' ? Number((lineValues[line.id] ?? '').replace(',', '.')) : null })),
      payments: withPayments && preview ? preview.distributions.flatMap(item => {
        const amount = Number((paymentValues[`${item.beneficiaryId}|${item.ruleName}`] ?? '').replace(',', '.'))
        return amount > 0 ? [{ beneficiaryId: item.beneficiaryId, ruleName: item.ruleName, amount, paidOn: today() }] : []
      }) : [], notes: 'Aprovado na jornada simplificada.' }
  }

  async function calculate() {
    setBusy(true); setError('')
    try {
      const result = await apiRequestWithSession<FinancialCycle>('/api/financial-cycles/draft/preview', token, onUnauthorized, { method: 'POST', body: JSON.stringify(payload(false)) })
      setPreview(result); setPaymentValues(Object.fromEntries(result.distributions.map(x => [`${x.beneficiaryId}|${x.ruleName}`, String(x.pendingAmount ?? 0)]))); setStep(3)
    } catch (e) { setError(message(e)) } finally { setBusy(false) }
  }

  async function approve() {
    setBusy(true); setError('')
    try {
      const result = await apiRequestWithSession<FinancialCycle>('/api/financial-cycles/draft/approve', token, onUnauthorized, { method: 'POST', body: JSON.stringify(payload(true)) })
      setSaved(current => [...current, result]); setSuccess(`Fechamento de ${result.clientName} aprovado e registrado.`); reset()
    } catch (e) { setError(message(e)) } finally { setBusy(false) }
  }

  return <div className="closing-workspace">
    <header className="closing-hero"><div><p className="eyebrow">FECHAMENTO FINANCEIRO</p><h1>Vamos fechar um recebimento?</h1><p>Confirme os valores. As regras e os cálculos ficam por nossa conta.</p></div>
      <div className="closing-period"><select aria-label="Mês" value={month} onChange={e => { setMonth(Number(e.target.value)); reset() }}>{Array.from({ length: 12 }, (_, i) => <option value={i + 1} key={i}>{new Date(2026, i).toLocaleDateString('pt-BR', { month: 'long' })}</option>)}</select><input aria-label="Ano" type="number" value={year} onChange={e => { setYear(Number(e.target.value)); reset() }} /></div></header>
    <nav className="closing-steps" aria-label="Etapas">{['Recebimento', 'Valor recebido', 'Conferir e aprovar'].map((label, i) => <div className={step === i + 1 ? 'active' : step > i + 1 ? 'done' : ''} key={label}><span>{step > i + 1 ? '✓' : i + 1}</span><strong>{label}</strong></div>)}</nav>
    {error && <div className="closing-alert error" role="alert">{error}</div>}{success && <div className="closing-alert success" role="status">{success}</div>}
    <main className="closing-stage">
      {step === 1 && <section><Stage number="1" title="Qual recebimento entrou?" text="Escolha o cliente e a ocorrência prevista." />
        <div className="receipt-grid">{active.flatMap(contract => contract.receiptSchedules.map(schedule => {
          const closed = saved.some(x => x.contractId === contract.id && x.receiptScheduleId === schedule.id && ['Confirmed', 'Completed'].includes(x.status))
          const fixed = contract.lines.filter(x => x.amountType === 'Fixed').reduce((s, x) => s + (x.fixedAmount ?? 0), 0)
          return <button key={schedule.id} disabled={closed} className={`receipt-option ${scheduleId === schedule.id ? 'selected' : ''}`} onClick={() => { setContractId(contract.id); setScheduleId(schedule.id); setReceivedAmount(fixed ? String(fixed) : '') }}><span className="client-avatar">{contract.clientName.slice(0, 2).toUpperCase()}</span><span><strong>{contract.clientName}</strong><small>{contract.name} · {schedule.ruleType === 'FixedDayOfMonth' ? `dia ${schedule.dayOfMonth}` : schedule.ruleType === 'NthBusinessDay' ? `${schedule.businessDayNumber}º dia útil` : 'último dia do mês'}</small></span><b>{closed ? 'Fechado' : fixed ? money.format(fixed) : 'Valor variável'}</b></button>
        }))}</div><Actions><button className="button button-primary button-large" disabled={!scheduleId} onClick={() => setStep(2)}>Continuar</button></Actions></section>}
      {step === 2 && selected && <section><Stage number="2" title="Confirme o valor recebido" text={`${selected.clientName} · ${new Date(year, month - 1).toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' })}`} />
        <div className="amount-focus"><label>Valor recebido pelo cliente</label><div><span>R$</span><input autoFocus inputMode="decimal" value={receivedAmount} onChange={e => setReceivedAmount(e.target.value)} /></div>{fixedExpected > 0 && <small>Valor previsto: {money.format(fixedExpected)}</small>}</div>
        <div className="closing-fields"><label>Data do recebimento<input type="date" value={receivedOn} onChange={e => setReceivedOn(e.target.value)} /></label>{selected.lines.filter(x => x.amountType !== 'Fixed').map(line => <label key={line.id}>{line.amountType === 'Hours' ? `Horas de ${line.name}` : `Valor de ${line.name}`}<input type="number" min="0" step="0.01" value={lineValues[line.id] ?? ''} onChange={e => setLineValues({ ...lineValues, [line.id]: e.target.value })} /></label>)}</div>
        <p className="draft-note">Nada será salvo agora. Sair da tela descarta esta preparação.</p><Actions><button className="button button-outline" onClick={() => setStep(1)}>Voltar</button><button className="button button-primary button-large" disabled={busy || !Number(receivedAmount.replace(',', '.'))} onClick={calculate}>{busy ? 'Calculando…' : 'Calcular distribuição'}</button></Actions></section>}
      {step === 3 && preview && <section><Stage number="3" title="Confira e aprove" text="Tudo pronto. Informe apenas os pagamentos feitos agora." />
        <div className="closing-summary"><article><span>Previsto</span><strong>{money.format(preview.expectedGrossAmount ?? 0)}</strong></article><article><span>Recebido</span><strong>{money.format(preview.receivedAmount)}</strong></article><article className="highlight"><span>Disponível para retirada</span><strong>{money.format(preview.ownerRemainder ?? 0)}</strong></article></div>
        <div className="payment-list"><div className="payment-head"><span>Quem recebe</span><span>Valor</span><span>Pago agora</span></div>{preview.distributions.map(item => { const key = `${item.beneficiaryId}|${item.ruleName}`; return <div className="payment-row" key={key}><span><strong>{item.beneficiaryName}</strong><small>{item.ruleName}</small></span><b>{money.format(item.expectedAmount ?? 0)}</b><label><input type="number" min="0" max={item.pendingAmount ?? 0} step="0.01" value={paymentValues[key] ?? ''} onChange={e => setPaymentValues({ ...paymentValues, [key]: e.target.value })} /><i>R$</i></label></div> })}</div>
        <details className="clean-calculation"><summary>Ver memória de cálculo</summary>{preview.distributions.map(x => <p key={x.id}><span>{x.ruleName}</span><strong>{money.format(x.expectedAmount ?? 0)}</strong></p>)}</details>
        <div className="approval-box"><span>✓</span><div><strong>Aprovação final</strong><p>Somente agora o recebimento, a distribuição e os pagamentos serão registrados.</p></div></div><Actions><button className="button button-outline" onClick={() => { setPreview(null); setStep(2) }}>Revisar valor</button><button className="button button-primary button-large approve-button" disabled={busy} onClick={approve}>{busy ? 'Registrando…' : 'Aprovar e registrar fechamento'}</button></Actions></section>}
    </main>
  </div>
}

function Stage({ number, title, text }: { number: string; title: string; text: string }) { return <div className="stage-heading"><span>{number}</span><div><h2>{title}</h2><p>{text}</p></div></div> }
function Actions({ children }: { children: ReactNode }) { return <div className="stage-actions">{children}</div> }
