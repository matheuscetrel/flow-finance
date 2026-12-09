using System.ComponentModel.DataAnnotations;

namespace FlowFinance.Api.Dtos;

/// <summary>Dados para cadastrar um beneficiário de distribuições.</summary>
public sealed record CreateBeneficiaryRequest
{
    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")]
    public required string Name { get; init; }

    [Required, RegularExpression("Professional|Owner|Supplier|Tax|Accountant|CashReserve")]
    public required string Type { get; init; }

    public Guid? ProfessionalId { get; init; }
    public Guid? SupplierId { get; init; }
}

/// <summary>Dados para alterar a identificação ou ativação de um beneficiário.</summary>
public sealed record UpdateBeneficiaryRequest
{
    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")]
    public required string Name { get; init; }

    public bool Active { get; init; }
}

/// <summary>Expressão financeira composta apenas por operações permitidas.</summary>
public sealed record DistributionExpressionRequest
{
    [Required, RegularExpression("Constant|BaseReference|Add|Subtract|Multiply|Percent|Minimum|Maximum")]
    public required string Operator { get; init; }

    public decimal? Value { get; init; }
    [MaxLength(100)]
    public string? BaseName { get; init; }
    public IReadOnlyList<DistributionExpressionRequest>? Arguments { get; init; }
}

/// <summary>Dados para criar uma regra versionada de distribuição.</summary>
public sealed record CreateDistributionRuleRequest
{
    [Required]
    public required Guid BeneficiaryId { get; init; }

    public Guid? PayingContractId { get; init; }

    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")]
    public required string Name { get; init; }

    [Required, RegularExpression("FixedAmount|PercentOfGross|PercentOfNet|TaxPercentOfGross|HoursTimesRate|Formula|Remainder")]
    public required string BaseType { get; init; }

    [Required, RegularExpression("Configured|Pending|Disabled")]
    public required string ConfigurationStatus { get; init; }

    public DistributionExpressionRequest? Formula { get; init; }

    [Required]
    public required IReadOnlyDictionary<string, decimal> Parameters { get; init; }

    public bool OnlyWhenGrossIsPositive { get; init; }

    [Range(1, 1000)]
    public int CalculationOrder { get; init; }

    [Required, RegularExpression("CycleReceiptDate|FixedDayOfMonth")]
    public required string PaymentDateType { get; init; }

    [Range(1, 31)]
    public int? PaymentDayOfMonth { get; init; }

    [Required]
    public required DateOnly EffectiveFrom { get; init; }

    public DateOnly? EffectiveTo { get; init; }
}

/// <summary>Data de encerramento da vigência de uma regra existente.</summary>
public sealed record EndDistributionRuleRequest
{
    [Required]
    public required DateOnly EffectiveTo { get; init; }
}

/// <summary>Beneficiário habilitado para receber uma ou mais distribuições.</summary>
public sealed record BeneficiaryResponse(
    Guid Id,
    string Name,
    string Type,
    Guid? ProfessionalId,
    Guid? SupplierId,
    bool Active);

/// <summary>Regra de distribuição, seus parâmetros, vigência e base de saída.</summary>
public sealed record DistributionRuleResponse(
    Guid Id,
    Guid ContractLineId,
    Guid BeneficiaryId,
    Guid? PayingContractId,
    string Name,
    string BaseType,
    string ConfigurationStatus,
    DistributionExpressionRequest? Formula,
    IReadOnlyDictionary<string, decimal> Parameters,
    bool OnlyWhenGrossIsPositive,
    int CalculationOrder,
    string ResultBaseName,
    string PaymentDateType,
    int? PaymentDayOfMonth,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);
