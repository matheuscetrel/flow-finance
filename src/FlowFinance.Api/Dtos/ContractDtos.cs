using System.ComponentModel.DataAnnotations;

namespace FlowFinance.Api.Dtos;

/// <summary>Dados para criar um contrato ativo de cliente.</summary>
public sealed record CreateClientContractRequest
{
    [Required]
    public required Guid CompanyId { get; init; }

    [Required]
    public required Guid ClientId { get; init; }

    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")]
    public required string Name { get; init; }

    [MaxLength(80)]
    public string? Reference { get; init; }

    [Required]
    public required DateOnly EffectiveFrom { get; init; }

    public DateOnly? EffectiveTo { get; init; }

    [Required, RegularExpression("Active|Suspended|Ended")]
    public required string Status { get; init; }

    [Required, RegularExpression("NthBusinessDay|FixedDayOfMonth|LastDayOfMonth")]
    public required string ReceiptRuleType { get; init; }

    [Range(1, 23)]
    public int? ReceiptBusinessDayNumber { get; init; }

    [Range(1, 31)]
    public int? ReceiptDayOfMonth { get; init; }
}

/// <summary>Dados editáveis de um contrato sem alterar sua regra de recebimento.</summary>
public sealed record UpdateClientContractRequest
{
    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")]
    public required string Name { get; init; }

    [MaxLength(80)]
    public string? Reference { get; init; }

    [Required, RegularExpression("Active|Suspended|Ended")]
    public required string Status { get; init; }

    public DateOnly? EffectiveTo { get; init; }
}

/// <summary>Dados para adicionar ou versionar uma linha faturável do contrato.</summary>
public sealed record ContractLineRequest
{
    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")]
    public required string Name { get; init; }

    [Required, RegularExpression("Fixed|Hours|Variable")]
    public required string AmountType { get; init; }

    [Required]
    public required DateOnly EffectiveFrom { get; init; }

    public DateOnly? EffectiveTo { get; init; }

    [Range(0.01, 999999999999.99)]
    public decimal? FixedAmount { get; init; }

    [Range(0.01, 999999999999.99)]
    public decimal? HourlyRate { get; init; }

    public bool Active { get; init; } = true;
}

public sealed record AddContractReceiptScheduleRequest
{
    [Required, RegularExpression("NthBusinessDay|FixedDayOfMonth|LastDayOfMonth")]
    public required string RuleType { get; init; }

    [Range(1, 23)]
    public int? BusinessDayNumber { get; init; }

    [Range(1, 31)]
    public int? DayOfMonth { get; init; }

    [Required]
    public required DateOnly EffectiveFrom { get; init; }

    public DateOnly? EffectiveTo { get; init; }
}

/// <summary>Uma linha faturável e seus termos vigentes.</summary>
public sealed record ContractLineResponse(
    Guid Id,
    string Name,
    string AmountType,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    decimal? FixedAmount,
    decimal? HourlyRate,
    bool Active);

public sealed record ContractReceiptScheduleResponse(
    Guid Id,
    string RuleType,
    int? BusinessDayNumber,
    int? DayOfMonth,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);

/// <summary>Um contrato, sua empresa recebedora, cliente e linhas faturáveis.</summary>
public sealed record ClientContractResponse(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid ClientId,
    string ClientName,
    string Name,
    string? Reference,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status,
    string ReceiptRuleType,
    int? ReceiptBusinessDayNumber,
    int? ReceiptDayOfMonth,
    IReadOnlyList<ContractLineResponse> Lines,
    IReadOnlyList<ContractReceiptScheduleResponse> ReceiptSchedules);
