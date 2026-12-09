using System.Text.Json;
using System.Text.Json.Serialization;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Domain.Calculations;
using FlowFinance.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Services;

public sealed class FinancialConfigurationService(
    FlowFinanceDbContext db,
    IFinancialCyclesService financialCyclesService) : IFinancialConfigurationService
{
    private static readonly JsonSerializerOptions FormulaJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly HashSet<string> StandardBaseNames =
    [
        "line.gross",
        "line.net",
        "line.hours",
        "line.billingHourlyRate",
        "line.taxRate",
        "line.tax",
        "line.remaining"
    ];

    public async Task<IReadOnlyList<BeneficiaryResponse>> GetBeneficiariesAsync(
        CancellationToken cancellationToken)
    {
        var beneficiaries = await db.Beneficiaries.AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
        return beneficiaries.Select(Map).ToList();
    }

    public async Task<BeneficiaryResponse?> GetBeneficiaryAsync(Guid id, CancellationToken cancellationToken)
    {
        var beneficiary = await db.Beneficiaries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return beneficiary is null ? null : Map(beneficiary);
    }

    public async Task<BeneficiaryResponse> CreateBeneficiaryAsync(
        CreateBeneficiaryRequest request,
        CancellationToken cancellationToken)
    {
        var type = ParseEnum<BeneficiaryType>(request.Type, nameof(request.Type));
        if (request.ProfessionalId.HasValue && request.SupplierId.HasValue)
            throw new ArgumentException("Um beneficiário não pode apontar para profissional e fornecedor ao mesmo tempo.");

        if (request.ProfessionalId.HasValue &&
            !await db.Professionals.AnyAsync(
                x => x.Id == request.ProfessionalId.Value,
                cancellationToken))
        {
            throw new ArgumentException("O profissional informado não existe.", nameof(request.ProfessionalId));
        }

        if (request.SupplierId.HasValue &&
            !await db.Suppliers.AnyAsync(
                x => x.Id == request.SupplierId.Value,
                cancellationToken))
        {
            throw new ArgumentException("O fornecedor informado não existe.", nameof(request.SupplierId));
        }

        var beneficiary = new Beneficiary
        {
            Name = request.Name.Trim(),
            Type = type,
            ProfessionalId = request.ProfessionalId,
            SupplierId = request.SupplierId
        };
        db.Beneficiaries.Add(beneficiary);
        await db.SaveChangesAsync(cancellationToken);
        return Map(beneficiary);
    }

    public async Task<BeneficiaryResponse?> UpdateBeneficiaryAsync(
        Guid id,
        UpdateBeneficiaryRequest request,
        CancellationToken cancellationToken)
    {
        var beneficiary = await db.Beneficiaries.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (beneficiary is null)
            return null;

        beneficiary.Name = request.Name.Trim();
        beneficiary.Active = request.Active;
        beneficiary.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(beneficiary);
    }

    public async Task<IReadOnlyList<DistributionRuleResponse>?> GetDistributionRulesAsync(
        Guid contractId,
        Guid lineId,
        CancellationToken cancellationToken)
    {
        var lineExists = await db.ContractLines.AnyAsync(
            x => x.Id == lineId && x.ContractId == contractId,
            cancellationToken);
        if (!lineExists)
            return null;

        var rules = await db.DistributionRules.AsNoTracking()
            .Where(x => x.ContractLineId == lineId)
            .OrderBy(x => x.CalculationOrder)
            .ThenBy(x => x.EffectiveFrom)
            .ToListAsync(cancellationToken);
        return rules.Select(Map).ToList();
    }

    public async Task<DistributionRuleResponse?> GetDistributionRuleAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var rule = await db.DistributionRules.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return rule is null ? null : Map(rule);
    }

    public async Task<DistributionRuleResponse?> CreateDistributionRuleAsync(
        Guid contractId,
        Guid lineId,
        CreateDistributionRuleRequest request,
        CancellationToken cancellationToken)
    {
        var line = await db.ContractLines
            .Include(x => x.Contract)
            .FirstOrDefaultAsync(x => x.Id == lineId && x.ContractId == contractId, cancellationToken);
        if (line is null)
            return null;

        ValidateRuleDates(line, request.EffectiveFrom, request.EffectiveTo);
        var baseType = ParseEnum<DistributionBaseType>(request.BaseType, nameof(request.BaseType));
        var configurationStatus = ParseEnum<RuleConfigurationStatus>(
            request.ConfigurationStatus,
            nameof(request.ConfigurationStatus));
        var paymentDateType = ParseEnum<DistributionPaymentDateType>(
            request.PaymentDateType,
            nameof(request.PaymentDateType));
        ValidatePaymentDate(paymentDateType, request.PaymentDayOfMonth);
        ValidateParameters(request.Parameters);

        var beneficiary = await db.Beneficiaries.FirstOrDefaultAsync(
            x => x.Id == request.BeneficiaryId && x.Active,
            cancellationToken);
        if (beneficiary is null)
            throw new ArgumentException("Selecione um beneficiário ativo.", nameof(request.BeneficiaryId));

        if (baseType == DistributionBaseType.Remainder && beneficiary.Type != BeneficiaryType.Owner)
            throw new ArgumentException("A sobra deve ser atribuída a um beneficiário do tipo sócio.", nameof(request.BeneficiaryId));
        if (baseType == DistributionBaseType.TaxPercentOfGross && beneficiary.Type != BeneficiaryType.Tax)
            throw new ArgumentException("Impostos devem ser atribuídos a um beneficiário do tipo imposto.", nameof(request.BeneficiaryId));

        if (request.PayingContractId.HasValue)
        {
            var payingContract = await db.ClientContracts.FirstOrDefaultAsync(
                x => x.Id == request.PayingContractId.Value,
                cancellationToken);
            if (payingContract is null)
                throw new ArgumentException("O contrato pagador não existe.", nameof(request.PayingContractId));
            if (payingContract.CompanyId != line.Contract.CompanyId)
                throw new ArgumentException("O contrato pagador deve pertencer à mesma empresa recebedora.");
        }

        var overlappingRules = await db.DistributionRules.AsNoTracking()
            .Where(x => x.ContractLineId == lineId &&
                (!request.EffectiveTo.HasValue || x.EffectiveFrom <= request.EffectiveTo.Value) &&
                (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= request.EffectiveFrom))
            .ToListAsync(cancellationToken);
        ValidateCalculationOrder(baseType, request.CalculationOrder, overlappingRules);

        string? formulaJson = null;
        if (configurationStatus == RuleConfigurationStatus.Configured)
        {
            if (request.Formula is null)
                throw new ArgumentException("Uma regra configurada precisa de uma fórmula.", nameof(request.Formula));

            var formula = ConvertExpression(request.Formula);
            var allowedBaseNames = new HashSet<string>(StandardBaseNames, StringComparer.Ordinal);
            allowedBaseNames.UnionWith(request.Parameters.Keys);
            foreach (var existingRule in overlappingRules.Where(x => x.CalculationOrder < request.CalculationOrder))
                allowedBaseNames.Add(ResultBaseName(existingRule.Id));

            DistributionFormulaEngine.Validate(formula, allowedBaseNames);
            if (baseType == DistributionBaseType.Remainder &&
                (formula.Operator != DistributionOperator.BaseReference ||
                 formula.BaseName != "line.remaining"))
            {
                throw new ArgumentException("A regra de sobra deve usar a base line.remaining.");
            }

            formulaJson = JsonSerializer.Serialize(formula, FormulaJsonOptions);
            ValidateFormulaForBaseType(baseType, formula, request.OnlyWhenGrossIsPositive);
        }
        else if (request.Formula is not null)
        {
            throw new ArgumentException("Uma regra pendente ou desativada não pode conter uma fórmula ativa.");
        }

        var rule = new DistributionRule
        {
            ContractLineId = lineId,
            BeneficiaryId = request.BeneficiaryId,
            PayingContractId = request.PayingContractId,
            Name = request.Name.Trim(),
            BaseType = baseType,
            ConfigurationStatus = configurationStatus,
            FormulaJson = formulaJson,
            ParametersJson = JsonSerializer.Serialize(request.Parameters),
            OnlyWhenGrossIsPositive = request.OnlyWhenGrossIsPositive,
            CalculationOrder = request.CalculationOrder,
            PaymentDateType = paymentDateType,
            PaymentDayOfMonth = request.PaymentDayOfMonth,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo
        };
        db.DistributionRules.Add(rule);
        await db.SaveChangesAsync(cancellationToken);
        await financialCyclesService.RecalculateLineCyclesAsync(
            lineId,
            request.EffectiveFrom,
            request.EffectiveTo,
            cancellationToken);
        return Map(rule);
    }

    public async Task<DistributionRuleResponse?> EndDistributionRuleAsync(
        Guid id,
        EndDistributionRuleRequest request,
        CancellationToken cancellationToken)
    {
        var rule = await db.DistributionRules.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (rule is null)
            return null;
        if (request.EffectiveTo < rule.EffectiveFrom)
            throw new ArgumentException("A data final da vigência não pode anteceder o início.");

        rule.EffectiveTo = request.EffectiveTo;
        await db.SaveChangesAsync(cancellationToken);
        await financialCyclesService.RecalculateLineCyclesAsync(
            rule.ContractLineId,
            rule.EffectiveFrom,
            rule.EffectiveTo,
            cancellationToken);
        return Map(rule);
    }

    private static void ValidateRuleDates(ContractLine line, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (effectiveFrom <= DateOnly.MinValue || effectiveTo < effectiveFrom)
            throw new ArgumentException("Informe uma vigência válida para a regra.");
        if (effectiveFrom < line.EffectiveFrom ||
            (line.EffectiveTo.HasValue && (!effectiveTo.HasValue || effectiveTo > line.EffectiveTo)))
        {
            throw new ArgumentException("A vigência da regra deve permanecer dentro da vigência da linha.");
        }
    }

    private static void ValidatePaymentDate(
        DistributionPaymentDateType paymentDateType,
        int? paymentDayOfMonth)
    {
        var valid = paymentDateType switch
        {
            DistributionPaymentDateType.CycleReceiptDate => !paymentDayOfMonth.HasValue,
            DistributionPaymentDateType.FixedDayOfMonth => paymentDayOfMonth is >= 1 and <= 31,
            _ => false
        };
        if (!valid)
            throw new ArgumentException("Informe uma data de pagamento compatível com a regra.");
    }

    private static void ValidateParameters(IReadOnlyDictionary<string, decimal> parameters)
    {
        if (parameters.Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Key.Length > 100))
            throw new ArgumentException("Os nomes dos parâmetros devem ter entre 1 e 100 caracteres.");
        if (parameters.Keys.Any(StandardBaseNames.Contains))
            throw new ArgumentException("Parâmetros não podem sobrescrever as bases padrão da linha.");
        if (parameters.Keys.Any(x => x.StartsWith("distribution.", StringComparison.Ordinal)))
            throw new ArgumentException("Parâmetros não podem sobrescrever resultados de outras regras.");
    }

    private static void ValidateFormulaForBaseType(
        DistributionBaseType baseType,
        DistributionExpression formula,
        bool onlyWhenGrossIsPositive)
    {
        var arguments = formula.Arguments ?? [];
        var percentageBase = baseType switch
        {
            DistributionBaseType.PercentOfGross or DistributionBaseType.TaxPercentOfGross => "line.gross",
            DistributionBaseType.PercentOfNet => "line.net",
            _ => null
        };

        if (percentageBase is not null &&
            (formula.Operator != DistributionOperator.Percent ||
             arguments.Count != 2 ||
             arguments[0].Operator != DistributionOperator.BaseReference ||
             arguments[0].BaseName != percentageBase))
        {
            throw new ArgumentException($"A base {baseType} precisa calcular um percentual direto de {percentageBase}.");
        }

        if (baseType == DistributionBaseType.TaxPercentOfGross && !onlyWhenGrossIsPositive)
            throw new ArgumentException("O imposto deve ser condicionado à existência de receita.");
        if (baseType == DistributionBaseType.FixedAmount && !onlyWhenGrossIsPositive)
            throw new ArgumentException("Valores fixos devem ser condicionados à existência de receita.");
    }

    private static void ValidateCalculationOrder(
        DistributionBaseType newBaseType,
        int newOrder,
        IReadOnlyList<DistributionRule> overlappingRules)
    {
        if (overlappingRules.Any(x => x.CalculationOrder == newOrder))
            throw new ArgumentException("A ordem de cálculo já está ocupada durante essa vigência.");

        var newRuleIsTax = newBaseType == DistributionBaseType.TaxPercentOfGross;
        var newRuleIsRemainder = newBaseType == DistributionBaseType.Remainder;
        var existingRemainder = overlappingRules.FirstOrDefault(x =>
            x.BaseType == DistributionBaseType.Remainder);
        if ((newRuleIsRemainder && (existingRemainder is not null ||
                                    overlappingRules.Any(x => x.CalculationOrder > newOrder))) ||
            (!newRuleIsRemainder && existingRemainder is not null &&
             newOrder > existingRemainder.CalculationOrder))
        {
            throw new ArgumentException("A sobra deve ser única e calculada por último.");
        }

        foreach (var existingRule in overlappingRules)
        {
            var existingRuleIsTax = existingRule.BaseType == DistributionBaseType.TaxPercentOfGross;
            if (newRuleIsTax && !existingRuleIsTax && existingRule.CalculationOrder < newOrder)
                throw new ArgumentException("Regras de imposto devem anteceder as demais distribuições.");
            if (!newRuleIsTax && existingRuleIsTax && existingRule.CalculationOrder > newOrder)
                throw new ArgumentException("Regras de imposto devem anteceder as demais distribuições.");
        }
    }

    private static DistributionExpression ConvertExpression(DistributionExpressionRequest request)
    {
        var operation = ParseEnum<DistributionOperator>(request.Operator, nameof(request.Operator));
        var arguments = request.Arguments?.Select(argument =>
        {
            if (argument is null)
                throw new ArgumentException("Uma fórmula não pode conter operandos nulos.");
            return ConvertExpression(argument);
        }).ToArray();

        return new DistributionExpression(operation, request.Value, request.BaseName, arguments);
    }

    private static BeneficiaryResponse Map(Beneficiary beneficiary) =>
        new(
            beneficiary.Id,
            beneficiary.Name,
            beneficiary.Type.ToString(),
            beneficiary.ProfessionalId,
            beneficiary.SupplierId,
            beneficiary.Active);

    private static DistributionRuleResponse Map(DistributionRule rule)
    {
        var formula = rule.FormulaJson is null
            ? null
            : ToResponseExpression(JsonSerializer.Deserialize<DistributionExpression>(
                    rule.FormulaJson,
                    FormulaJsonOptions) ?? throw new JsonException("A fórmula salva está vazia."));
        var parameters = JsonSerializer.Deserialize<Dictionary<string, decimal>>(rule.ParametersJson)
            ?? throw new JsonException("Os parâmetros salvos estão vazios.");

        return new DistributionRuleResponse(
            rule.Id,
            rule.ContractLineId,
            rule.BeneficiaryId,
            rule.PayingContractId,
            rule.Name,
            rule.BaseType.ToString(),
            rule.ConfigurationStatus.ToString(),
            formula,
            parameters,
            rule.OnlyWhenGrossIsPositive,
            rule.CalculationOrder,
            ResultBaseName(rule.Id),
            rule.PaymentDateType.ToString(),
            rule.PaymentDayOfMonth,
            rule.EffectiveFrom,
            rule.EffectiveTo);
    }

    private static DistributionExpressionRequest ToResponseExpression(DistributionExpression expression) =>
        new()
        {
            Operator = expression.Operator.ToString(),
            Value = expression.Value,
            BaseName = expression.BaseName,
            Arguments = expression.Arguments?.Select(ToResponseExpression).ToArray()
        };

    private static string ResultBaseName(Guid id) => $"distribution.{id:N}";

    private static TEnum ParseEnum<TEnum>(string value, string fieldName)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse<TEnum>(value, ignoreCase: false, out var result) ||
            !Enum.IsDefined(result))
        {
            throw new ArgumentException($"Valor inválido para {fieldName}.");
        }

        return result;
    }
}
