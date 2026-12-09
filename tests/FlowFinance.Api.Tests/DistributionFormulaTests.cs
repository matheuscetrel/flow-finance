using FlowFinance.Api.Data;
using FlowFinance.Api.Domain.Calculations;

namespace FlowFinance.Api.Tests;

public sealed class DistributionFormulaTests
{
    [Fact]
    public void SeptemberCetrelAmountsMatchSpreadsheet()
    {
        var matheus = CalculateLine(201m, 65m, 6m);
        matheus["miguel.fixedAmount"] = 1000m;
        var matheusRules = DistributionFormulaEngine.Calculate(
        [
            FixedRule("miguel", "beneficiary-miguel", "miguel.fixedAmount", 1)
        ], matheus);

        Assert.Equal(13065m, matheus["line.gross"]);
        Assert.Equal(783.90m, Percent(matheus["line.gross"], matheus["line.taxRate"]));
        Assert.Equal(1000m, matheusRules.Single().Amount);

        var rodrigo = CalculateLine(178m, 55m, 6m);
        rodrigo["joao.repassedHourlyRate"] = 40m;
        rodrigo["joao.deductionRate"] = 30m;
        rodrigo["joao.shareRate"] = 50m;
        rodrigo["miguel.fixedAmount"] = 1500m;
        rodrigo["rodrigo.fixedAmount"] = 1500m;
        rodrigo["joao.fixedDeductionShareRate"] = 50m;
        var rodrigoRules = DistributionFormulaEngine.Calculate(
        [
            FixedRule("rodrigo", "beneficiary-rodrigo", "rodrigo.fixedAmount", 1),
            FixedRule("miguel", "beneficiary-miguel", "miguel.fixedAmount", 2),
            new DistributionRuleCalculation(
                "joao",
                3,
                "beneficiary-joao",
                "joao.amount",
                RodrigoJoaoFormula())
        ], rodrigo);

        Assert.Equal(9790m, rodrigo["line.gross"]);
        Assert.Equal(587.40m, Percent(rodrigo["line.gross"], rodrigo["line.taxRate"]));
        Assert.Equal(1500m, Result(rodrigoRules, "rodrigo").Amount);
        Assert.Equal(1500m, Result(rodrigoRules, "miguel").Amount);
        Assert.Equal(1592.48m, Result(rodrigoRules, "joao").Amount);

        var everton = CalculateLine(168m, 55m, 6m);
        var evertonRules = DistributionFormulaEngine.Calculate(
        [
            new DistributionRuleCalculation(
                "everton",
                1,
                "beneficiary-everton",
                "everton.amount",
                Percent(Reference("line.net"), Reference("everton.netShareRate"))),
            new DistributionRuleCalculation(
                "joao",
                2,
                "beneficiary-joao",
                "joao.amount",
                Percent(Reference("line.net"), Reference("joao.netShareRate")))
        ],
        With(everton, ("everton.netShareRate", 30m), ("joao.netShareRate", 35m)));

        Assert.Equal(9240m, everton["line.gross"]);
        Assert.Equal(554.40m, Percent(everton["line.gross"], everton["line.taxRate"]));
        Assert.Equal(2605.68m, Result(evertonRules, "everton").Amount);
        Assert.Equal(3039.96m, Result(evertonRules, "joao").Amount);
    }

