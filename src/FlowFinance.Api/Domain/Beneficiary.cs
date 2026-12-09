namespace FlowFinance.Api.Domain;

public class Beneficiary
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public BeneficiaryType Type { get; set; }
    public Guid? ProfessionalId { get; set; }
    public Professional? Professional { get; set; }
    public Guid? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
