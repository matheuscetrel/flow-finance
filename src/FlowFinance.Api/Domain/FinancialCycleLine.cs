namespace FlowFinance.Api.Domain;

public class FinancialCycleLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FinancialCycleId { get; set; }
    public FinancialCycle FinancialCycle { get; set; } = null!;
    public Guid ContractLineId { get; set; }
    public ContractLine ContractLine { get; set; } = null!;
    public required string LineNameSnapshot { get; set; }
    public ContractLineAmountType AmountTypeSnapshot { get; set; }
    public decimal QuantityOrHours { get; set; }
    public decimal UnitRate { get; set; }
    public decimal GrossAmount { get; set; }
    public string InputValuesJson { get; set; } = "{}";
    public string CalculationSnapshotJson { get; set; } = "[]";
}