    [Fact]
    public void OctoberCetrelAmountsMatchSpreadsheet()
    {
        var matheus = CalculateLine(210m, 65m, 6m);
        Assert.Equal(13650m, matheus["line.gross"]);
        Assert.Equal(819m, Percent(matheus["line.gross"], matheus["line.taxRate"]));
        matheus["miguel.fixedAmount"] = 1000m;
        var matheusRules = DistributionFormulaEngine.Calculate(
        [
            FixedRule("miguel", "beneficiary-miguel", "miguel.fixedAmount", 1)
        ], matheus);
        Assert.Equal(1000m, Result(matheusRules, "miguel").Amount);

        var rodrigo = CalculateLine(190m, 55m, 6m);
        rodrigo["joao.repassedHourlyRate"] = 40m;
        rodrigo["joao.deductionRate"] = 30m;
        rodrigo["joao.shareRate"] = 50m;
        rodrigo["miguel.fixedAmount"] = 1500m;
        rodrigo["rodrigo.fixedAmount"] = 1500m;
        rodrigo["joao.fixedDeductionShareRate"] = 50m;
        var rodrigoRules = DistributionFormulaEngine.Calculate(
        [
            FixedRule("rodrigo", "beneficiary-rodrigo", "rodrigo.fixedAmount", 1),
            FixedRule("miguel", "beneficiary-miguel", "miguel.fixedAmount", 2),
            new DistributionRuleCalculation(
                "joao",
                3,
                "beneficiary-joao",
                "joao.amount",
                RodrigoJoaoFormula())
        ], rodrigo);

        Assert.Equal(10450m, rodrigo["line.gross"]);
        Assert.Equal(627m, Percent(rodrigo["line.gross"], rodrigo["line.taxRate"]));
        Assert.Equal(1500m, Result(rodrigoRules, "rodrigo").Amount);
        Assert.Equal(1500m, Result(rodrigoRules, "miguel").Amount);
        Assert.Equal(1750.40m, Result(rodrigoRules, "joao").Amount);

        var everton = CalculateLine(176m, 55m, 6m);
        var evertonRules = DistributionFormulaEngine.Calculate(
        [
            new DistributionRuleCalculation(
                "everton",
                1,
                "beneficiary-everton",
                "everton.amount",
                Percent(Reference("line.net"), Reference("everton.netShareRate"))),
            new DistributionRuleCalculation(
                "joao",
                2,
                "beneficiary-joao",
                "joao.amount",
                Percent(Reference("line.net"), Reference("joao.netShareRate")))
        ],
        With(everton, ("everton.netShareRate", 30m), ("joao.netShareRate", 35m)));

        Assert.Equal(9680m, everton["line.gross"]);
        Assert.Equal(580.80m, Percent(everton["line.gross"], everton["line.taxRate"]));
        Assert.Equal(2729.76m, Result(evertonRules, "everton").Amount);
        Assert.Equal(3184.72m, Result(evertonRules, "joao").Amount);
    }

    [Fact]
    public void PerformaitAndOpiliumAmountsMatchSeptemberSpreadsheet()
    {
        var performait = CalculateLine(1m, 7800m, 6m, hourly: false);
        performait["junior.fixedAmount"] = 900m;
        performait["joao.fixedAmount"] = 3700m;
        var performaitRules = DistributionFormulaEngine.Calculate(
        [
            new DistributionRuleCalculation(
                "tax",
                1,
                "beneficiary-tax",
                "distribution.tax",
                Percent(Reference("line.gross"), Reference("line.taxRate")),
                OnlyWhenGrossIsPositive: true,
                IsTax: true),
            FixedRule("junior", "beneficiary-junior", "junior.fixedAmount", 2),
            FixedRule("joao", "beneficiary-joao", "joao.fixedAmount", 3),
            new DistributionRuleCalculation(
                "owner",
                4,
                "beneficiary-owner",
                "owner.remainder",
                Reference("line.remaining"))
        ], performait);

        Assert.Equal(468m, Result(performaitRules, "tax").Amount);
        Assert.Equal(900m, Result(performaitRules, "junior").Amount);
        Assert.Equal(3700m, Result(performaitRules, "joao").Amount);
        Assert.Equal(2732m, Result(performaitRules, "owner").Amount);

        var opilium = CalculateLine(1m, 14000m, 6m, hourly: false);
        opilium["joao.fixedAmount"] = 5390m;
        var opiliumRules = DistributionFormulaEngine.Calculate(
        [
            new DistributionRuleCalculation(
                "tax",
                1,
                "beneficiary-tax",
                "distribution.tax",
                Percent(Reference("line.gross"), Reference("line.taxRate")),
                OnlyWhenGrossIsPositive: true,
                IsTax: true),
            FixedRule("joao", "beneficiary-joao", "joao.fixedAmount", 2),
            new DistributionRuleCalculation(
                "owner",
                3,
                "beneficiary-owner",
                "owner.remainder",
                Reference("line.remaining"))
        ], opilium);

        Assert.Equal(840m, Result(opiliumRules, "tax").Amount);
        Assert.Equal(5390m, Result(opiliumRules, "joao").Amount);
        Assert.Equal(7770m, Result(opiliumRules, "owner").Amount);
    }

