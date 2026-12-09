namespace FlowFinance.Api.Domain;

public class RevenueReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RevenueId { get; set; }
    public Revenue Revenue { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateOnly ReceivedOn { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
