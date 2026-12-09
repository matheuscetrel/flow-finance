namespace FlowFinance.Api.Domain;

public class CashMovement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public CashMovementDirection Direction { get; set; }
    public CashMovementSourceType SourceType { get; set; }
    public Guid SourceId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public required string Description { get; set; }
    public bool IsLegacy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
