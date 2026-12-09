using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Services;

public sealed class CashFlowService(FlowFinanceDbContext db) : ICashFlowService
{
    public async Task<CashFlowResponse> GetAsync(
        int year,
        int month,
        Guid? companyId,
        string view,
        CancellationToken cancellationToken)
    {
        var normalizedView = view.Trim().ToLowerInvariant();
        if (normalizedView is not ("realized" or "projected" or "consolidated"))
            throw new ArgumentException("A visão deve ser realized, projected ou consolidated.", nameof(view));

        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var revenues = await db.Revenues.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Client)
            .Include(x => x.Receipts)
            .Where(x => (!companyId.HasValue || x.CompanyId == companyId.Value) &&
                ((x.ExpectedReceiptDate >= start && x.ExpectedReceiptDate <= end) ||
                 x.Receipts.Any(receipt => receipt.ReceivedOn >= start && receipt.ReceivedOn <= end)))
            .ToListAsync(cancellationToken);
        var expenses = await db.Expenses.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Payments)
            .Where(x => (!companyId.HasValue || x.CompanyId == companyId.Value) &&
                ((x.DueDate >= start && x.DueDate <= end) ||
                 x.Payments.Any(payment => payment.PaidOn >= start && payment.PaidOn <= end)))
            .ToListAsync(cancellationToken);
        var distributions = await db.CycleDistributions.AsNoTracking()
            .Include(x => x.PayingCycle).ThenInclude(x => x.Company)
            .Include(x => x.PayingCycle).ThenInclude(x => x.Contract).ThenInclude(x => x.Client)
            .Include(x => x.Beneficiary)
            .Include(x => x.DistributionRule)
            .Include(x => x.Payments)
            .Where(x =>
                (!companyId.HasValue || x.PayingCycle.CompanyId == companyId.Value) &&
                ((x.PaymentDueDate >= start && x.PaymentDueDate <= end) ||
                 x.Payments.Any(payment => payment.PaidOn >= start && payment.PaidOn <= end)))
            .ToListAsync(cancellationToken);
        var legacyPaymentReviews = await db.LegacyPaymentImportReviews.AsNoTracking()
            .Include(x => x.ProfessionalPayment).ThenInclude(x => x.Closing).ThenInclude(x => x.Professional)
            .Include(x => x.Company)
            .Where(x =>
                x.Status == LegacyImportDecisionStatus.Include &&
                x.CompanyId.HasValue &&
                (!companyId.HasValue || x.CompanyId == companyId.Value) &&
                x.ProfessionalPayment.PaidOn >= start &&
                x.ProfessionalPayment.PaidOn <= end)
            .ToListAsync(cancellationToken);
        var deduplicatedExpensePaymentIds = legacyPaymentReviews
            .Where(x => x.MatchedExpensePaymentId.HasValue)
            .Select(x => x.MatchedExpensePaymentId.GetValueOrDefault())
            .ToHashSet();
        var startingBalance = await GetStartingBalanceAsync(start, companyId, cancellationToken);
        var totalsByDate = new Dictionary<DateOnly, FlowAccumulator>();

        FlowAccumulator ForDate(DateOnly date)
        {
            if (!totalsByDate.TryGetValue(date, out var accumulator))
            {
                accumulator = new FlowAccumulator();
                totalsByDate.Add(date, accumulator);
            }

            return accumulator;
        }

        foreach (var revenue in revenues)
        {
            foreach (var receipt in revenue.Receipts.Where(x => x.ReceivedOn >= start && x.ReceivedOn <= end))
            {
                var day = ForDate(receipt.ReceivedOn);
                day.RealizedInflows += receipt.Amount;
                day.Events.Add(new CashFlowEventResponse(
                    receipt.ReceivedOn,
                    $"{revenue.Client.Name}: {revenue.Description}",
                    revenue.Company.Name,
                    "Receita",
                    "Entrada",
                    true,
                    receipt.Amount));
            }

            var pending = revenue.GrossAmount - revenue.WithheldAmount - revenue.Receipts.Sum(x => x.Amount);
            if (pending > 0m && revenue.ExpectedReceiptDate >= start && revenue.ExpectedReceiptDate <= end)
            {
                var day = ForDate(revenue.ExpectedReceiptDate);
                day.ProjectedInflows += pending;
                day.Events.Add(new CashFlowEventResponse(
                    revenue.ExpectedReceiptDate,
                    $"{revenue.Client.Name}: {revenue.Description}",
                    revenue.Company.Name,
                    "Receita",
                    "Entrada",
                    false,
                    pending));
            }
        }

        foreach (var expense in expenses)
        {
            foreach (var payment in expense.Payments.Where(x => x.PaidOn >= start && x.PaidOn <= end))
            {
                if (deduplicatedExpensePaymentIds.Contains(payment.Id))
                    continue;

                var day = ForDate(payment.PaidOn);
                day.RealizedOutflows += payment.Amount;
                day.Events.Add(new CashFlowEventResponse(
                    payment.PaidOn,
                    expense.Description,
                    expense.Company.Name,
                    "Despesa",
                    "Saída",
                    true,
                    payment.Amount));
            }

            var pending = expense.Amount - expense.Payments.Sum(x => x.Amount);
            if (pending > 0m && expense.DueDate >= start && expense.DueDate <= end)
            {
                var day = ForDate(expense.DueDate);
                day.ProjectedOutflows += pending;
                day.Events.Add(new CashFlowEventResponse(
                    expense.DueDate,
                    expense.Description,
                    expense.Company.Name,
                    "Despesa",
                    "Saída",
                    false,
                    pending));
            }
        }

        foreach (var distribution in distributions)
        {
            foreach (var payment in distribution.Payments.Where(x => x.PaidOn >= start && x.PaidOn <= end))
            {
                var day = ForDate(payment.PaidOn);
                day.RealizedOutflows += payment.Amount;
                day.Events.Add(new CashFlowEventResponse(
                    payment.PaidOn,
                    $"{distribution.PayingCycle.Contract.Client.Name}: {distribution.RuleNameSnapshot} - {distribution.Beneficiary.Name}",
                    distribution.PayingCycle.Company.Name,
                    "Distribuição",
                    "Saída",
                    true,
                    payment.Amount));
            }

            if (distribution.Status == CycleDistributionStatus.Cancelled ||
                distribution.DistributionRule?.BaseType == DistributionBaseType.Remainder ||
                !distribution.PaymentDueDate.HasValue ||
                distribution.PaymentDueDate.Value < start ||
                distribution.PaymentDueDate.Value > end)
            {
                continue;
            }

            var expected = distribution.AdjustedAmount ?? distribution.ExpectedAmount;
            if (expected.HasValue)
            {
                var pending = expected.Value - distribution.Payments.Sum(x => x.Amount);
                if (pending > 0m)
                {
                    var day = ForDate(distribution.PaymentDueDate.Value);
                    day.ProjectedOutflows += pending;
                    day.Events.Add(new CashFlowEventResponse(
                        distribution.PaymentDueDate.Value,
                        $"{distribution.PayingCycle.Contract.Client.Name}: {distribution.RuleNameSnapshot} - {distribution.Beneficiary.Name}",
                        distribution.PayingCycle.Company.Name,
                        "Distribuição",
                        "Saída",
                        false,
                        pending));
                }
            }
        }

        foreach (var review in legacyPaymentReviews)
        {
            var payment = review.ProfessionalPayment;
            var day = ForDate(payment.PaidOn);
            day.RealizedOutflows += payment.Amount;
            day.Events.Add(new CashFlowEventResponse(
                payment.PaidOn,
                $"{payment.Closing.Professional.Name}: pagamento legado",
                review.Company!.Name,
                "Pagamento profissional (legado)",
                "Saída",
                true,
                payment.Amount));
        }

        var balance = startingBalance;
        var days = totalsByDate.OrderBy(x => x.Key).Select(x =>
        {
            var inflows = normalizedView switch
            {
                "realized" => x.Value.RealizedInflows,
                "projected" => x.Value.ProjectedInflows,
                _ => x.Value.RealizedInflows + x.Value.ProjectedInflows
            };
            var outflows = normalizedView switch
            {
                "realized" => x.Value.RealizedOutflows,
                "projected" => x.Value.ProjectedOutflows,
                _ => x.Value.RealizedOutflows + x.Value.ProjectedOutflows
            };
            balance += inflows - outflows;

            return new CashFlowDayResponse(
                x.Key,
                x.Value.RealizedInflows,
                x.Value.ProjectedInflows,
                x.Value.RealizedOutflows,
                x.Value.ProjectedOutflows,
                inflows,
                outflows,
                inflows - outflows,
                balance,
                x.Value.Events
                    .OrderByDescending(eventItem => eventItem.IsRealized)
                    .ThenBy(eventItem => eventItem.Description)
                    .ToList());
        }).ToList();

        var totalInflows = days.Sum(x => x.Inflows);
        var totalOutflows = days.Sum(x => x.Outflows);
        var committedAmount = normalizedView == "realized"
            ? 0m
            : totalsByDate.Values.Sum(x => x.ProjectedOutflows);

        return new CashFlowResponse(
            year,
            month,
            normalizedView,
            days,
            totalInflows,
            totalOutflows,
            totalInflows - totalOutflows,
            startingBalance,
            balance,
            committedAmount);
    }

    private async Task<decimal> GetStartingBalanceAsync(
        DateOnly competence,
        Guid? companyId,
        CancellationToken cancellationToken)
    {
        var policies = await db.CompanyCashPolicies.AsNoTracking()
            .Where(x => x.CarryForwardBalance &&
                (!companyId.HasValue || x.CompanyId == companyId.Value))
            .ToListAsync(cancellationToken);
        if (policies.Count == 0)
            return 0m;

        var previousCompetence = competence.AddMonths(-1);
        var companyIds = policies.Select(x => x.CompanyId).ToArray();
        var previousCycles = await db.FinancialCycles.AsNoTracking()
            .Where(x =>
                companyIds.Contains(x.CompanyId) &&
                x.Competence == previousCompetence)
            .Select(x => new { x.CompanyId, x.Status, x.OwnerRemainder })
            .ToListAsync(cancellationToken);

        return policies.Sum(policy =>
        {
            var cycles = previousCycles.Where(x => x.CompanyId == policy.CompanyId).ToList();
            return cycles.Count > 0 && cycles.All(x => x.Status == FinancialCycleStatus.Completed)
                ? cycles.Sum(x => x.OwnerRemainder)
                : 0m;
        });
    }

    private sealed class FlowAccumulator
    {
        public decimal RealizedInflows { get; set; }
        public decimal ProjectedInflows { get; set; }
        public decimal RealizedOutflows { get; set; }
        public decimal ProjectedOutflows { get; set; }
        public List<CashFlowEventResponse> Events { get; } = [];
    }
}
