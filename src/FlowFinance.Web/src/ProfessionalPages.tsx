import { Fragment, useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import {
  apiRequestWithSession,
  type Professional,
  type ProfessionalRule,
} from './api'

type Props = {
  token: string
  onUnauthorized: () => void
}

type RuleDraft = {
  name: string
  type: ProfessionalRule['type']
  amount: string
  monthlyHours: string
  effectiveFrom: string
  effectiveTo: string
}

type ProfessionalDraft = {
  name: string
  contractType: string
  taxId: string
  email: string
  phone: string
  closingDay: string
  paymentDeadlineType: Professional['paymentDeadlineType']
  paymentDay: string
  paymentMonthOffset: string
  notes: string
  active: boolean
  rules: RuleDraft[]
}

const today = () => new Date().toISOString().slice(0, 10)
const money = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const date = new Intl.DateTimeFormat('pt-BR')

function message(error: unknown) {
  return error instanceof Error ? error.message : 'Não foi possível concluir a operação.'
}

function blankRule(): RuleDraft {
  return {
    name: '',
    type: 'MonthlyFixed',
    amount: '',
    monthlyHours: '',
    effectiveFrom: today(),
    effectiveTo: '',
  }
}

function blankProfessional(): ProfessionalDraft {
  return {
    name: '',
    contractType: 'PJ',
    taxId: '',
    email: '',
    phone: '',
    closingDay: '31',
    paymentDeadlineType: 'None',
    paymentDay: '',
    paymentMonthOffset: '1',
    notes: '',
    active: true,
    rules: [],
  }
}

const ruleLabels: Record<ProfessionalRule['type'], string> = {
  MonthlyFixed: 'Fixo mensal',
  Hourly: 'Por hora',
  Project: 'Por projeto',
  Benefit: 'Benefício mensal',
}

function ruleDescription(rule: ProfessionalRule) {
  const amount = rule.type === 'Hourly'
    ? `${money.format(rule.amount)}/h`
    : money.format(rule.amount)
  const hours = rule.monthlyHours ? ` · ${rule.monthlyHours}h/mês` : ''
  const until = rule.effectiveTo ? ` · até ${date.format(new Date(`${rule.effectiveTo}T00:00:00`))}` : ' · vigente'
  return `${rule.name}: ${amount}${hours}${until}`
}

export function ProfessionalsPage({ token, onUnauthorized }: Props) {
  const [professionals, setProfessionals] = useState<Professional[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)
  const [showForm, setShowForm] = useState(false)
  const [editing, setEditing] = useState<Professional | null>(null)
  const [draft, setDraft] = useState<ProfessionalDraft>(blankProfessional)
  const [expandedId, setExpandedId] = useState('')
  const [ruleFor, setRuleFor] = useState<Professional | null>(null)
  const [ruleDraft, setRuleDraft] = useState<RuleDraft>(blankRule)

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      setProfessionals(await apiRequestWithSession<Professional[]>('/api/professionals', token, onUnauthorized))
    } catch (requestError) {
      setError(message(requestError))
    } finally {
      setLoading(false)
    }
  }, [onUnauthorized, token])

  useEffect(() => { void load() }, [load])

  function openCreate() {
    setEditing(null)
    setDraft(blankProfessional())
    setFormError('')
    setShowForm(true)
  }

  function openEdit(professional: Professional) {
    setEditing(professional)
    setDraft({
      name: professional.name,
      contractType: professional.contractType,
      taxId: professional.taxId ?? '',
      email: professional.email ?? '',
      phone: professional.phone ?? '',
      closingDay: professional.closingDay?.toString() ?? '',
      paymentDeadlineType: professional.paymentDeadlineType,
      paymentDay: professional.paymentDay?.toString() ?? '',
      paymentMonthOffset: professional.paymentMonthOffset.toString(),
      notes: professional.notes ?? '',
      active: professional.active,
      rules: [],
    })
    setFormError('')
    setShowForm(true)
  }

  function rulePayload(rule: RuleDraft) {
    return {
      name: rule.name.trim(),
      type: rule.type,
      amount: Number(rule.amount),
      monthlyHours: rule.monthlyHours ? Number(rule.monthlyHours) : null,
      effectiveFrom: rule.effectiveFrom,
      effectiveTo: rule.effectiveTo || null,
    }
  }

  function professionalPayload() {
    return {
      name: draft.name,
      contractType: draft.contractType,
      taxId: draft.taxId || null,
      email: draft.email || null,
      phone: draft.phone || null,
      closingDay: draft.closingDay ? Number(draft.closingDay) : null,
      paymentDeadlineType: draft.paymentDeadlineType,
      paymentDay: draft.paymentDeadlineType === 'FixedDay' ? Number(draft.paymentDay) : null,
      paymentMonthOffset: Number(draft.paymentMonthOffset),
      notes: draft.notes || null,
      active: draft.active,
      rules: editing ? [] : draft.rules.map(rulePayload),
    }
  }

  async function saveProfessional(event: FormEvent) {
    event.preventDefault()
    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<Professional>(
        editing ? `/api/professionals/${editing.id}` : '/api/professionals',
        token,
        onUnauthorized,
        {
          method: editing ? 'PUT' : 'POST',
          body: JSON.stringify(professionalPayload()),
        },
      )
      setShowForm(false)
      setEditing(null)
      await load()
    } catch (requestError) {
      setFormError(message(requestError))
    } finally {
      setSaving(false)
    }
  }

  async function addRule(event: FormEvent) {
    event.preventDefault()
    if (!ruleFor) return
    setSaving(true)
    setFormError('')
    try {
      await apiRequestWithSession<Professional>(
        `/api/professionals/${ruleFor.id}/rules`,
        token,
        onUnauthorized,
        { method: 'POST', body: JSON.stringify(rulePayload(ruleDraft)) },
      )
      setRuleFor(null)
      setRuleDraft(blankRule())
      await load()
    } catch (requestError) {
      setFormError(message(requestError))
    } finally {
      setSaving(false)
    }
  }

  function renderRuleFields(rule: RuleDraft, update: (rule: RuleDraft) => void, index: number) {
    return (
      <div className="rule-editor" key={index}>
        <div className="form-grid">
          <label>Nome da regra
            <input value={rule.name} onChange={(event) => update({ ...rule, name: event.target.value })} required maxLength={120} />
          </label>
          <label>Tipo
            <select value={rule.type} onChange={(event) => update({ ...rule, type: event.target.value as ProfessionalRule['type'] })}>
              {Object.entries(ruleLabels).map(([type, label]) => <option key={type} value={type}>{label}</option>)}
            </select>
          </label>
          <label>{rule.type === 'Hourly' ? 'Valor por hora (não é o preço faturado ao cliente)' : 'Valor'}
            <input type="number" value={rule.amount} onChange={(event) => update({ ...rule, amount: event.target.value })}
              min="0.01" step="0.01" required />
          </label>
          <label>Horas previstas por mês (opcional)
            <input type="number" value={rule.monthlyHours} onChange={(event) => update({ ...rule, monthlyHours: event.target.value })}
              min="0.01" step="0.25" />
          </label>
          <label>Vigente a partir de
            <input type="date" value={rule.effectiveFrom} onChange={(event) => update({ ...rule, effectiveFrom: event.target.value })} required />
          </label>
          <label>Vigente até (opcional)
            <input type="date" value={rule.effectiveTo} onChange={(event) => update({ ...rule, effectiveTo: event.target.value })} />
          </label>
        </div>
      </div>
    )
  }

  return (
    <>
      <header className="page-heading">
        <div>
          <p className="eyebrow">EQUIPE</p>
          <h1>Profissionais</h1>
          <p className="page-lead">Cadastre acordos uma vez. As regras vigentes alimentam cada fechamento mensal.</p>
        </div>
        <button className="button button-primary" onClick={openCreate}>
          <span aria-hidden="true">＋</span> Novo profissional
        </button>
      </header>
      {error && <p className="alert alert-error" role="alert">{error}</p>}
      <section className="panel">
        <div className="panel-header">
          <div><h2>Equipe cadastrada</h2><p>Histórico de remuneração preservado por vigência.</p></div>
          <span className="count-pill">{professionals.filter((x) => x.active).length} ativos</span>
        </div>
        <div className="data-table-wrap">
          <table className="data-table">
            <thead><tr><th>Profissional</th><th>Contrato</th><th>Regras vigentes</th><th>Prazo de pagamento</th><th>Status</th><th></th></tr></thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={6} className="empty-row">Carregando equipe...</td></tr>
              ) : professionals.length === 0 ? (
                <tr><td colSpan={6} className="empty-row">Ainda não há profissionais cadastrados.</td></tr>
              ) : professionals.map((professional) => {
                const currentRules = professional.rules.filter((rule) =>
                  rule.effectiveFrom <= today() && (!rule.effectiveTo || rule.effectiveTo >= today()))
                const deadline = professional.paymentDeadlineType === 'FixedDay'
                  ? `Dia ${professional.paymentDay} · +${professional.paymentMonthOffset} mês(es)`
                  : professional.paymentDeadlineType === 'FifthBusinessDay'
                    ? `5º dia útil · +${professional.paymentMonthOffset} mês(es)`
                    : 'Não definido'
                return (
                  <Fragment key={professional.id}>
                    <tr key={professional.id}>
                      <td><strong className="person-name">{professional.name}</strong><small>{professional.email || professional.taxId || 'Sem documento'}</small></td>
                      <td>{professional.contractType}</td>
                      <td>
                        {currentRules.length === 0 ? <span className="muted-cell">Sem regra vigente</span> : (
                          <div className="rule-chips">
                            {currentRules.slice(0, 2).map((rule) => (
                              <span key={rule.id}>{ruleLabels[rule.type]} · {money.format(rule.amount)}</span>
                            ))}
                            {currentRules.length > 2 && <span>+{currentRules.length - 2}</span>}
                          </div>
                        )}
                      </td>
                      <td>{deadline}</td>
                      <td><span className={`tag ${professional.active ? 'tag-green' : 'tag-muted'}`}>{professional.active ? 'Ativo' : 'Inativo'}</span></td>
                      <td>
                        <div className="row-actions">
                          <button className="text-button" onClick={() => setExpandedId(expandedId === professional.id ? '' : professional.id)}>
                            Regras
                          </button>
                          <button className="text-button" onClick={() => openEdit(professional)}>Editar</button>
                        </div>
                      </td>
                    </tr>
                    {expandedId === professional.id && (
                      <tr key={`${professional.id}-rules`}>
                        <td colSpan={6} className="expanded-cell">
                          <div className="expanded-heading">
                            <strong>Histórico de remuneração</strong>
                            <button className="button button-small button-outline" onClick={() => {
                              setRuleFor(professional)
                              setRuleDraft(blankRule())
                              setFormError('')
                            }}>Adicionar regra</button>
                          </div>
                          {professional.rules.length === 0 ? (
                            <p className="muted-cell">Nenhuma regra cadastrada.</p>
                          ) : professional.rules.map((rule) => (
                            <div className="rule-history-row" key={rule.id}>
                              <span><b>{ruleLabels[rule.type]}</b> · {ruleDescription(rule)}</span>
                              <span>Desde {date.format(new Date(`${rule.effectiveFrom}T00:00:00`))}</span>
                            </div>
                          ))}
                          {professional.notes && <p className="note-line">{professional.notes}</p>}
                        </td>
                      </tr>
                    )}
                  </Fragment>
                )
              })}
            </tbody>
          </table>
        </div>
      </section>

      {showForm && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setShowForm(false)}>
          <section className="dialog dialog-wide" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">{editing ? 'PERFIL' : 'CADASTRO'}</p><h2>{editing ? 'Editar profissional' : 'Novo profissional'}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setShowForm(false)}>×</button>
            </div>
            <form onSubmit={saveProfessional}>
              <div className="form-grid">
                <label>Nome completo<input value={draft.name} onChange={(event) => setDraft({ ...draft, name: event.target.value })} required minLength={2} maxLength={160} /></label>
                <label>Tipo de contrato
                  <select value={draft.contractType} onChange={(event) => setDraft({ ...draft, contractType: event.target.value })}>
                    <option>PJ</option><option>Estágio</option><option>CLT</option><option>Autônomo</option><option>Outro</option>
                  </select>
                </label>
                <label>CPF/CNPJ<input value={draft.taxId} onChange={(event) => setDraft({ ...draft, taxId: event.target.value })} maxLength={18} /></label>
                <label>E-mail<input type="email" value={draft.email} onChange={(event) => setDraft({ ...draft, email: event.target.value })} maxLength={160} /></label>
                <label>Telefone<input value={draft.phone} onChange={(event) => setDraft({ ...draft, phone: event.target.value })} maxLength={30} /></label>
                <label>Dia do fechamento mensal<input type="number" min="1" max="31" value={draft.closingDay} onChange={(event) => setDraft({ ...draft, closingDay: event.target.value })} /></label>
                <label>Prazo de pagamento
                  <select value={draft.paymentDeadlineType} onChange={(event) => setDraft({ ...draft, paymentDeadlineType: event.target.value as Professional['paymentDeadlineType'] })}>
                    <option value="None">A definir</option><option value="FixedDay">Dia do mês</option><option value="FifthBusinessDay">5º dia útil</option>
                  </select>
                </label>
                {draft.paymentDeadlineType === 'FixedDay' && (
                  <label>Dia para pagamento<input type="number" min="1" max="31" value={draft.paymentDay} onChange={(event) => setDraft({ ...draft, paymentDay: event.target.value })} required /></label>
                )}
                {draft.paymentDeadlineType !== 'None' && (
                  <label>Mês do pagamento
                    <select value={draft.paymentMonthOffset} onChange={(event) => setDraft({ ...draft, paymentMonthOffset: event.target.value })}>
                      <option value="0">Mês de fechamento</option><option value="1">Mês seguinte</option><option value="2">Dois meses depois</option>
                    </select>
                  </label>
                )}
                <label className="field-span">Observações<input value={draft.notes} onChange={(event) => setDraft({ ...draft, notes: event.target.value })} maxLength={1000} /></label>
              </div>
              <label className="toggle-row">
                <input type="checkbox" checked={draft.active} onChange={(event) => setDraft({ ...draft, active: event.target.checked })} />
                <span>Profissional ativo</span>
              </label>
              {!editing && (
                <div className="rule-section">
                  <div className="expanded-heading">
                    <div><h3>Regras de remuneração</h3><p>O fechamento usará as regras vigentes na competência.</p></div>
                    <button className="button button-small button-outline" type="button" onClick={() => setDraft({ ...draft, rules: [...draft.rules, blankRule()] })}>＋ Regra</button>
                  </div>
                  {draft.rules.length === 0 ? <p className="muted-cell">Você pode cadastrar as regras agora ou depois.</p> :
                    draft.rules.map((rule, index) => renderRuleFields(rule, (next) => {
                      const rules = [...draft.rules]
                      rules[index] = next
                      setDraft({ ...draft, rules })
                    }, index))}
                </div>
              )}
              {editing && <p className="inline-hint">As regras existentes permanecem no histórico. Use “Regras” na lista para cadastrar uma nova vigência.</p>}
              {formError && <p className="alert alert-error" role="alert">{formError}</p>}
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setShowForm(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar profissional'}</button>
              </div>
            </form>
          </section>
        </div>
      )}

      {ruleFor && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setRuleFor(null)}>
          <section className="dialog dialog-wide" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">REMUNERAÇÃO</p><h2>Nova regra · {ruleFor.name}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setRuleFor(null)}>×</button>
            </div>
            <form onSubmit={addRule}>
              {renderRuleFields(ruleDraft, setRuleDraft, 0)}
              <p className="inline-hint">Uma regra com o mesmo nome encerra automaticamente sua vigência anterior. Fechamentos já aprovados não são alterados.</p>
              {formError && <p className="alert alert-error" role="alert">{formError}</p>}
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setRuleFor(null)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar regra'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
    </>
  )
}
