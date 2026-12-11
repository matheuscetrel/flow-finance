export type Company = {
  id: string
  name: string
  tradeName?: string | null
  taxId?: string | null
  active: boolean
}

export type Party = {
  id: string
  name: string
  taxId?: string | null
  email?: string | null
  phone?: string | null
  active: boolean
}

export type RevenueReceipt = {
  id: string
  amount: number
  receivedOn: string
  notes?: string | null
}

export type Revenue = {
  id: string
  companyId: string
  companyName: string
  clientId: string
  clientName: string
  description: string
  reference?: string | null
  competence: string
  issuedOn?: string | null
  expectedReceiptDate: string
  grossAmount: number
  withheldAmount: number
  expectedAmount: number
  receivedAmount: number
  pendingAmount: number
  status: string
  notes?: string | null
  receipts: RevenueReceipt[]
}

export type ExpensePayment = {
  id: string
  amount: number
  paidOn: string
  notes?: string
}

export type Expense = {
  id: string
  companyId: string
  companyName: string
  supplierId?: string | null
  supplierName?: string | null
  description: string
  category: string
  competence: string
  dueDate: string
  amount: number
  paidAmount: number
  pendingAmount: number
  status: string
  notes?: string | null
  payments: ExpensePayment[]
}

export type CashFlowDay = {
  date: string
  realizedInflows: number
  projectedInflows: number
  realizedOutflows: number
  projectedOutflows: number
  inflows: number
  outflows: number
  net: number
  cumulativeBalance: number
  events: CashFlowEvent[]
}

export type CashFlowEvent = {
  date: string
  description: string
  companyName: string
  kind: string
  direction: 'Entrada' | 'Saída'
  isRealized: boolean
  amount: number
}

export type CashFlow = {
  year: number
  month: number
  view: string
  days: CashFlowDay[]
  totalInflows: number
  totalOutflows: number
  net: number
  startingBalance: number
  availableAmount: number
  committedAmount: number
}

export type FinancialCycleLine = {
  contractLineId: string
  name: string
  amountType: 'Fixed' | 'Hours' | 'Variable'
  quantityOrHours: number | null
  unitRate: number | null
  grossAmount: number | null
  inputRequired: boolean
}

export type FinancialCycleReceipt = {
  id: string
  amount: number
  receivedOn: string
  notes: string | null
}

export type CycleDistributionPayment = {
  id: string
  amount: number
  paidOn: string
  notes?: string | null
}

export type CycleDistribution = {
  id: string
  sourceCycleId: string
  payingCycleId: string
  beneficiaryId: string
  beneficiaryName: string
  ruleName: string
  expectedAmount: number | null
  paidAmount: number
  pendingAmount: number | null
  paymentDueDate: string | null
  status: string
  isSourceCycle: boolean
  formulaSnapshotJson: string | null
  baseValuesSnapshotJson: string
  payments: CycleDistributionPayment[]
}

export type CycleExpenseAllocation = {
  id: string
  expenseId: string
  description: string
  expenseAmount: number
  paidAmount: number
  allocatedAmount: number
  pendingAmount: number
  allocationType: string
  inputValue: number
  dueDate: string
  justification: string | null
}

export type CycleAuditEvent = {
  id: string
  actorDisplayName: string
  action: string
  justification: string | null
  beforeSnapshotJson: string | null
  afterSnapshotJson: string | null
  createdAt: string
}

export type FinancialCycle = {
  id: string
  companyId: string
  companyName: string
  clientId: string
  clientName: string
  contractId: string
  contractName: string
  receiptScheduleId: string | null
  occurrenceLabel: string
  competence: string
  receiptDate: string
  status: string
  expectedGrossAmount: number | null
  receivedAmount: number
  revenueId: string | null
  pendingReceiptAmount: number | null
  receipts: FinancialCycleReceipt[]
  ownerRemainder: number | null
  calculationComplete: boolean
  pendingItems: string[]
  lines: FinancialCycleLine[]
  distributions: CycleDistribution[]
  expenseAllocations: CycleExpenseAllocation[]
  history: CycleAuditEvent[]
}

export type CompanyCashPolicy = {
  companyId: string
  companyName: string
  carryForwardBalance: boolean
  cycleGenerationStartCompetence: string
}

export type ProfessionalRule = {
  id: string
  name: string
  type: 'MonthlyFixed' | 'Hourly' | 'Project' | 'Benefit'
  amount: number
  monthlyHours?: number | null
  effectiveFrom: string
  effectiveTo?: string | null
}

export type Professional = {
  id: string
  name: string
  contractType: string
  taxId?: string | null
  email?: string | null
  phone?: string | null
  closingDay?: number | null
  paymentDeadlineType: 'None' | 'FixedDay' | 'FifthBusinessDay'
  paymentDay?: number | null
  paymentMonthOffset: number
  notes?: string | null
  active: boolean
  rules: ProfessionalRule[]
}

export type ProfessionalClosingLine = {
  id: string
  compensationRuleId?: string | null
  type: string
  description: string
  quantity: number
  unitAmount: number
  amount: number
  justification?: string | null
}

export type ProfessionalPayment = {
  id: string
  amount: number
  paidOn: string
  notes?: string | null
}

export type ProfessionalClosing = {
  id: string
  professionalId: string
  professionalName: string
  contractType: string
  year: number
  month: number
  closingDate: string
  dueDate?: string | null
  paymentDeadlineDescription: string
  status: string
  calculatedAmount: number
  approvedAmount?: number | null
  paidAmount: number
  pendingAmount: number
  approvedAt?: string | null
  lines: ProfessionalClosingLine[]
  payments: ProfessionalPayment[]
}

