namespace FlowFinance.Api.Domain;

public class Revenue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public required string Description { get; set; }
    public string? Reference { get; set; }
    public DateOnly Competence { get; set; }
    public DateOnly? IssuedOn { get; set; }
    public DateOnly ExpectedReceiptDate { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal WithheldAmount { get; set; }
    public Guid? FinancialCycleId { get; set; }
    public FinancialCycle? FinancialCycle { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<RevenueReceipt> Receipts { get; set; } = new List<RevenueReceipt>();
}
