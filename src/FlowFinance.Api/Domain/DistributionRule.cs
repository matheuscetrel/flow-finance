namespace FlowFinance.Api.Domain;

public class DistributionRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ContractLineId { get; set; }
    public ContractLine ContractLine { get; set; } = null!;
    public Guid BeneficiaryId { get; set; }
    public Beneficiary Beneficiary { get; set; } = null!;
    public Guid? PayingContractId { get; set; }
    public ClientContract? PayingContract { get; set; }
    public required string Name { get; set; }
    public DistributionBaseType BaseType { get; set; }
    public RuleConfigurationStatus ConfigurationStatus { get; set; } = RuleConfigurationStatus.Configured;
    public string? FormulaJson { get; set; }
    public string ParametersJson { get; set; } = "{}";
    public bool OnlyWhenGrossIsPositive { get; set; }
    public int CalculationOrder { get; set; }
    public DistributionPaymentDateType PaymentDateType { get; set; } = DistributionPaymentDateType.CycleReceiptDate;
    public int? PaymentDayOfMonth { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
