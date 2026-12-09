namespace FlowFinance.Api.Domain;

public class ProfessionalClosingLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClosingId { get; set; }
    public ProfessionalClosing Closing { get; set; } = null!;
    public Guid? CompensationRuleId { get; set; }
    public required string Type { get; set; }
    public required string Description { get; set; }
    public decimal Quantity { get; set; } = 1;
    public decimal UnitAmount { get; set; }
    public decimal Amount { get; set; }
    public string? Justification { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
