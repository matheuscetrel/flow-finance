namespace FlowFinance.Api.Domain;

public class CycleExpenseAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FinancialCycleId { get; set; }
    public FinancialCycle FinancialCycle { get; set; } = null!;
    public Guid ExpenseId { get; set; }
    public Expense Expense { get; set; } = null!;
    public CycleExpenseAllocationType AllocationType { get; set; }
    public decimal InputValue { get; set; }
    public decimal AllocatedAmount { get; set; }
    public decimal RoundingAdjustment { get; set; }
    public string? Justification { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
