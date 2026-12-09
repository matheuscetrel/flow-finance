namespace FlowFinance.Api.Domain;

public class CycleAuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FinancialCycleId { get; set; }
    public FinancialCycle FinancialCycle { get; set; } = null!;
    public Guid? ActorUserId { get; set; }
    public AppUser? ActorUser { get; set; }
    public required string ActorDisplayName { get; set; }
    public required string Action { get; set; }
    public string? Justification { get; set; }
    public string? BeforeSnapshotJson { get; set; }
    public string? AfterSnapshotJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
