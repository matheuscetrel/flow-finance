namespace FlowFinance.Api.Domain.Calculations;

public enum DistributionOperator
{
    Constant,
    BaseReference,
    Add,
    Subtract,
    Multiply,
    Percent,
    Minimum,
    Maximum
}

public sealed record DistributionExpression(
    DistributionOperator Operator,
    decimal? Value = null,
    string? BaseName = null,
    IReadOnlyList<DistributionExpression>? Arguments = null);

public sealed record DistributionRuleCalculation(
    string RuleId,
    int Order,
    string BeneficiaryId,
    string ResultBaseName,
    DistributionExpression Amount,
    bool OnlyWhenGrossIsPositive = false,
    bool IsTax = false,
    IReadOnlyDictionary<string, decimal>? Parameters = null);

public sealed record DistributionCalculationResult(
    string RuleId,
    int Order,
    string BeneficiaryId,
    decimal Amount,
    DistributionExpression Formula,
    IReadOnlyDictionary<string, decimal> BaseValues);

public sealed class DistributionFormulaValidationException(string message)
    : ArgumentException(message);

public static class DistributionFormulaEngine
{
    private const int MaximumDepth = 16;
    private const int MaximumNodes = 128;

    public static void Validate(
        DistributionExpression expression,
        IEnumerable<string> allowedBaseNames)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(allowedBaseNames);

