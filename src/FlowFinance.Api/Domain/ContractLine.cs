namespace FlowFinance.Api.Domain;

public class ContractLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ContractId { get; set; }
    public ClientContract Contract { get; set; } = null!;
    public required string Name { get; set; }
    public ContractLineAmountType AmountType { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public decimal? FixedAmount { get; set; }
    public decimal? HourlyRate { get; set; }
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<DistributionRule> DistributionRules { get; set; } = [];
}
