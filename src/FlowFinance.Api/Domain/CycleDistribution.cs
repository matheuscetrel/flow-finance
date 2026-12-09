namespace FlowFinance.Api.Domain;

public class CycleDistribution
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SourceCycleId { get; set; }
    public FinancialCycle SourceCycle { get; set; } = null!;
    public Guid PayingCycleId { get; set; }
    public FinancialCycle PayingCycle { get; set; } = null!;
    public Guid? FinancialCycleLineId { get; set; }
    public FinancialCycleLine? FinancialCycleLine { get; set; }
    public Guid? DistributionRuleId { get; set; }
    public DistributionRule? DistributionRule { get; set; }
    public Guid BeneficiaryId { get; set; }
    public Beneficiary Beneficiary { get; set; } = null!;
    public required string RuleNameSnapshot { get; set; }
    public RuleConfigurationStatus ConfigurationStatus { get; set; } = RuleConfigurationStatus.Configured;
    public string? FormulaSnapshotJson { get; set; }
    public string BaseValuesSnapshotJson { get; set; } = "{}";
    public decimal? ExpectedAmount { get; set; }
    public decimal? AdjustedAmount { get; set; }
    public string? AdjustmentJustification { get; set; }
    public DateOnly? PaymentDueDate { get; set; }
    public CycleDistributionStatus Status { get; set; } = CycleDistributionStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<CycleDistributionPayment> Payments { get; set; } = [];
}
