using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Tests;

public sealed class CashFlowServiceTests
{
    [Fact]
    public async Task CashflowCountsPaymentOriginsOnceAndSeparatesForecastFromRealized()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var company = new Company { Name = "MB Flow" };
        var client = new Client { Name = "Client" };
        var contract = new ClientContract
        {
            Company = company,
            Client = client,
            Name = "Contract",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            ReceiptRuleType = ContractReceiptRuleType.LastDayOfMonth
        };
        var cycle = new FinancialCycle
        {
            Company = company,
            Contract = contract,
            Competence = new DateOnly(2026, 12, 1),
            ReceiptDate = new DateOnly(2026, 12, 31),
            Status = FinancialCycleStatus.UnderReview
        };
        var revenue = new Revenue
        {
            Company = company,
            Client = client,
            FinancialCycle = cycle,
            Description = "Contract cycle",
            Competence = new DateOnly(2026, 12, 1),
            ExpectedReceiptDate = new DateOnly(2026, 12, 15),
            GrossAmount = 1000m,
            WithheldAmount = 0m
        };
        var revenueReceipt = new RevenueReceipt
        {
            Revenue = revenue,
            Amount = 500m,
            ReceivedOn = new DateOnly(2026, 12, 5)
        };
        revenue.Receipts.Add(revenueReceipt);

        var expense = new Expense
        {
            Company = company,
            Description = "Shared accounting expense",
            Category = "Accounting",
            Competence = new DateOnly(2026, 12, 1),
            DueDate = new DateOnly(2026, 12, 20),
            Amount = 200m
        };
        var expensePayment = new ExpensePayment
        {
            Expense = expense,
            Amount = 100m,
            PaidOn = new DateOnly(2026, 12, 10)
        };
        expense.Payments.Add(expensePayment);

        var professional = new Professional
        {
            Name = "Legacy professional",
            ContractType = "PJ",
            PaymentDeadlineType = "None"
        };
        var professionalClosing = new ProfessionalClosing
        {
            Professional = professional,
            Year = 2026,
            Month = 12,
            ClosingDate = new DateOnly(2026, 12, 1),
            PaymentDeadlineDescription = "Not configured",
            Status = "Paid"
        };
        var legacyPayment = new ProfessionalPayment
        {
            Closing = professionalClosing,
            Amount = expensePayment.Amount,
            PaidOn = expensePayment.PaidOn
        };
        var excludedLegacyPayment = new ProfessionalPayment
        {
            Closing = professionalClosing,
            Amount = 30m,
            PaidOn = new DateOnly(2026, 12, 14)
        };
        var includedReview = new LegacyPaymentImportReview
        {
            ProfessionalPayment = legacyPayment,
            Company = company,
            MatchedExpensePayment = expensePayment,
            MatchedExpensePaymentId = expensePayment.Id,
            Status = LegacyImportDecisionStatus.Include
        };
        var excludedReview = new LegacyPaymentImportReview
        {
            ProfessionalPayment = excludedLegacyPayment,
            Status = LegacyImportDecisionStatus.Exclude
        };

        var beneficiary = new Beneficiary { Name = "Professional", Type = BeneficiaryType.Professional };
        var distribution = new CycleDistribution
        {
            SourceCycle = cycle,
            PayingCycle = cycle,
            Beneficiary = beneficiary,
            RuleNameSnapshot = "Professional amount",
            ConfigurationStatus = RuleConfigurationStatus.Configured,
            ExpectedAmount = 200m,
            PaymentDueDate = new DateOnly(2026, 12, 25),
            Status = CycleDistributionStatus.PartiallyPaid
        };
        var distributionPayment = new CycleDistributionPayment
        {
            CycleDistribution = distribution,
            Amount = 75m,
            PaidOn = new DateOnly(2026, 12, 12)
        };
        distribution.Payments.Add(distributionPayment);

        db.Revenues.Add(revenue);
        db.Expenses.Add(expense);
        db.FinancialCycles.Add(cycle);
        db.CycleDistributions.Add(distribution);
        db.LegacyPaymentImportReviews.AddRange(includedReview, excludedReview);
        db.CashMovements.AddRange(
            Movement(company, CashMovementSourceType.RevenueReceipt, revenueReceipt.Id, 500m, revenueReceipt.ReceivedOn),
            Movement(company, CashMovementSourceType.ExpensePayment, expensePayment.Id, 100m, expensePayment.PaidOn),
            Movement(company, CashMovementSourceType.CycleDistributionPayment, distributionPayment.Id, 75m, distributionPayment.PaidOn));
        await db.SaveChangesAsync();

        var response = await new CashFlowService(db).GetAsync(
            2026,
            12,
            company.Id,
            "consolidated",
            CancellationToken.None);

        Assert.Equal(1000m, response.TotalInflows);
        Assert.Equal(400m, response.TotalOutflows);
        Assert.Equal(600m, response.Net);
        Assert.Equal(600m, response.AvailableAmount);
        Assert.Equal(225m, response.CommittedAmount);
        Assert.Equal(500m, response.Days.Sum(x => x.RealizedInflows));
        Assert.Equal(500m, response.Days.Sum(x => x.ProjectedInflows));
        Assert.Equal(175m, response.Days.Sum(x => x.RealizedOutflows));
        Assert.Equal(225m, response.Days.Sum(x => x.ProjectedOutflows));
        var events = response.Days.SelectMany(x => x.Events).ToList();
        Assert.Contains(events, x => x.Kind == "Distribuição" && x.IsRealized);
        var duplicatedExpenseEvents = events.Where(x =>
            x.Date == expensePayment.PaidOn && x.Amount == expensePayment.Amount).ToList();
        var legacyEvent = Assert.Single(duplicatedExpenseEvents);
        Assert.Equal("Pagamento profissional (legado)", legacyEvent.Kind);
        Assert.DoesNotContain(events, x =>
            x.Date == excludedLegacyPayment.PaidOn && x.Amount == excludedLegacyPayment.Amount);
    }

    private static CashMovement Movement(
        Company company,
        CashMovementSourceType sourceType,
        Guid sourceId,
        decimal amount,
        DateOnly date)
    {
        var isInflow = sourceType == CashMovementSourceType.RevenueReceipt;
        return new CashMovement
        {
            Company = company,
            Direction = isInflow ? CashMovementDirection.Inflow : CashMovementDirection.Outflow,
            SourceType = sourceType,
            SourceId = sourceId,
            Amount = amount,
            EffectiveDate = date,
            Description = "Payment mirror"
        };
    }
}
