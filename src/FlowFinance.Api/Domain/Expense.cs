namespace FlowFinance.Api.Domain;

public class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public required string Description { get; set; }
    public required string Category { get; set; }
    public DateOnly Competence { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<ExpensePayment> Payments { get; set; } = new List<ExpensePayment>();
}