    [Fact]
    public void FixedDistributionIsZeroWhenLineHasNoRevenue()
    {
        var rules = DistributionFormulaEngine.Calculate(
        [
            FixedRule("fixed", "beneficiary-fixed", "fixed.configuredAmount", 1)
        ],
        new Dictionary<string, decimal>
        {
            ["line.gross"] = 0m,
            ["fixed.configuredAmount"] = 900m
        });

        Assert.Equal(0m, rules.Single().Amount);
    }

    [Fact]
    public void TaxRuleUpdatesNetAndRemainingBasesForLaterRules()
    {
        var rules = DistributionFormulaEngine.Calculate(
        [
            new DistributionRuleCalculation(
                "tax",
                1,
                "beneficiary-tax",
                "distribution.tax",
                Percent(Reference("line.gross"), Reference("line.taxRate")),
                OnlyWhenGrossIsPositive: true,
                IsTax: true),
            new DistributionRuleCalculation(
                "professional",
                2,
                "beneficiary-professional",
                "distribution.professional",
                Percent(Reference("line.net"), Reference("professional.shareRate"))),
            new DistributionRuleCalculation(
                "owner",
                3,
                "beneficiary-owner",
                "distribution.owner",
                Reference("line.remaining"))
        ],
        new Dictionary<string, decimal>
        {
            ["line.gross"] = 14000m,
            ["line.taxRate"] = 6m,
            ["professional.shareRate"] = 30m
        });

        Assert.Equal(840m, Result(rules, "tax").Amount);
        Assert.Equal(3948m, Result(rules, "professional").Amount);
        Assert.Equal(9212m, Result(rules, "owner").Amount);
        Assert.Equal(13160m, Result(rules, "professional").BaseValues["line.net"]);
    }

    [Fact]
    public void RuleParametersAreAvailableOnlyToTheirOwnFormula()
    {
        var rules = DistributionFormulaEngine.Calculate(
        [
            new DistributionRuleCalculation(
                "tax",
                1,
                "beneficiary-tax",
                "distribution.tax",
                Percent(Reference("line.gross"), Reference("rate")),
                OnlyWhenGrossIsPositive: true,
                IsTax: true,
                Parameters: new Dictionary<string, decimal> { ["rate"] = 6m }),
            new DistributionRuleCalculation(
                "professional",
                2,
                "beneficiary-professional",
                "distribution.professional",
                Percent(Reference("line.net"), Reference("rate")),
                Parameters: new Dictionary<string, decimal> { ["rate"] = 50m })
        ],
        new Dictionary<string, decimal> { ["line.gross"] = 1000m });

        Assert.Equal(60m, Result(rules, "tax").Amount);
        Assert.Equal(470m, Result(rules, "professional").Amount);
        Assert.Equal(6m, rules[0].BaseValues["rate"]);
        Assert.Equal(50m, rules[1].BaseValues["rate"]);
    }

    [Fact]
    public void EvaluatesEverySupportedOperationAndRoundsMoneyToCents()
    {
        var values = new Dictionary<string, decimal>
        {
            ["first"] = 10m,
            ["second"] = 3m,
            ["rate"] = 50m
        };

        Assert.Equal(13m, DistributionFormulaEngine.Evaluate(
            Operation(DistributionOperator.Add, Reference("first"), Reference("second")), values));
        Assert.Equal(7m, DistributionFormulaEngine.Evaluate(
            Subtract(Reference("first"), Reference("second")), values));
        Assert.Equal(30m, DistributionFormulaEngine.Evaluate(
            Multiply(Reference("first"), Reference("second")), values));
        Assert.Equal(5m, DistributionFormulaEngine.Evaluate(
            Percent(Reference("first"), Reference("rate")), values));
        Assert.Equal(3m, DistributionFormulaEngine.Evaluate(
            Operation(DistributionOperator.Minimum, Reference("first"), Reference("second")), values));
        Assert.Equal(10m, DistributionFormulaEngine.Evaluate(
            Operation(DistributionOperator.Maximum, Reference("first"), Reference("second")), values));
        Assert.Equal(4m, DistributionFormulaEngine.Evaluate(
            new DistributionExpression(DistributionOperator.Constant, Value: 4m), values));
        Assert.Equal(1.01m, DistributionFormulaEngine.EvaluateMoney(
            new DistributionExpression(DistributionOperator.Constant, Value: 1.005m), values));
    }

