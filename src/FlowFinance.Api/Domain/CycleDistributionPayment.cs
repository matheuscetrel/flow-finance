namespace FlowFinance.Api.Domain;

public class CycleDistributionPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CycleDistributionId { get; set; }
    public CycleDistribution CycleDistribution { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
