namespace FlowFinance.Api.Domain;

public class ContractReceiptSchedule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ContractId { get; set; }
    public ClientContract Contract { get; set; } = null!;
    public ContractReceiptRuleType RuleType { get; set; }
    public int? BusinessDayNumber { get; set; }
    public int? DayOfMonth { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
