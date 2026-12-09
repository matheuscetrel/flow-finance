namespace FlowFinance.Api.Domain;

public class ProfessionalPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClosingId { get; set; }
    public ProfessionalClosing Closing { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
