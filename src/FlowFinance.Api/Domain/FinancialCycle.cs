namespace FlowFinance.Api.Domain;

public class FinancialCycle
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid ContractId { get; set; }
    public ClientContract Contract { get; set; } = null!;
    public Guid? ReceiptScheduleId { get; set; }
    public ContractReceiptSchedule? ReceiptSchedule { get; set; }
    public DateOnly Competence { get; set; }
    public DateOnly ReceiptDate { get; set; }
    public FinancialCycleStatus Status { get; set; } = FinancialCycleStatus.AwaitingReceipt;
    public decimal ExpectedGrossAmount { get; set; }
    public decimal CarryForwardBalanceApplied { get; set; }
    public decimal OwnerRemainder { get; set; }
    public bool DeficitConfirmed { get; set; }
    public string? DeficitJustification { get; set; }
    public string RulesSnapshotJson { get; set; } = "[]";
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? ReopenedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Revenue? Revenue { get; set; }
    public ICollection<FinancialCycleLine> Lines { get; set; } = [];
    public ICollection<CycleDistribution> SourceDistributions { get; set; } = [];
    public ICollection<CycleDistribution> PayingDistributions { get; set; } = [];
    public ICollection<CycleExpenseAllocation> ExpenseAllocations { get; set; } = [];
    public ICollection<CycleAuditEvent> AuditEvents { get; set; } = [];
}
