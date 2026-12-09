namespace FlowFinance.Api.Domain;

public class ClientContract
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public required string Name { get; set; }
    public string? Reference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public ContractStatus Status { get; set; } = ContractStatus.Active;
    public ContractReceiptRuleType ReceiptRuleType { get; set; }
    public int? ReceiptBusinessDayNumber { get; set; }
    public int? ReceiptDayOfMonth { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<ContractLine> Lines { get; set; } = [];
    public ICollection<ContractReceiptSchedule> ReceiptSchedules { get; set; } = [];
}