    [Theory]
    [InlineData(9, 8, 5)]
    [InlineData(10, 7, 5)]
    [InlineData(11, 9, 5)]
    [InlineData(12, 7, 5)]
    [InlineData(9, 3, 3)]
    public void BusinessDayMatchesExpectedDate(int month, int day, int businessDayNumber = 5)
    {
        Assert.Equal(
            new DateOnly(2026, month, day),
            BrazilianBusinessCalendar.NthBusinessDay(2026, month, businessDayNumber));
    }

    [Fact]
    public void FormulaRejectsUnknownOperationsAndUnconfiguredBases()
    {
        var unknownOperation = new DistributionExpression((DistributionOperator)999);
        Assert.Throws<DistributionFormulaValidationException>(
            () => DistributionFormulaEngine.Validate(unknownOperation, []));

        var unconfiguredBase = Reference("unconfigured.value");
        Assert.Throws<DistributionFormulaValidationException>(
            () => DistributionFormulaEngine.Validate(unconfiguredBase, ["line.gross"]));
    }

    private static DistributionRuleCalculation FixedRule(
        string ruleId,
        string beneficiaryId,
        string parameterBase,
        int order,
        bool onlyWhenGrossIsPositive = true) =>
        new(
            ruleId,
            order,
            beneficiaryId,
            $"{ruleId}.amount",
            Reference(parameterBase),
            onlyWhenGrossIsPositive);

    private static DistributionExpression RodrigoJoaoFormula()
    {
        var repassedGross = Multiply(
            Reference("line.hours"),
            Reference("joao.repassedHourlyRate"));
        var repassedAfterTax = Subtract(
            repassedGross,
            Percent(repassedGross, Reference("line.taxRate")));
        var afterDeduction = Subtract(
            repassedAfterTax,
            Percent(repassedAfterTax, Reference("joao.deductionRate")));

        return Subtract(
            Percent(afterDeduction, Reference("joao.shareRate")),
            Percent(Reference("miguel.fixedAmount"), Reference("joao.fixedDeductionShareRate")));
    }

    private static Dictionary<string, decimal> CalculateLine(
        decimal hours,
        decimal rate,
        decimal taxRate,
        bool hourly = true)
    {
        var values = new Dictionary<string, decimal>
        {
            ["line.hours"] = hours,
            ["line.billingHourlyRate"] = rate,
            ["line.taxRate"] = taxRate
        };
        var gross = hourly
            ? DistributionFormulaEngine.EvaluateMoney(
                Multiply(Reference("line.hours"), Reference("line.billingHourlyRate")), values)
            : rate;
        var tax = Percent(gross, taxRate);
        values["line.gross"] = gross;
        values["line.tax"] = tax;
        values["line.net"] = gross - tax;
        return values;
    }

    private static decimal Percent(decimal amount, decimal rate) =>
        DistributionFormulaEngine.EvaluateMoney(
            Percent(Reference("amount"), Reference("rate")),
            new Dictionary<string, decimal> { ["amount"] = amount, ["rate"] = rate });

    private static DistributionCalculationResult Result(
        IReadOnlyList<DistributionCalculationResult> results,
        string ruleId) =>
        Assert.Single(results, result => result.RuleId == ruleId);

    private static Dictionary<string, decimal> With(
        Dictionary<string, decimal> values,
        params (string Name, decimal Value)[] parameters)
    {
        foreach (var parameter in parameters)
            values[parameter.Name] = parameter.Value;
        return values;
    }

    private static DistributionExpression Reference(string name) =>
        new(DistributionOperator.BaseReference, BaseName: name);

    private static DistributionExpression Subtract(DistributionExpression left, DistributionExpression right) =>
        Operation(DistributionOperator.Subtract, left, right);

    private static DistributionExpression Multiply(DistributionExpression left, DistributionExpression right) =>
        Operation(DistributionOperator.Multiply, left, right);

    private static DistributionExpression Percent(DistributionExpression value, DistributionExpression percentage) =>
        Operation(DistributionOperator.Percent, value, percentage);

    private static DistributionExpression Operation(
        DistributionOperator operation,
        params DistributionExpression[] arguments) =>
        new(operation, Arguments: arguments);
}
