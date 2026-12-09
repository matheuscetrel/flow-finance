using System.Text.Json;
using System.Text.Json.Serialization;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Domain.Calculations;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Data;

public static class DevelopmentFinancialSeed
{
    private static readonly JsonSerializerOptions FormulaOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task SeedAsync(
        FlowFinanceDbContext db,
        DateOnly performaitTransition,
        CancellationToken cancellationToken)
    {
        if (performaitTransition.Day != 1)
            throw new InvalidOperationException("A competência de transição da Performait deve iniciar no primeiro dia do mês.");

        var company = await db.Companies.FirstOrDefaultAsync(
            x => x.Name == "MB FLOW DIGITAL",
            cancellationToken) ?? throw new InvalidOperationException(
            "A empresa MB FLOW DIGITAL deve existir antes de inserir a configuração financeira de desenvolvimento.");

        var clients = new Dictionary<string, Client>();
        foreach (var name in new[] { "Performait", "Cetrel", "Opilium" })
        {
            var client = await db.Clients.FirstOrDefaultAsync(x => x.Name == name, cancellationToken);
            if (client is null)
            {
                client = new Client { Name = name, Active = true };
                db.Clients.Add(client);
            }
            clients.Add(name, client);
        }

        var beneficiaryNames = new[]
        {
            ("Matheus", BeneficiaryType.Owner),
            ("Impostos", BeneficiaryType.Tax),
            ("Junior", BeneficiaryType.Professional),
            ("João", BeneficiaryType.Professional),
            ("Layon", BeneficiaryType.Professional),
            ("Everton", BeneficiaryType.Professional),
            ("Miguel", BeneficiaryType.Professional),
            ("Rodrigo", BeneficiaryType.Professional),
            ("Wendell Barros", BeneficiaryType.Professional)
        };
        var beneficiaries = new Dictionary<string, Beneficiary>();
        foreach (var (name, type) in beneficiaryNames)
        {
            var beneficiary = await db.Beneficiaries.FirstOrDefaultAsync(x => x.Name == name, cancellationToken);
            if (beneficiary is null)
            {
                beneficiary = new Beneficiary { Name = name, Type = type, Active = true };
                db.Beneficiaries.Add(beneficiary);
            }
            beneficiaries.Add(name, beneficiary);
        }

        var performait = await GetContractAsync(
            db,
            company,
            clients["Performait"],
            "Serviços Performait",
            ContractReceiptRuleType.NthBusinessDay,
            5,
            cancellationToken);
        var cetrel = await GetContractAsync(
            db,
            company,
            clients["Cetrel"],
            "Serviços Cetrel",
            ContractReceiptRuleType.FixedDayOfMonth,
            15,
            cancellationToken);
        var opilium = await GetContractAsync(
            db,
            company,
            clients["Opilium"],
            "Serviços Opilium",
            ContractReceiptRuleType.LastDayOfMonth,
            null,
            cancellationToken);

        var performaitLine = await GetLineAsync(
            db, performait, "Receita variável", ContractLineAmountType.Variable, null, null, cancellationToken);
        var matheusLine = await GetLineAsync(
            db, cetrel, "Linha Matheus", ContractLineAmountType.Hours, null, 65m, cancellationToken);
        var rodrigoLine = await GetLineAsync(
            db, cetrel, "Linha Rodrigo", ContractLineAmountType.Hours, null, 55m, cancellationToken);
        var evertonLine = await GetLineAsync(
            db, cetrel, "Linha Everton", ContractLineAmountType.Hours, null, 55m, cancellationToken);
        var opiliumLine = await GetLineAsync(
            db, opilium, "Receita fixa", ContractLineAmountType.Fixed, 14000m, null, cancellationToken);

        await AddRuleIfMissingAsync(db, TaxRule(performaitLine, beneficiaries["Impostos"], 1), cancellationToken);
        await AddRuleIfMissingAsync(db, RemainderRule(performaitLine, beneficiaries["Matheus"], 4), cancellationToken);
        var oldEnd = performaitTransition.AddDays(-1);
        if (oldEnd >= new DateOnly(2026, 1, 1))
        {
            await AddRuleIfMissingAsync(db, FixedRule(
                performaitLine, beneficiaries["Junior"], "Junior - valor fixo",
                "amount", 900m, 2, new DateOnly(2026, 1, 1), oldEnd), cancellationToken);
            await AddRuleIfMissingAsync(db, FixedRule(
                performaitLine, beneficiaries["João"], "João - valor fixo",
                "amount", 3700m, 3, new DateOnly(2026, 1, 1), oldEnd), cancellationToken);
        }
        await AddRuleIfMissingAsync(db, FixedRule(
            performaitLine, beneficiaries["Layon"], "Layon - valor fixo",
            "amount", 900m, 2, performaitTransition, null), cancellationToken);
        await AddRuleIfMissingAsync(db, FixedRule(
            performaitLine, beneficiaries["Everton"], "Everton - valor fixo",
            "amount", 2000m, 3, performaitTransition, null), cancellationToken);

        await AddRuleIfMissingAsync(db, TaxRule(matheusLine, beneficiaries["Impostos"], 1), cancellationToken);
        await AddRuleIfMissingAsync(db, FixedRule(
            matheusLine, beneficiaries["Miguel"], "Miguel - valor fixo",
            "amount", 1000m, 2, new DateOnly(2026, 1, 1), null), cancellationToken);
        await AddRuleIfMissingAsync(db, RemainderRule(matheusLine, beneficiaries["Matheus"], 3), cancellationToken);

        await AddRuleIfMissingAsync(db, TaxRule(rodrigoLine, beneficiaries["Impostos"], 1), cancellationToken);
        await AddRuleIfMissingAsync(db, FixedRule(
            rodrigoLine, beneficiaries["Rodrigo"], "Rodrigo - valor fixo",
            "amount", 1500m, 2, new DateOnly(2026, 1, 1), null), cancellationToken);
        await AddRuleIfMissingAsync(db, FixedRule(
            rodrigoLine, beneficiaries["Miguel"], "Miguel - valor fixo",
            "amount", 1500m, 3, new DateOnly(2026, 1, 1), null), cancellationToken);
        await AddRuleIfMissingAsync(db, RodrigoJoaoRule(rodrigoLine, beneficiaries["João"]), cancellationToken);
        await AddRuleIfMissingAsync(db, RemainderRule(rodrigoLine, beneficiaries["Matheus"], 5), cancellationToken);

        await AddRuleIfMissingAsync(db, TaxRule(evertonLine, beneficiaries["Impostos"], 1), cancellationToken);
        await AddRuleIfMissingAsync(db, PercentRule(
            evertonLine, beneficiaries["Everton"], "Everton - 30% do líquido", "percent", 30m, 2), cancellationToken);
        await AddRuleIfMissingAsync(db, PercentRule(
            evertonLine, beneficiaries["João"], "João - 35% do líquido", "percent", 35m, 3), cancellationToken);
        await AddRuleIfMissingAsync(db, RemainderRule(evertonLine, beneficiaries["Matheus"], 4), cancellationToken);

        await AddRuleIfMissingAsync(db, TaxRule(opiliumLine, beneficiaries["Impostos"], 1), cancellationToken);
        await AddRuleIfMissingAsync(db, FixedRule(
            opiliumLine, beneficiaries["João"], "João - valor fixo",
            "amount", 5390m, 2, new DateOnly(2026, 1, 1), null), cancellationToken);
        await AddRuleIfMissingAsync(db, RemainderRule(opiliumLine, beneficiaries["Matheus"], 3), cancellationToken);

        if (!await db.CompanyCashPolicies.AnyAsync(x => x.CompanyId == company.Id, cancellationToken))
        {
            db.CompanyCashPolicies.Add(new CompanyCashPolicy
            {
                CompanyId = company.Id,
                CarryForwardBalance = false,
                CycleGenerationStartCompetence = performaitTransition
            });
        }

        await AddExpenseIfMissingAsync(
            db,
            company.Id,
            $"Contador - competência {performaitTransition:yyyy-MM}",
            "Contabilidade",
            400m,
            performaitTransition,
            new DateOnly(performaitTransition.Year, performaitTransition.Month, 15),
            "Dados de desenvolvimento a conferir; despesa vinculada ao ciclo Cetrel.",
            cancellationToken);
        await AddExpenseIfMissingAsync(
            db,
            company.Id,
            $"Wendell Barros - competência {performaitTransition:yyyy-MM}",
            "Prestadores",
            900m,
            performaitTransition,
            new DateOnly(performaitTransition.Year, performaitTransition.Month, 15),
            "Seed a conferir: R$ 800 mensal + R$ 100 de auxílio, 80 horas; pagamento pelo ciclo Cetrel.",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task AddExpenseIfMissingAsync(
        FlowFinanceDbContext db,
        Guid companyId,
        string description,
        string category,
        decimal amount,
        DateOnly competence,
        DateOnly dueDate,
        string notes,
        CancellationToken cancellationToken)
    {
        if (await db.Expenses.AnyAsync(
            x => x.CompanyId == companyId && x.Description == description && x.Competence == competence,
            cancellationToken))
        {
            return;
        }

        db.Expenses.Add(new Expense
        {
            CompanyId = companyId,
            Description = description,
            Category = category,
            Competence = competence,
            DueDate = dueDate,
            Amount = amount,
            Notes = notes
        });
    }

    private static async Task<ClientContract> GetContractAsync(
        FlowFinanceDbContext db,
        Company company,
        Client client,
        string name,
        ContractReceiptRuleType receiptRuleType,
        int? receiptDay,
        CancellationToken cancellationToken)
    {
        var existing = await db.ClientContracts.FirstOrDefaultAsync(
            x => x.ClientId == client.Id && x.Name == name,
            cancellationToken);
        if (existing is not null)
            return existing;

        var contract = new ClientContract
        {
            CompanyId = company.Id,
            ClientId = client.Id,
            Name = name,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            Status = ContractStatus.Active,
            ReceiptRuleType = receiptRuleType,
            ReceiptBusinessDayNumber = receiptRuleType == ContractReceiptRuleType.NthBusinessDay ? receiptDay : null,
            ReceiptDayOfMonth = receiptRuleType == ContractReceiptRuleType.FixedDayOfMonth ? receiptDay : null
        };
        db.ClientContracts.Add(contract);
        return contract;
    }

    private static async Task<ContractLine> GetLineAsync(
        FlowFinanceDbContext db,
        ClientContract contract,
        string name,
        ContractLineAmountType type,
        decimal? fixedAmount,
        decimal? hourlyRate,
        CancellationToken cancellationToken)
    {
        var existing = await db.ContractLines.FirstOrDefaultAsync(
            x => x.ContractId == contract.Id && x.Name == name,
            cancellationToken);
        if (existing is not null)
            return existing;

        var line = new ContractLine
        {
            ContractId = contract.Id,
            Name = name,
            AmountType = type,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            FixedAmount = fixedAmount,
            HourlyRate = hourlyRate
        };
        db.ContractLines.Add(line);
        return line;
    }

    private static async Task AddRuleIfMissingAsync(
        FlowFinanceDbContext db,
        DistributionRule rule,
        CancellationToken cancellationToken)
    {
        if (!await db.DistributionRules.AnyAsync(
            x => x.ContractLineId == rule.ContractLineId &&
                 x.Name == rule.Name &&
                 x.EffectiveFrom == rule.EffectiveFrom,
            cancellationToken))
        {
            db.DistributionRules.Add(rule);
        }
    }

    private static DistributionRule TaxRule(ContractLine line, Beneficiary beneficiary, int order) =>
        Rule(line, beneficiary, "Imposto - 6% do bruto", DistributionBaseType.TaxPercentOfGross,
            Percent(Reference("line.gross"), Reference("rate")), new Dictionary<string, decimal> { ["rate"] = 6m },
            order, onlyWhenGrossIsPositive: true);

    private static DistributionRule FixedRule(
        ContractLine line,
        Beneficiary beneficiary,
        string name,
        string parameterName,
        decimal amount,
        int order,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo) =>
        Rule(line, beneficiary, name, DistributionBaseType.FixedAmount, Reference(parameterName),
            new Dictionary<string, decimal> { [parameterName] = amount }, order,
            onlyWhenGrossIsPositive: true, effectiveFrom, effectiveTo);

    private static DistributionRule PercentRule(
        ContractLine line,
        Beneficiary beneficiary,
        string name,
        string parameterName,
        decimal percentage,
        int order) =>
        Rule(line, beneficiary, name, DistributionBaseType.PercentOfNet,
            Percent(Reference("line.net"), Reference(parameterName)),
            new Dictionary<string, decimal> { [parameterName] = percentage }, order,
            onlyWhenGrossIsPositive: true);

    private static DistributionRule RodrigoJoaoRule(ContractLine line, Beneficiary beneficiary)
    {
        var grossTransferred = Multiply(Reference("line.hours"), Reference("hourlyRate"));
        var netTransferred = Multiply(grossTransferred, Reference("netFactor"));
        var afterDeduction = Subtract(
            netTransferred,
            Multiply(netTransferred, Reference("deductionRate")));
        var shareAfterDeduction = Multiply(afterDeduction, Reference("shareRate"));
        var fixedDeduction = Multiply(Reference("fixedAmount"), Reference("fixedDeductionShare"));
        return Rule(
            line,
            beneficiary,
            "João - repasse por horas e deduções",
            DistributionBaseType.Formula,
            Subtract(shareAfterDeduction, fixedDeduction),
            new Dictionary<string, decimal>
            {
                ["hourlyRate"] = 40m,
                ["netFactor"] = 0.94m,
                ["deductionRate"] = 0.30m,
                ["shareRate"] = 0.50m,
                ["fixedAmount"] = 1500m,
                ["fixedDeductionShare"] = 0.50m
            },
            4,
            onlyWhenGrossIsPositive: true);
    }

    private static DistributionRule RemainderRule(ContractLine line, Beneficiary owner, int order) =>
        Rule(line, owner, "Sobra do dono", DistributionBaseType.Remainder,
            Reference("line.remaining"), new Dictionary<string, decimal>(), order);

    private static DistributionRule Rule(
        ContractLine line,
        Beneficiary beneficiary,
        string name,
        DistributionBaseType baseType,
        DistributionExpression formula,
        IReadOnlyDictionary<string, decimal> parameters,
        int order,
        bool onlyWhenGrossIsPositive = false,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null) =>
        new()
        {
            ContractLineId = line.Id,
            BeneficiaryId = beneficiary.Id,
            Name = name,
            BaseType = baseType,
            ConfigurationStatus = RuleConfigurationStatus.Configured,
            FormulaJson = JsonSerializer.Serialize(formula, FormulaOptions),
            ParametersJson = JsonSerializer.Serialize(parameters),
            OnlyWhenGrossIsPositive = onlyWhenGrossIsPositive,
            CalculationOrder = order,
            EffectiveFrom = effectiveFrom ?? new DateOnly(2026, 1, 1),
            EffectiveTo = effectiveTo
        };

    private static DistributionExpression Reference(string name) =>
        new(DistributionOperator.BaseReference, BaseName: name);

    private static DistributionExpression Percent(DistributionExpression amount, DistributionExpression rate) =>
        new(DistributionOperator.Percent, Arguments: [amount, rate]);

    private static DistributionExpression Multiply(DistributionExpression left, DistributionExpression right) =>
        new(DistributionOperator.Multiply, Arguments: [left, right]);

    private static DistributionExpression Subtract(DistributionExpression left, DistributionExpression right) =>
        new(DistributionOperator.Subtract, Arguments: [left, right]);
}
