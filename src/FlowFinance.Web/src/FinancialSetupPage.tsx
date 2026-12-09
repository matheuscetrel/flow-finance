import { useCallback, useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import {
  apiRequestWithSession,
  type Beneficiary,
  type ClientContract,
  type Company,
  type ContractLine,
  type DistributionExpression,
  type DistributionRule,
  type Party,
  type Professional,
} from './api'

type Props = {
  token: string
  companies: Company[]
  onUnauthorized: () => void
}

type RuleBaseType = DistributionRule['baseType']

const moneyFormatter = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const dateFormatter = new Intl.DateTimeFormat('pt-BR', { timeZone: 'UTC' })

const today = () => {
  const now = new Date()
  return new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 10)
}

function formatDate(value: string) {
  return dateFormatter.format(new Date(`${value}T00:00:00Z`))
}

function formatMoney(value: number) {
  return moneyFormatter.format(value)
}

function firstDayOfMonth(value: FormDataEntryValue | null) {
  const month = String(value ?? '')
  return month ? `${month}-01` : ''
}

function lastDayOfMonth(value: FormDataEntryValue | null) {
  const month = String(value ?? '')
  if (!month) return null
  const [year, monthNumber] = month.split('-').map(Number)
  return new Date(Date.UTC(year, monthNumber, 0)).toISOString().slice(0, 10)
}

function ruleBaseLabel(value: RuleBaseType) {
  return ({
    FixedAmount: 'Valor fixo',
    PercentOfGross: '% do bruto',
    PercentOfNet: '% do líquido',
    TaxPercentOfGross: 'Imposto sobre bruto',
    HoursTimesRate: 'Horas × valor/hora',
    Formula: 'Fórmula personalizada',
    Remainder: 'Sobra',
  })[value]
}

function parameterLabel(value: RuleBaseType) {
  return ({
    FixedAmount: 'Valor devido (R$)',
    PercentOfGross: 'Percentual do bruto (%)',
    PercentOfNet: 'Percentual do líquido (%)',
    TaxPercentOfGross: 'Percentual de imposto (%)',
    HoursTimesRate: 'Valor repassado por hora (R$)',
  } as Partial<Record<RuleBaseType, string>>)[value] ?? ''
}

const contractStatusLabel: Record<ClientContract['status'], string> = {
  Active: 'Ativo',
  Suspended: 'Suspenso',
  Ended: 'Encerrado',
}

const beneficiaryTypeLabels: Record<Beneficiary['type'], string> = {
  Professional: 'Profissional',
  Owner: 'Sócio',
  Supplier: 'Prestador',
  Tax: 'Imposto',
  Accountant: 'Contador',
  CashReserve: 'Caixa / reserva',
}

function errorText(error: unknown) {
  return error instanceof Error ? error.message : 'Não foi possível concluir a operação.'
}

function expressionReference(baseName: string): DistributionExpression {
  return { operator: 'BaseReference', baseName }
}

function expressionOperation(
  operator: DistributionExpression['operator'],
  ...arguments_: DistributionExpression[]
): DistributionExpression {
  return { operator, arguments: arguments_ }
}

function defaultRuleFormula(baseType: RuleBaseType): {
  formula: DistributionExpression
  parameters: Record<string, number>
} {
  switch (baseType) {
    case 'FixedAmount':
      return { formula: expressionReference('amount'), parameters: { amount: 0 } }
    case 'PercentOfGross':
    case 'TaxPercentOfGross':
      return {
        formula: expressionOperation('Percent', expressionReference('line.gross'), expressionReference('rate')),
        parameters: { rate: 6 },
      }
    case 'PercentOfNet':
      return {
        formula: expressionOperation('Percent', expressionReference('line.net'), expressionReference('rate')),
        parameters: { rate: 50 },
      }
    case 'HoursTimesRate':
      return {
        formula: expressionOperation('Multiply', expressionReference('line.hours'), expressionReference('rate')),
        parameters: { rate: 40 },
      }
    case 'Remainder':
      return { formula: expressionReference('line.remaining'), parameters: {} }
    case 'Formula':
      return {
        formula: expressionOperation('Percent', expressionReference('line.gross'), expressionReference('rate')),
        parameters: { rate: 1 },
      }
  }
}

