namespace FlowFinance.Api.Domain;

public enum ContractStatus
{
    Active,
    Suspended,
    Ended
}

public enum ContractReceiptRuleType
{
    NthBusinessDay,
    FixedDayOfMonth,
    LastDayOfMonth
}

public enum ContractLineAmountType
{
    Fixed,
    Hours,
    Variable
}

public enum BeneficiaryType
{
    Professional,
    Owner,
    Supplier,
    Tax,
    Accountant,
    CashReserve
}

public enum DistributionBaseType
{
    FixedAmount,
    PercentOfGross,
    PercentOfNet,
    TaxPercentOfGross,
    HoursTimesRate,
    Formula,
    Remainder
}

public enum RuleConfigurationStatus
{
    Configured,
    Pending,
    Disabled
}

public enum DistributionPaymentDateType
{
    CycleReceiptDate,
    FixedDayOfMonth
}

public enum FinancialCycleStatus
{
    AwaitingReceipt,
    UnderReview,
    Confirmed,
    Completed,
    Reopened
}

public enum CycleDistributionStatus
{
    Pending,
    PartiallyPaid,
    Paid,
    Cancelled
}

public enum CycleExpenseAllocationType
{
    Direct,
    Percentage,
    FixedAmount
}

public enum CashMovementDirection
{
    Inflow,
    Outflow
}

public enum CashMovementSourceType
{
    RevenueReceipt,
    ExpensePayment,
    ProfessionalPayment,
    CycleDistributionPayment
}

public enum LegacyImportDecisionStatus
{
    Pending,
    Include,
    Exclude
}
