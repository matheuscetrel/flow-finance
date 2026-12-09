namespace FlowFinance.Api.Domain;

public class Professional
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string ContractType { get; set; }
    public string? TaxId { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public int? ClosingDay { get; set; }
    public required string PaymentDeadlineType { get; set; }
    public int? PaymentDay { get; set; }
    public int PaymentMonthOffset { get; set; }
    public string? Notes { get; set; }
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<ProfessionalCompensationRule> CompensationRules { get; set; } = [];
}