        var knownBases = new HashSet<string>(allowedBaseNames, StringComparer.Ordinal);
        var nodeCount = 0;
        ValidateNode(expression, knownBases, depth: 1, ref nodeCount);
    }

    public static decimal Evaluate(
        DistributionExpression expression,
        IReadOnlyDictionary<string, decimal> baseValues)
    {
        ArgumentNullException.ThrowIfNull(baseValues);
        Validate(expression, baseValues.Keys);
        return EvaluateNode(expression, baseValues);
    }

    public static decimal EvaluateMoney(
        DistributionExpression expression,
        IReadOnlyDictionary<string, decimal> baseValues) =>
        decimal.Round(Evaluate(expression, baseValues), 2, MidpointRounding.AwayFromZero);

    public static IReadOnlyList<DistributionCalculationResult> Calculate(
        IEnumerable<DistributionRuleCalculation> rules,
        IReadOnlyDictionary<string, decimal> initialBaseValues)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(initialBaseValues);

        var orderedRules = rules.OrderBy(rule => rule.Order).ThenBy(rule => rule.RuleId).ToArray();
        var resultBaseNames = new HashSet<string>(StringComparer.Ordinal);
        var calculationOrders = new HashSet<int>();

        foreach (var rule in orderedRules)
        {
            if (string.IsNullOrWhiteSpace(rule.RuleId) ||
                string.IsNullOrWhiteSpace(rule.BeneficiaryId) ||
                string.IsNullOrWhiteSpace(rule.ResultBaseName))
            {
                throw new ArgumentException("Regras precisam de identificadores e base de resultado.");
            }

            if (!calculationOrders.Add(rule.Order))
                throw new ArgumentException($"Ordem de cálculo duplicada: {rule.Order}.");

            if (initialBaseValues.ContainsKey(rule.ResultBaseName) ||
                !resultBaseNames.Add(rule.ResultBaseName))
            {
                throw new ArgumentException($"Base de resultado duplicada: {rule.ResultBaseName}.");
            }
        }

        var currentBases = new Dictionary<string, decimal>(initialBaseValues, StringComparer.Ordinal);
        var grossIsAvailable = currentBases.TryGetValue("line.gross", out var lineGross);
        if (grossIsAvailable && !currentBases.ContainsKey("line.remaining"))
            currentBases.Add("line.remaining", lineGross);

        var nonTaxRuleStarted = false;
        foreach (var rule in orderedRules)
        {
            if (rule.IsTax && nonTaxRuleStarted)
                throw new ArgumentException("Regras de imposto devem ser calculadas antes das demais distribuições.");
            if (!rule.IsTax)
                nonTaxRuleStarted = true;
        }

        if (orderedRules.Any(rule => rule.IsTax))
        {
            if (!grossIsAvailable)
                throw new ArgumentException("Regras de imposto exigem a base line.gross.");
            currentBases["line.tax"] = 0m;
            currentBases["line.net"] = lineGross;
        }

        var results = new List<DistributionCalculationResult>(orderedRules.Length);

        foreach (var rule in orderedRules)
        {
            var ruleBases = new Dictionary<string, decimal>(currentBases, StringComparer.Ordinal);
            if (rule.Parameters is not null)
            {
                foreach (var (name, value) in rule.Parameters)
                {
                    if (string.IsNullOrWhiteSpace(name) || !ruleBases.TryAdd(name, value))
                        throw new ArgumentException($"Parâmetro inválido ou duplicado: {name}.");
                }
            }

            decimal amount;

            if (rule.OnlyWhenGrossIsPositive)
            {
                if (!ruleBases.TryGetValue("line.gross", out var gross))
                    throw new ArgumentException("A regra condicionada exige a base line.gross.");

                amount = gross > 0m ? EvaluateMoney(rule.Amount, ruleBases) : 0m;
            }
            else
            {
                amount = EvaluateMoney(rule.Amount, ruleBases);
            }

            currentBases.Add(rule.ResultBaseName, amount);
            if (currentBases.TryGetValue("line.remaining", out var remaining))
                currentBases["line.remaining"] = remaining - amount;
            if (rule.IsTax)
            {
                currentBases["line.tax"] += amount;
                currentBases["line.net"] = lineGross - currentBases["line.tax"];
            }

            results.Add(new DistributionCalculationResult(
                rule.RuleId,
                rule.Order,
                rule.BeneficiaryId,
                amount,
                rule.Amount,
                ruleBases));
        }

        return results;
    }

    private static void ValidateNode(
        DistributionExpression expression,
        HashSet<string> allowedBaseNames,
        int depth,
        ref int nodeCount)
    {
        nodeCount++;
        if (depth > MaximumDepth || nodeCount > MaximumNodes)
            throw new DistributionFormulaValidationException("A fórmula excede os limites permitidos.");

        if (!Enum.IsDefined(typeof(DistributionOperator), expression.Operator))
            throw new DistributionFormulaValidationException("A fórmula contém uma operação não permitida.");

        var arguments = expression.Arguments ?? [];

        switch (expression.Operator)
        {
            case DistributionOperator.Constant:
                if (!expression.Value.HasValue || expression.BaseName is not null || arguments.Count != 0)
                    throw new DistributionFormulaValidationException("Constante inválida.");
                return;

            case DistributionOperator.BaseReference:
                if (expression.Value.HasValue ||
                    string.IsNullOrWhiteSpace(expression.BaseName) ||
                    arguments.Count != 0 ||
                    !allowedBaseNames.Contains(expression.BaseName))
                {
                    throw new DistributionFormulaValidationException("Referência a base inválida ou indisponível.");
                }
                return;

            case DistributionOperator.Add:
            case DistributionOperator.Subtract:
            case DistributionOperator.Multiply:
            case DistributionOperator.Percent:
                ValidateOperationShape(expression, arguments, expectedArgumentCount: 2);
                break;

            case DistributionOperator.Minimum:
            case DistributionOperator.Maximum:
                if (expression.Value.HasValue || expression.BaseName is not null || arguments.Count < 2)
                    throw new DistributionFormulaValidationException("A operação exige ao menos dois operandos.");
                break;

            default:
                throw new DistributionFormulaValidationException("A fórmula contém uma operação não permitida.");
        }

        foreach (var argument in arguments)
        {
            ValidateNode(argument, allowedBaseNames, depth + 1, ref nodeCount);
        }
    }

    private static void ValidateOperationShape(
        DistributionExpression expression,
        IReadOnlyList<DistributionExpression> arguments,
        int expectedArgumentCount)
    {
        if (expression.Value.HasValue ||
            expression.BaseName is not null ||
            arguments.Count != expectedArgumentCount)
        {
            throw new DistributionFormulaValidationException("Quantidade ou formato de operandos inválido.");
        }
    }

    private static decimal EvaluateNode(
        DistributionExpression expression,
        IReadOnlyDictionary<string, decimal> baseValues)
    {
        var arguments = expression.Arguments ?? [];

        return expression.Operator switch
        {
            DistributionOperator.Constant => expression.Value!.Value,
            DistributionOperator.BaseReference => baseValues[expression.BaseName!],
            DistributionOperator.Add => EvaluateNode(arguments[0], baseValues) + EvaluateNode(arguments[1], baseValues),
            DistributionOperator.Subtract => EvaluateNode(arguments[0], baseValues) - EvaluateNode(arguments[1], baseValues),
            DistributionOperator.Multiply => EvaluateNode(arguments[0], baseValues) * EvaluateNode(arguments[1], baseValues),
            DistributionOperator.Percent => EvaluateNode(arguments[0], baseValues) * EvaluateNode(arguments[1], baseValues) / 100m,
            DistributionOperator.Minimum => arguments.Min(argument => EvaluateNode(argument, baseValues)),
            DistributionOperator.Maximum => arguments.Max(argument => EvaluateNode(argument, baseValues)),
            _ => throw new DistributionFormulaValidationException("A fórmula contém uma operação não permitida.")
        };
    }
}
