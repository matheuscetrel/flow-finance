using FlowFinance.Api.Controllers;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Tests;

public sealed class LegacyPaymentReviewsControllerTests
{
    [Fact]
    public async Task IncludingLegacyPaymentRequiresAnExactExpenseMatchAndStoresReview()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var company = new Company { Name = "MB Flow" };
        var professional = new Professional
        {
            Name = "Professional",
            ContractType = "PJ",
            PaymentDeadlineType = "None"
        };
        var closing = new ProfessionalClosing
        {
            Professional = professional,
            Year = 2026,
            Month = 12,
            ClosingDate = new DateOnly(2026, 12, 1),
            PaymentDeadlineDescription = "Not configured",
            Status = "Paid"
        };
        var paymentDate = new DateOnly(2026, 12, 10);
        var professionalPayment = new ProfessionalPayment
        {
            Closing = closing,
            Amount = 800m,
            PaidOn = paymentDate
        };
        var expense = new Expense
        {
            Company = company,
            Description = "Professional payment",
            Category = "Professional",
            Competence = new DateOnly(2026, 12, 1),
            DueDate = paymentDate,
            Amount = 800m
        };
        var expensePayment = new ExpensePayment
        {
            Expense = expense,
            Amount = 800m,
            PaidOn = paymentDate
        };
        db.ProfessionalPayments.Add(professionalPayment);
        db.ExpensePayments.Add(expensePayment);
        await db.SaveChangesAsync();

        var controller = new LegacyPaymentReviewsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        var invalid = await controller.Decide(
            professionalPayment.Id,
            new LegacyPaymentReviewDecisionRequest
            {
                Decision = "Include",
                CompanyId = company.Id,
                MatchedExpensePaymentId = Guid.NewGuid(),
                Justification = "Conferido manualmente"
            },
            CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(invalid.Result);
        Assert.Empty(db.LegacyPaymentImportReviews);

        var accepted = await controller.Decide(
            professionalPayment.Id,
            new LegacyPaymentReviewDecisionRequest
            {
                Decision = "Include",
                CompanyId = company.Id,
                MatchedExpensePaymentId = expensePayment.Id,
                Justification = "Pagamento duplicado confirmado"
            },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(accepted.Result);
        var review = await db.LegacyPaymentImportReviews.SingleAsync();
        Assert.Equal(LegacyImportDecisionStatus.Include, review.Status);
        Assert.Equal(company.Id, review.CompanyId);
        Assert.Equal(expensePayment.Id, review.MatchedExpensePaymentId);
        Assert.Equal("Pagamento duplicado confirmado", review.DecisionJustification);
    }
}
