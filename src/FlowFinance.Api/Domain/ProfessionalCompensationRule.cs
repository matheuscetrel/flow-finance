namespace FlowFinance.Api.Domain;

public class ProfessionalCompensationRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfessionalId { get; set; }
    public Professional Professional { get; set; } = null!;
    public required string Name { get; set; }
    public required string Type { get; set; }
    public decimal Amount { get; set; }
    public decimal? MonthlyHours { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
