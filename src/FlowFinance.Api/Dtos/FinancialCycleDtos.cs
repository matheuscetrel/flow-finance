using System.ComponentModel.DataAnnotations;

namespace FlowFinance.Api.Dtos;

public sealed record GenerateFinancialCyclesRequest
{
    [Range(1, 9999)]
    public int Year { get; init; }

    [Range(1, 12)]
    public int Month { get; init; }

    public Guid? ContractId { get; init; }
    public Guid? ReceiptScheduleId { get; init; }
}

public sealed record DraftLineInputRequest
{
    [Required] public Guid ContractLineId { get; init; }
    [Range(typeof(decimal), "0", "9999999999999999")] public decimal? Hours { get; init; }
    [Range(typeof(decimal), "0", "9999999999999999")] public decimal? Amount { get; init; }
}

public sealed record DraftPaymentRequest
{
    [Required] public Guid BeneficiaryId { get; init; }
    [Required, MinLength(1), MaxLength(200)] public required string RuleName { get; init; }
    [Range(typeof(decimal), "0.01", "9999999999999999")] public decimal Amount { get; init; }
    [Required] public DateOnly PaidOn { get; init; }
}

public sealed record FinancialClosingDraftRequest
{
    [Range(1, 9999)] public int Year { get; init; }
    [Range(1, 12)] public int Month { get; init; }
    [Required] public Guid ContractId { get; init; }
    [Required] public Guid ReceiptScheduleId { get; init; }
    [Range(typeof(decimal), "0.01", "9999999999999999")] public decimal ReceivedAmount { get; init; }
    [Required] public DateOnly ReceivedOn { get; init; }
    public IReadOnlyList<DraftLineInputRequest> LineInputs { get; init; } = [];
    public IReadOnlyList<DraftPaymentRequest> Payments { get; init; } = [];
    [MaxLength(1000)] public string? Notes { get; init; }
}

public sealed record UpdateFinancialCycleLineInputRequest
{
    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal? Hours { get; init; }

    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal? Amount { get; init; }

    [Required, MinLength(3), MaxLength(1000), RegularExpression(@".*\S.*")]
    public required string Justification { get; init; }
}

public sealed record CycleActionRequest
{
    [Required, MinLength(3), MaxLength(1000), RegularExpression(@".*\S.*")]
    public required string Justification { get; init; }
}

public sealed record CompleteFinancialCycleRequest
{
    public bool ConfirmDeficit { get; init; }

    [MaxLength(1000)]
    public string? DeficitJustification { get; init; }

    [Required, MinLength(3), MaxLength(1000), RegularExpression(@".*\S.*")]
    public required string Justification { get; init; }
}

public sealed record AdjustCycleDistributionRequest
{
    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal AdjustedAmount { get; init; }

    [Required, MinLength(3), MaxLength(1000), RegularExpression(@".*\S.*")]
    public required string Justification { get; init; }
}

public sealed record CycleDistributionPaymentRequest
{
    [Required]
    public Guid RequestId { get; init; }

    [Range(typeof(decimal), "0.01", "9999999999999999")]
    public decimal Amount { get; init; }

    [Required]
    public DateOnly PaidOn { get; init; }

    [MaxLength(1000)]
    public string? Notes { get; init; }
}

public sealed record CreateCycleExpenseAllocationRequest
{
    [Required]
    public Guid ExpenseId { get; init; }

    [Required, RegularExpression("Direct|Percentage|FixedAmount")]
    public required string AllocationType { get; init; }

    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal? InputValue { get; init; }

    [Required, MinLength(3), MaxLength(1000), RegularExpression(@".*\S.*")]
    public required string Justification { get; init; }
}

public sealed record CycleExpenseAllocationResponse(
    Guid Id,
    Guid ExpenseId,
    string Description,
    decimal ExpenseAmount,
    decimal PaidAmount,
    decimal AllocatedAmount,
    decimal PendingAmount,
    string AllocationType,
    decimal InputValue,
    DateOnly DueDate,
    string? Justification);

public sealed record UpdateCompanyCashPolicyRequest
{
    public bool CarryForwardBalance { get; init; }

    [Required]
    public DateOnly CycleGenerationStartCompetence { get; init; }
}

public sealed record CompanyCashPolicyResponse(
    Guid CompanyId,
    string CompanyName,
    bool CarryForwardBalance,
    DateOnly CycleGenerationStartCompetence);

public sealed record FinancialCycleLineResponse(
    Guid ContractLineId,
    string Name,
    string AmountType,
    decimal? QuantityOrHours,
    decimal? UnitRate,
    decimal? GrossAmount,
    bool InputRequired);

public sealed record CycleDistributionPaymentResponse(
    Guid Id,
    decimal Amount,
    DateOnly PaidOn,
    string? Notes);

public sealed record FinancialCycleReceiptResponse(
    Guid Id,
    decimal Amount,
    DateOnly ReceivedOn,
    string? Notes);

public sealed record CycleDistributionResponse(
    Guid Id,
    Guid SourceCycleId,
    Guid PayingCycleId,
    Guid BeneficiaryId,
    string BeneficiaryName,
    string RuleName,
    decimal? ExpectedAmount,
    decimal PaidAmount,
    decimal? PendingAmount,
    DateOnly? PaymentDueDate,
    string Status,
    bool IsSourceCycle,
    string? FormulaSnapshotJson,
    string BaseValuesSnapshotJson,
    IReadOnlyList<CycleDistributionPaymentResponse> Payments);

public sealed record CycleAuditEventResponse(
    Guid Id,
    string ActorDisplayName,
    string Action,
    string? Justification,
    string? BeforeSnapshotJson,
    string? AfterSnapshotJson,
    DateTimeOffset CreatedAt);

public sealed record FinancialCycleResponse(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid ClientId,
    string ClientName,
    Guid ContractId,
    string ContractName,
    Guid? ReceiptScheduleId,
    string OccurrenceLabel,
    DateOnly Competence,
    DateOnly ReceiptDate,
    string Status,
    decimal? ExpectedGrossAmount,
    decimal ReceivedAmount,
    Guid? RevenueId,
    decimal? PendingReceiptAmount,
    IReadOnlyList<FinancialCycleReceiptResponse> Receipts,
    decimal? OwnerRemainder,
    bool CalculationComplete,
    IReadOnlyList<string> PendingItems,
    IReadOnlyList<FinancialCycleLineResponse> Lines,
    IReadOnlyList<CycleDistributionResponse> Distributions,
    IReadOnlyList<CycleExpenseAllocationResponse> ExpenseAllocations,
    IReadOnlyList<CycleAuditEventResponse> History);

public sealed record FinancialCycleGenerationResponse(
    DateOnly Competence,
    int CreatedCount,
    int ExistingCount,
    int SkippedBeforeStartCount,
    int SkippedWithoutLinesCount,
    int InitializedPolicyCount,
    IReadOnlyList<FinancialCycleResponse> CreatedCycles);