export function FinancialSetupPage({ token, companies, onUnauthorized }: Props) {
  const [tab, setTab] = useState<'contracts' | 'beneficiaries'>('contracts')
  const [clients, setClients] = useState<Party[]>([])
  const [professionals, setProfessionals] = useState<Professional[]>([])
  const [suppliers, setSuppliers] = useState<Party[]>([])
  const [contracts, setContracts] = useState<ClientContract[]>([])
  const [beneficiaries, setBeneficiaries] = useState<Beneficiary[]>([])
  const [rules, setRules] = useState<DistributionRule[]>([])
  const [selectedContractId, setSelectedContractId] = useState('')
  const [selectedLineId, setSelectedLineId] = useState('')
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [contractFormOpen, setContractFormOpen] = useState(false)
  const [editingContract, setEditingContract] = useState<ClientContract | null>(null)
  const [lineFormOpen, setLineFormOpen] = useState(false)
  const [editingLine, setEditingLine] = useState<ContractLine | null>(null)
  const [beneficiaryFormOpen, setBeneficiaryFormOpen] = useState(false)
  const [editingBeneficiary, setEditingBeneficiary] = useState<Beneficiary | null>(null)
  const [ruleFormOpen, setRuleFormOpen] = useState(false)
  const [ruleBaseType, setRuleBaseType] = useState<RuleBaseType>('FixedAmount')
  const [ruleStatus, setRuleStatus] = useState<DistributionRule['configurationStatus']>('Pending')
  const [onlyWhenGrossIsPositive, setOnlyWhenGrossIsPositive] = useState(true)
  const [ruleParameterValue, setRuleParameterValue] = useState('')
  const [formulaJson, setFormulaJson] = useState('')
  const [parametersJson, setParametersJson] = useState('{}')

  const selectedContract = contracts.find((contract) => contract.id === selectedContractId) ?? null
  const selectedLine = selectedContract?.lines.find((line) => line.id === selectedLineId) ?? null
  const eligiblePayingContracts = useMemo(
    () => contracts.filter((contract) => contract.companyId === selectedContract?.companyId),
    [contracts, selectedContract?.companyId],
  )

  const load = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      const [clientRows, contractRows, beneficiaryRows, professionalRows, supplierRows] = await Promise.all([
        apiRequestWithSession<Party[]>('/api/clients', token, onUnauthorized),
        apiRequestWithSession<ClientContract[]>('/api/contracts', token, onUnauthorized),
        apiRequestWithSession<Beneficiary[]>('/api/beneficiaries', token, onUnauthorized),
        apiRequestWithSession<Professional[]>('/api/professionals', token, onUnauthorized),
        apiRequestWithSession<Party[]>('/api/suppliers', token, onUnauthorized),
      ])
      setClients(clientRows)
      setContracts(contractRows)
      setBeneficiaries(beneficiaryRows)
      setProfessionals(professionalRows)
      setSuppliers(supplierRows)
      setSelectedContractId((current) =>
        current && contractRows.some((contract) => contract.id === current)
          ? current
          : contractRows[0]?.id ?? '',
      )
    } catch (requestError) {
      setError(errorText(requestError))
    } finally {
      setLoading(false)
    }
  }, [onUnauthorized, token])

  const loadRules = useCallback(async () => {
    const contract = contracts.find((item) => item.id === selectedContractId)
    if (!contract?.lines.some((line) => line.id === selectedLineId)) {
      setRules([])
      return
    }
    setError('')
    try {
      const rows = await apiRequestWithSession<DistributionRule[]>(
        `/api/contracts/${selectedContractId}/lines/${selectedLineId}/distribution-rules`,
        token,
        onUnauthorized,
      )
      setRules(rows)
    } catch (requestError) {
      setError(errorText(requestError))
    }
  }, [contracts, onUnauthorized, selectedContractId, selectedLineId, token])

  useEffect(() => { void load() }, [load])
  useEffect(() => { void loadRules() }, [loadRules])
  useEffect(() => {
    if (!selectedContract) {
      setSelectedLineId('')
      return
    }
    setSelectedLineId((current) =>
      current && selectedContract.lines.some((line) => line.id === current)
        ? current
        : selectedContract.lines[0]?.id ?? '',
    )
  }, [selectedContract])

  function openContractForm(contract?: ClientContract) {
    setEditingContract(contract ?? null)
    setContractFormOpen(true)
    setError('')
  }

  async function saveContract(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const isEditing = editingContract !== null
    const receiptRuleType = String(form.get('receiptRuleType') ?? 'NthBusinessDay')
    const body = isEditing
      ? {
          name: String(form.get('name') ?? '').trim(),
          reference: String(form.get('reference') ?? '').trim() || null,
          status: String(form.get('status') ?? 'Active'),
          effectiveTo: String(form.get('effectiveTo') ?? '') || null,
        }
      : {
          companyId: String(form.get('companyId') ?? ''),
          clientId: String(form.get('clientId') ?? ''),
          name: String(form.get('name') ?? '').trim(),
          reference: String(form.get('reference') ?? '').trim() || null,
          effectiveFrom: firstDayOfMonth(form.get('effectiveFrom')),
          effectiveTo: lastDayOfMonth(form.get('effectiveTo')),
          status: String(form.get('status') ?? 'Active'),
          receiptRuleType,
          receiptBusinessDayNumber: receiptRuleType === 'NthBusinessDay'
            ? Number(form.get('receiptBusinessDayNumber'))
            : null,
          receiptDayOfMonth: receiptRuleType === 'FixedDayOfMonth'
            ? Number(form.get('receiptDayOfMonth'))
            : null,
        }

    setSaving(true)
    setError('')
    try {
      const saved = await apiRequestWithSession<ClientContract>(
        isEditing ? `/api/contracts/${editingContract.id}` : '/api/contracts',
        token,
        onUnauthorized,
        { method: isEditing ? 'PUT' : 'POST', body: JSON.stringify(body) },
      )
      setContractFormOpen(false)
      setEditingContract(null)
      await load()
      setSelectedContractId(saved.id)
    } catch (requestError) {
      setError(errorText(requestError))
    } finally {
      setSaving(false)
    }
  }

  function openLineForm(line?: ContractLine) {
    setEditingLine(line ?? null)
    setLineFormOpen(true)
    setError('')
  }

  async function saveLine(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!selectedContract) return
    const form = new FormData(event.currentTarget)
    const amountType = String(form.get('amountType') ?? 'Variable')
    const body = {
      name: String(form.get('name') ?? '').trim(),
      amountType,
      effectiveFrom: firstDayOfMonth(form.get('effectiveFrom')),
      effectiveTo: lastDayOfMonth(form.get('effectiveTo')),
      fixedAmount: amountType === 'Fixed' ? Number(form.get('fixedAmount')) : null,
      hourlyRate: amountType === 'Hours' ? Number(form.get('hourlyRate')) : null,
      active: form.get('active') === 'on',
    }
    setSaving(true)
    setError('')
    try {
      const path = editingLine
        ? `/api/contracts/${selectedContract.id}/lines/${editingLine.id}`
        : `/api/contracts/${selectedContract.id}/lines`
      const saved = await apiRequestWithSession<ContractLine>(path, token, onUnauthorized, {
        method: editingLine ? 'PUT' : 'POST',
        body: JSON.stringify(body),
      })
      setLineFormOpen(false)
      setEditingLine(null)
      await load()
      setSelectedContractId(selectedContract.id)
      setSelectedLineId(saved.id)
    } catch (requestError) {
      setError(errorText(requestError))
    } finally {
      setSaving(false)
    }
  }

  function openBeneficiaryForm(beneficiary?: Beneficiary) {
    setEditingBeneficiary(beneficiary ?? null)
    setBeneficiaryFormOpen(true)
    setError('')
  }

  async function saveBeneficiary(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const isEditing = editingBeneficiary !== null
    const type = String(form.get('type') ?? 'Professional')
    const body = isEditing
      ? { name: String(form.get('name') ?? '').trim(), active: form.get('active') === 'on' }
      : {
          name: String(form.get('name') ?? '').trim(),
          type,
          professionalId: type === 'Professional' ? String(form.get('professionalId') ?? '') || null : null,
          supplierId: type === 'Supplier' ? String(form.get('supplierId') ?? '') || null : null,
        }
    setSaving(true)
    setError('')
    try {
      await apiRequestWithSession<Beneficiary>(
        isEditing ? `/api/beneficiaries/${editingBeneficiary.id}` : '/api/beneficiaries',
        token,
        onUnauthorized,
        { method: isEditing ? 'PUT' : 'POST', body: JSON.stringify(body) },
      )
      setBeneficiaryFormOpen(false)
      setEditingBeneficiary(null)
      await load()
    } catch (requestError) {
      setError(errorText(requestError))
    } finally {
      setSaving(false)
    }
  }

  function openRuleForm() {
    setRuleBaseType('FixedAmount')
    setRuleStatus('Pending')
    setOnlyWhenGrossIsPositive(true)
    setRuleParameterValue('')
    setFormulaJson(JSON.stringify(defaultRuleFormula('FixedAmount').formula, null, 2))
    setParametersJson('{}')
    setRuleFormOpen(true)
    setError('')
  }

  function changeRuleBaseType(value: RuleBaseType) {
    const defaults = defaultRuleFormula(value)
    setRuleBaseType(value)
    setOnlyWhenGrossIsPositive(value === 'FixedAmount' || value === 'TaxPercentOfGross')
    setRuleParameterValue('')
    setFormulaJson(value === 'Formula' ? '' : JSON.stringify(defaults.formula, null, 2))
    setParametersJson('{}')
  }

  async function saveRule(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!selectedContract || !selectedLine) return
    const form = new FormData(event.currentTarget)
    const isConfigured = ruleStatus === 'Configured'
    let formula: DistributionExpression | null = null
    let parameters: Record<string, number> = {}
    try {
      if (isConfigured && ruleBaseType === 'Formula') {
        parameters = JSON.parse(String(form.get('parameters') ?? '{}')) as Record<string, number>
        formula = JSON.parse(String(form.get('formula') ?? '{}')) as DistributionExpression
      } else if (isConfigured) {
        const defaults = defaultRuleFormula(ruleBaseType)
        formula = defaults.formula
        const parameterName = Object.keys(defaults.parameters)[0]
        if (parameterName) {
          const value = Number(form.get('parameterValue'))
          if (!Number.isFinite(value) || value <= 0) {
            setError('Informe um valor positivo para a regra.')
            return
          }
          parameters = { [parameterName]: value }
        }
      }
    } catch {
      setError('Fórmula ou parâmetros em JSON inválido.')
      return
    }
    const paymentDateType = String(form.get('paymentDateType') ?? 'CycleReceiptDate')
    const body = {
      beneficiaryId: String(form.get('beneficiaryId') ?? ''),
      payingContractId: String(form.get('payingContractId') ?? '') || null,
      name: String(form.get('name') ?? '').trim(),
      baseType: ruleBaseType,
      configurationStatus: ruleStatus,
      formula,
      parameters,
      onlyWhenGrossIsPositive,
      calculationOrder: Number(form.get('calculationOrder')),
      paymentDateType,
      paymentDayOfMonth: paymentDateType === 'FixedDayOfMonth' ? Number(form.get('paymentDayOfMonth')) : null,
      effectiveFrom: firstDayOfMonth(form.get('effectiveFrom')),
      effectiveTo: lastDayOfMonth(form.get('effectiveTo')),
    }
    setSaving(true)
    setError('')
    try {
      await apiRequestWithSession<DistributionRule>(
        `/api/contracts/${selectedContract.id}/lines/${selectedLine.id}/distribution-rules`,
        token,
        onUnauthorized,
        { method: 'POST', body: JSON.stringify(body) },
      )
      setRuleFormOpen(false)
      await loadRules()
      await load()
    } catch (requestError) {
      setError(errorText(requestError))
    } finally {
      setSaving(false)
    }
  }

  async function endRule(event: FormEvent<HTMLFormElement>, rule: DistributionRule) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    setSaving(true)
    setError('')
    try {
      await apiRequestWithSession<DistributionRule>(
        `/api/distribution-rules/${rule.id}/effective-to`,
        token,
        onUnauthorized,
        { method: 'PUT', body: JSON.stringify({ effectiveTo: lastDayOfMonth(form.get('effectiveTo')) }) },
      )
      await loadRules()
    } catch (requestError) {
      setError(errorText(requestError))
    } finally {
      setSaving(false)
    }
  }

  const activeBeneficiaries = beneficiaries.filter((beneficiary) => beneficiary.active)

  return (
    <>
      <header className="page-heading">
        <div>
          <p className="eyebrow">CADASTROS FINANCEIROS</p>
          <h1>Contratos e regras</h1>
          <p className="page-lead">Configure contratos, linhas faturáveis e distribuições com vigência.</p>
        </div>
        {tab === 'contracts' && (
          <button className="button button-primary" onClick={() => openContractForm()}>＋ Novo contrato</button>
        )}
        {tab === 'beneficiaries' && (
          <button className="button button-primary" onClick={() => openBeneficiaryForm()}>＋ Novo beneficiário</button>
        )}
      </header>

      <div className="filters" role="tablist" aria-label="Cadastros financeiros">
        <button className={`button ${tab === 'contracts' ? 'button-primary' : 'button-outline'}`}
          role="tab" aria-selected={tab === 'contracts'} onClick={() => setTab('contracts')}>
          Contratos e linhas
        </button>
        <button className={`button ${tab === 'beneficiaries' ? 'button-primary' : 'button-outline'}`}
          role="tab" aria-selected={tab === 'beneficiaries'} onClick={() => setTab('beneficiaries')}>
          Beneficiários
        </button>
      </div>

      {error && <p className="alert alert-error" role="alert">{error}</p>}
      {loading ? <p className="loading-state">Carregando cadastros...</p> : tab === 'contracts' ? (
        <div className="dashboard-grid financial-setup-grid">
          <section className="panel">
            <div className="panel-header">
              <div><h2>Contratos</h2><p>{contracts.length} contrato(s) cadastrado(s)</p></div>
            </div>
            <div className="data-table-wrap">
              <table className="data-table">
                <thead><tr><th>Contrato / cliente</th><th>Empresa</th><th>Vigência</th><th>Status</th><th></th></tr></thead>
                <tbody>
                  {contracts.length === 0 ? (
                    <tr><td colSpan={5} className="empty-row">Cadastre clientes antes de criar contratos.</td></tr>
                  ) : contracts.map((contract) => (
                    <tr key={contract.id} className={selectedContractId === contract.id ? 'selected-row' : ''}>
                      <td><strong>{contract.name}</strong><small>{contract.clientName}</small></td>
                      <td>{contract.companyName}</td>
                      <td>{formatDate(contract.effectiveFrom)}{contract.effectiveTo ? ` a ${formatDate(contract.effectiveTo)}` : ' em diante'}</td>
                      <td><span className="tag tag-muted">{contractStatusLabel[contract.status]}</span></td>
                      <td><button className="text-button" onClick={() => setSelectedContractId(contract.id)}>Abrir</button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          <section className="panel">
            {selectedContract ? (
              <>
                <div className="panel-header">
                  <div><h2>{selectedContract.name}</h2><p>{selectedContract.clientName} · {selectedContract.companyName}</p></div>
                  <button className="text-button" onClick={() => openContractForm(selectedContract)}>Editar</button>
                </div>
                <div className="setup-details">
                  <span>Recebimento</span>
                  <strong>
                    {selectedContract.receiptRuleType === 'NthBusinessDay'
                      ? `${selectedContract.receiptBusinessDayNumber}º dia útil`
                      : selectedContract.receiptRuleType === 'FixedDayOfMonth'
                        ? `Dia ${selectedContract.receiptDayOfMonth}`
                        : 'Último dia do mês'}
                  </strong>
                  <span>Vigência</span>
                  <strong>{formatDate(selectedContract.effectiveFrom)}{selectedContract.effectiveTo ? ` a ${formatDate(selectedContract.effectiveTo)}` : ' em diante'}</strong>
                </div>
                <div className="panel-header setup-subheader">
                  <div><h2>Linhas faturáveis</h2><p>Valores e quantidades com vigência própria.</p></div>
                  <button className="button button-outline" onClick={() => openLineForm()}>＋ Linha</button>
                </div>
                <div className="data-table-wrap">
                  <table className="data-table">
                    <thead><tr><th>Linha</th><th>Tipo</th><th>Valor</th><th>Vigência</th><th></th></tr></thead>
                    <tbody>
                      {selectedContract.lines.length === 0 ? (
                        <tr><td colSpan={5} className="empty-row">Nenhuma linha faturável cadastrada.</td></tr>
                      ) : selectedContract.lines.map((line) => (
                        <tr key={line.id} className={selectedLineId === line.id ? 'selected-row' : ''}>
                          <td><strong>{line.name}</strong><small>{line.active ? 'Ativa' : 'Inativa'}</small></td>
                          <td>{line.amountType === 'Fixed' ? 'Fixo' : line.amountType === 'Hours' ? 'Horas' : 'Variável'}</td>
                          <td>{line.fixedAmount !== null ? formatMoney(line.fixedAmount) : line.hourlyRate !== null ? `${formatMoney(line.hourlyRate)} / h` : 'Por competência'}</td>
                          <td>{formatDate(line.effectiveFrom)}{line.effectiveTo ? ` a ${formatDate(line.effectiveTo)}` : ' em diante'}</td>
                          <td>
                            <button className="text-button" onClick={() => setSelectedLineId(line.id)}>Regras</button>
                            <button className="text-button" onClick={() => openLineForm(line)}>Editar</button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                {selectedLine && (
                  <section className="setup-rules">
                    <div className="panel-header">
                      <div><h2>Distribuições · {selectedLine.name}</h2><p>Regras ordenadas por cálculo e vigência.</p></div>
                      <button className="button button-outline" onClick={openRuleForm}>＋ Regra</button>
                    </div>
                    <div className="data-table-wrap">
                      <table className="data-table">
                        <thead><tr><th>Regra / beneficiário</th><th>Base</th><th>Ordem</th><th>Vigência</th><th></th></tr></thead>
                        <tbody>
                          {rules.length === 0 ? (
                            <tr><td colSpan={5} className="empty-row">Nenhuma regra cadastrada para esta linha.</td></tr>
                          ) : rules.map((rule) => (
                            <tr key={rule.id}>
                              <td><strong>{rule.name}</strong><small>{beneficiaries.find((item) => item.id === rule.beneficiaryId)?.name ?? 'Beneficiário indisponível'} · {rule.configurationStatus === 'Configured' ? 'Configurada' : rule.configurationStatus === 'Pending' ? 'Pendente' : 'Desativada'}</small></td>
                              <td>{ruleBaseLabel(rule.baseType)}</td>
                              <td>{rule.calculationOrder}</td>
                              <td>{formatDate(rule.effectiveFrom)}{rule.effectiveTo ? ` a ${formatDate(rule.effectiveTo)}` : ' em diante'}</td>
                              <td>{!rule.effectiveTo && (
                                <form className="rule-end-form" onSubmit={(event) => void endRule(event, rule)}>
                                  <input aria-label={`Competência final da regra ${rule.name}`} name="effectiveTo" type="month" min={rule.effectiveFrom.slice(0, 7)} defaultValue={today().slice(0, 7)} required />
                                  <button className="text-button" type="submit" disabled={saving}>Encerrar</button>
                                </form>
                              )}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </section>
                )}
              </>
            ) : (
              <div className="empty-dashboard"><strong>Selecione um contrato</strong><p>Os detalhes, linhas e regras aparecerão aqui.</p></div>
            )}
          </section>
        </div>
      ) : (
        <section className="panel">
          <div className="panel-header"><div><h2>Beneficiários</h2><p>Profissionais, sócios, prestadores, impostos e reservas.</p></div></div>
          <div className="data-table-wrap">
            <table className="data-table">
              <thead><tr><th>Beneficiário</th><th>Tipo</th><th>Vínculo</th><th>Status</th><th></th></tr></thead>
              <tbody>
                {beneficiaries.length === 0 ? (
                  <tr><td colSpan={5} className="empty-row">Nenhum beneficiário cadastrado.</td></tr>
                ) : beneficiaries.map((beneficiary) => (
                  <tr key={beneficiary.id}>
                    <td><strong>{beneficiary.name}</strong></td>
                    <td>{beneficiaryTypeLabels[beneficiary.type]}</td>
                    <td>{beneficiary.professionalId
                      ? professionals.find((item) => item.id === beneficiary.professionalId)?.name ?? 'Profissional'
                      : beneficiary.supplierId
                        ? suppliers.find((item) => item.id === beneficiary.supplierId)?.name ?? 'Prestador'
                        : '—'}</td>
                    <td><span className={`tag ${beneficiary.active ? 'tag-green' : 'tag-muted'}`}>{beneficiary.active ? 'Ativo' : 'Inativo'}</span></td>
                    <td><button className="text-button" onClick={() => openBeneficiaryForm(beneficiary)}>Editar</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {contractFormOpen && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setContractFormOpen(false)}>
          <section className="dialog" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">CONTRATOS</p><h2>{editingContract ? 'Editar contrato' : 'Novo contrato'}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setContractFormOpen(false)}>×</button>
            </div>
            <form onSubmit={(event) => void saveContract(event)}>
              <div className="form-grid">
                {!editingContract && <>
                  <label>Empresa recebedora<select name="companyId" required defaultValue={companies.find((item) => item.active)?.id ?? ''}>
                    {companies.filter((item) => item.active).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
                  </select></label>
                  <label>Cliente<select name="clientId" required defaultValue={clients.find((item) => item.active)?.id ?? ''}>
                    {clients.filter((item) => item.active).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
                  </select></label>
                </>}
                <label className="field-span">Nome do contrato<input name="name" required minLength={2} maxLength={160} defaultValue={editingContract?.name ?? ''} /></label>
                <label>Referência<input name="reference" maxLength={80} defaultValue={editingContract?.reference ?? ''} /></label>
                {!editingContract && <>
                  <label>Início da vigência<input name="effectiveFrom" type="date" required defaultValue={today()} /></label>
                  <label>Regra de recebimento<select name="receiptRuleType" defaultValue="NthBusinessDay">
                    <option value="NthBusinessDay">N-ésimo dia útil</option>
                    <option value="FixedDayOfMonth">Dia fixo do mês</option>
                    <option value="LastDayOfMonth">Último dia do mês</option>
                  </select></label>
                  <label>Dia útil<input name="receiptBusinessDayNumber" type="number" min={1} max={23} defaultValue={5} /></label>
                  <label>Dia do mês<input name="receiptDayOfMonth" type="number" min={1} max={31} defaultValue={15} /></label>
                </>}
                <label>Fim da vigência<input name="effectiveTo" type="date" defaultValue={editingContract?.effectiveTo ?? ''} /></label>
                <label>Status<select name="status" defaultValue={editingContract?.status ?? 'Active'}>
                  <option value="Active">Ativo</option><option value="Suspended">Suspenso</option><option value="Ended">Encerrado</option>
                </select></label>
              </div>
              <p className="panel-footnote">Ao encerrar ou suspender um contrato, ciclos já gerados permanecem preservados.</p>
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setContractFormOpen(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar contrato'}</button>
              </div>
            </form>
          </section>
        </div>
      )}

      {lineFormOpen && selectedContract && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setLineFormOpen(false)}>
          <section className="dialog" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">{selectedContract.name}</p><h2>{editingLine ? 'Editar linha' : 'Nova linha faturável'}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setLineFormOpen(false)}>×</button>
            </div>
            <form onSubmit={(event) => void saveLine(event)}>
              <div className="form-grid">
                <label className="field-span">Nome da linha<input name="name" required minLength={2} maxLength={160} defaultValue={editingLine?.name ?? ''} /></label>
                <label>Tipo de cobrança<select name="amountType" defaultValue={editingLine?.amountType ?? 'Variable'}>
                  <option value="Fixed">Valor fixo</option><option value="Hours">Horas × valor/hora</option><option value="Variable">Valor por competência</option>
                </select></label>
                <label>Início da vigência<input name="effectiveFrom" type="date" required defaultValue={editingLine?.effectiveFrom ?? today()} /></label>
                <label>Fim da vigência<input name="effectiveTo" type="date" defaultValue={editingLine?.effectiveTo ?? ''} /></label>
                <label>Valor fixo<input name="fixedAmount" type="number" min="0.01" step="0.01" defaultValue={editingLine?.fixedAmount ?? ''} /></label>
                <label>Valor por hora<input name="hourlyRate" type="number" min="0.01" step="0.01" defaultValue={editingLine?.hourlyRate ?? ''} /></label>
              </div>
              <label className="toggle-row"><input type="checkbox" name="active" defaultChecked={editingLine?.active ?? true} /><span>Linha ativa</span></label>
              <p className="panel-footnote">Para mudar preços sem alterar competências concluídas, crie uma nova linha com vigência futura.</p>
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setLineFormOpen(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar linha'}</button>
              </div>
            </form>
          </section>
        </div>
      )}

      {beneficiaryFormOpen && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setBeneficiaryFormOpen(false)}>
          <section className="dialog" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">DISTRIBUIÇÕES</p><h2>{editingBeneficiary ? 'Editar beneficiário' : 'Novo beneficiário'}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setBeneficiaryFormOpen(false)}>×</button>
            </div>
            <form onSubmit={(event) => void saveBeneficiary(event)}>
              <label>Nome<input name="name" required minLength={2} maxLength={160} defaultValue={editingBeneficiary?.name ?? ''} /></label>
              {!editingBeneficiary && <>
                <label>Tipo<select name="type" defaultValue="Professional">
                  <option value="Professional">Profissional</option><option value="Owner">Sócio</option>
                  <option value="Supplier">Prestador</option><option value="Tax">Imposto</option>
                  <option value="Accountant">Contador</option><option value="CashReserve">Caixa / reserva</option>
                </select></label>
                <label>Profissional vinculado (opcional)<select name="professionalId" defaultValue="">
                  <option value="">Sem vínculo</option>{professionals.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
                </select></label>
                <label>Prestador vinculado (opcional)<select name="supplierId" defaultValue="">
                  <option value="">Sem vínculo</option>{suppliers.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
                </select></label>
              </>}
              {editingBeneficiary && <label className="toggle-row"><input type="checkbox" name="active" defaultChecked={editingBeneficiary.active} /><span>Beneficiário ativo</span></label>}
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setBeneficiaryFormOpen(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving}>{saving ? 'Salvando...' : 'Salvar beneficiário'}</button>
              </div>
            </form>
          </section>
        </div>
      )}

      {ruleFormOpen && selectedContract && selectedLine && (
        <div className="dialog-backdrop" onMouseDown={() => !saving && setRuleFormOpen(false)}>
          <section className="dialog dialog-wide" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">{selectedContract.name} · {selectedLine.name}</p><h2>Nova regra de distribuição</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={() => setRuleFormOpen(false)}>×</button>
            </div>
            <form onSubmit={(event) => void saveRule(event)}>
              <div className="form-grid">
                <label>Nome da regra<input name="name" required minLength={2} maxLength={160} /></label>
                <label>Beneficiário<select name="beneficiaryId" required defaultValue="">
                  <option value="" disabled>Selecione</option>{activeBeneficiaries.map((item) => <option key={item.id} value={item.id}>{item.name} · {beneficiaryTypeLabels[item.type]}</option>)}
                </select></label>
                <label>Base de cálculo<select value={ruleBaseType} onChange={(event) => changeRuleBaseType(event.target.value as RuleBaseType)}>
                  <option value="FixedAmount">Valor fixo</option><option value="PercentOfGross">% do bruto</option>
                  <option value="PercentOfNet">% do líquido</option><option value="TaxPercentOfGross">Imposto sobre bruto</option>
                  <option value="HoursTimesRate">Horas × valor repassado</option><option value="Formula">Fórmula personalizada</option>
                  <option value="Remainder">Sobra</option>
                </select></label>
                <label>Status<select value={ruleStatus} onChange={(event) => setRuleStatus(event.target.value as DistributionRule['configurationStatus'])}>
                  <option value="Configured">Configurada</option><option value="Pending">Pendente de conferência</option><option value="Disabled">Desativada</option>
                </select></label>
                <label>Ordem de cálculo<input name="calculationOrder" type="number" min={1} max={1000} required /></label>
                <label>Contrato pagador<select name="payingContractId" defaultValue="">
                  <option value="">Este ciclo</option>{eligiblePayingContracts.map((contract) => <option key={contract.id} value={contract.id}>{contract.name} · {contract.clientName}</option>)}
                </select></label>
                <label>Data de pagamento<select name="paymentDateType" defaultValue="CycleReceiptDate">
                  <option value="CycleReceiptDate">Data do ciclo</option><option value="FixedDayOfMonth">Dia fixo do mês</option>
                </select></label>
                <label>Dia do mês (se fixo)<input name="paymentDayOfMonth" type="number" min={1} max={31} defaultValue={15} /></label>
                <label>Competência inicial<input name="effectiveFrom" type="month" min={selectedLine.effectiveFrom.slice(0, 7)} required /></label>
                <label>Competência final<input name="effectiveTo" type="month" min={selectedLine.effectiveFrom.slice(0, 7)} max={selectedLine.effectiveTo?.slice(0, 7)} /></label>
                {ruleStatus === 'Configured' && ruleBaseType !== 'Formula' && ruleBaseType !== 'Remainder' && (
                  <label className="field-span">{parameterLabel(ruleBaseType)}
                    <input name="parameterValue" type="number" min="0.01" step="0.01" value={ruleParameterValue}
                      onChange={(event) => setRuleParameterValue(event.target.value)} required />
                  </label>
                )}
                {ruleStatus === 'Configured' && ruleBaseType === 'Formula' && <>
                  <label className="field-span">Fórmula JSON<textarea name="formula" value={formulaJson} onChange={(event) => setFormulaJson(event.target.value)} rows={7} spellCheck={false} required /></label>
                  <label className="field-span">Parâmetros JSON<textarea name="parameters" value={parametersJson} onChange={(event) => setParametersJson(event.target.value)} rows={3} spellCheck={false} required /></label>
                </>}
              </div>
              <label className="toggle-row"><input type="checkbox" name="onlyWhenGrossIsPositive" checked={onlyWhenGrossIsPositive}
                disabled={ruleBaseType === 'FixedAmount' || ruleBaseType === 'TaxPercentOfGross'}
                onChange={(event) => setOnlyWhenGrossIsPositive(event.target.checked)} /><span>Aplicar somente se houver receita na linha</span></label>
              <p className="panel-footnote">Impostos devem vir antes das demais regras e a sobra por último. Para versionar regras futuras, encerre as vigentes no mês anterior. Fórmula personalizada aceita operações seguras; a API valida fórmula, ordem e vigência.</p>
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={() => setRuleFormOpen(false)} disabled={saving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={saving || activeBeneficiaries.length === 0}>{saving ? 'Salvando...' : 'Salvar regra'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
    </>
  )
}