export type LegacyExpensePaymentCandidate = {
  expensePaymentId: string
  companyId: string
  companyName: string
  expenseDescription: string
  amount: number
  paidOn: string
}

export type LegacyPaymentReview = {
  professionalPaymentId: string
  professionalName: string
  closingYear: number
  closingMonth: number
  amount: number
  paidOn: string
  notes: string | null
  status: 'Pending' | 'Include' | 'Exclude'
  companyId: string | null
  matchedExpensePaymentId: string | null
  decisionJustification: string | null
  candidates: LegacyExpensePaymentCandidate[]
}

export type InvoiceImport = {
  id: string
  fileName: string
  status: string
  pageCount: number
  extractedText: string
  suggestedNumber?: string | null
  suggestedIssueDate?: string | null
  suggestedGrossAmount?: string | null
  suggestedServiceDescription?: string | null
  createdAt: string
}

export type InvoiceImportSummary = {
  id: string
  fileName: string
  status: string
  pageCount: number
  createdAt: string
  revenueId?: string | null
}

export type ContractLine = {
  id: string
  name: string
  amountType: 'Fixed' | 'Hours' | 'Variable'
  effectiveFrom: string
  effectiveTo: string | null
  fixedAmount: number | null
  hourlyRate: number | null
  active: boolean
}

export type ContractReceiptSchedule = {
  id: string
  ruleType: 'NthBusinessDay' | 'FixedDayOfMonth' | 'LastDayOfMonth'
  businessDayNumber: number | null
  dayOfMonth: number | null
  effectiveFrom: string
  effectiveTo: string | null
}

export type ClientContract = {
  id: string
  companyId: string
  companyName: string
  clientId: string
  clientName: string
  name: string
  reference: string | null
  effectiveFrom: string
  effectiveTo: string | null
  status: 'Active' | 'Suspended' | 'Ended'
  receiptRuleType: 'NthBusinessDay' | 'FixedDayOfMonth' | 'LastDayOfMonth'
  receiptBusinessDayNumber: number | null
  receiptDayOfMonth: number | null
  lines: ContractLine[]
  receiptSchedules: ContractReceiptSchedule[]
}

export type Beneficiary = {
  id: string
  name: string
  type: 'Professional' | 'Owner' | 'Supplier' | 'Tax' | 'Accountant' | 'CashReserve'
  professionalId: string | null
  supplierId: string | null
  active: boolean
}

export type DistributionExpression = {
  operator: 'Constant' | 'BaseReference' | 'Add' | 'Subtract' | 'Multiply' | 'Percent' | 'Minimum' | 'Maximum'
  value?: number
  baseName?: string
  arguments?: DistributionExpression[]
}

export type DistributionRule = {
  id: string
  contractLineId: string
  beneficiaryId: string
  payingContractId: string | null
  name: string
  baseType: 'FixedAmount' | 'PercentOfGross' | 'PercentOfNet' | 'TaxPercentOfGross' | 'HoursTimesRate' | 'Formula' | 'Remainder'
  configurationStatus: 'Configured' | 'Pending' | 'Disabled'
  formula: DistributionExpression | null
  parameters: Record<string, number>
  onlyWhenGrossIsPositive: boolean
  calculationOrder: number
  resultBaseName: string
  paymentDateType: 'CycleReceiptDate' | 'FixedDayOfMonth'
  paymentDayOfMonth: number | null
  effectiveFrom: string
  effectiveTo: string | null
}

export class ApiError extends Error {
  public readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
    this.name = 'ApiError'
  }
}

const API_URL = import.meta.env.DEV ? 'http://localhost:5265' : ''

export async function apiRequest<T>(
  path: string,
  token: string,
  options: RequestInit = {},
): Promise<T> {
  const headers = new Headers(options.headers)
  if (token) headers.set('Authorization', `Bearer ${token}`)
  headers.set('Accept', 'application/json')
  if (options.body && !(options.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  const response = await fetch(`${API_URL}${path}`, { ...options, headers })
  if (!response.ok) {
    throw new ApiError(response.status, await responseError(response))
  }

  return (await response.json()) as T
}

export async function apiRequestWithSession<T>(
  path: string,
  token: string,
  onUnauthorized: () => void,
  options: RequestInit = {},
): Promise<T> {
  try {
    return await apiRequest<T>(path, token, options)
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      onUnauthorized()
    }
    throw error
  }
}

export async function apiBlobRequestWithSession(
  path: string,
  token: string,
  onUnauthorized: () => void,
): Promise<Blob> {
  const headers = new Headers({ Authorization: `Bearer ${token}` })
  const response = await fetch(`${API_URL}${path}`, { headers })
  if (!response.ok) {
    const error = new ApiError(response.status, await responseError(response))
    if (error.status === 401) onUnauthorized()
    throw error
  }

  return response.blob()
}

async function responseError(response: Response): Promise<string> {
  const body = await response.text()
  if (!body) return `Falha na requisição (${response.status}).`

  try {
    const parsed: unknown = JSON.parse(body)
    if (typeof parsed === 'string') return parsed
    if (typeof parsed === 'object' && parsed !== null) {
      if ('detail' in parsed && typeof parsed.detail === 'string') return parsed.detail
      if ('message' in parsed && typeof parsed.message === 'string') return parsed.message
      if ('errors' in parsed && typeof parsed.errors === 'object' && parsed.errors !== null) {
        const messages = Object.values(parsed.errors).flatMap((value) =>
          Array.isArray(value) ? value.filter((message): message is string => typeof message === 'string') : [],
        )
        if (messages.length > 0) return messages.join(' ')
      }
      if ('title' in parsed && typeof parsed.title === 'string') return parsed.title
    }
  } catch {
    return body
  }

  return body
}
