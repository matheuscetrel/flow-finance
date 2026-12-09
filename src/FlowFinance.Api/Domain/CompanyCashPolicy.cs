namespace FlowFinance.Api.Domain;

public class CompanyCashPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public bool CarryForwardBalance { get; set; }
    public DateOnly CycleGenerationStartCompetence { get; set; } = new(2026, 12, 1);
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
