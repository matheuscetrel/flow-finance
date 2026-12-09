using System.Security.Claims;
using System.Text.Json;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/legacy-payment-reviews")]
[Authorize(Roles = "Admin")]
public sealed class LegacyPaymentReviewsController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<LegacyPaymentReviewResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LegacyPaymentReviewResponse>>> Get(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken cancellationToken)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            return BadRequest("Informe um ano entre 2000 e 2100 e um mês entre 1 e 12.");

        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var payments = await db.ProfessionalPayments.AsNoTracking()
            .Include(x => x.Closing).ThenInclude(x => x.Professional)
            .Where(x => x.PaidOn >= start && x.PaidOn <= end)
            .OrderBy(x => x.PaidOn)
            .ThenBy(x => x.Closing.Professional.Name)
            .ToListAsync(cancellationToken);
        var paymentIds = payments.Select(x => x.Id).ToArray();
        var reviews = await db.LegacyPaymentImportReviews.AsNoTracking()
            .Where(x => paymentIds.Contains(x.ProfessionalPaymentId))
            .ToDictionaryAsync(x => x.ProfessionalPaymentId, cancellationToken);
        var expensePayments = await CandidateExpensePayments(start, end)
            .ToListAsync(cancellationToken);

        return Ok(payments.Select(payment =>
        {
            reviews.TryGetValue(payment.Id, out var review);
            return Map(payment, review, FindCandidates(payment, expensePayments));
        }).ToList());
    }

    [HttpPut("{professionalPaymentId:guid}")]
    [ProducesResponseType(typeof(LegacyPaymentReviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LegacyPaymentReviewResponse>> Decide(
        Guid professionalPaymentId,
        LegacyPaymentReviewDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var payment = await db.ProfessionalPayments
            .Include(x => x.Closing).ThenInclude(x => x.Professional)
            .FirstOrDefaultAsync(x => x.Id == professionalPaymentId, cancellationToken);
        if (payment is null)
            return NotFound();

        if (!Enum.TryParse<LegacyImportDecisionStatus>(request.Decision, out var decision))
            return BadRequest("A decisão deve ser Include ou Exclude.");

        var candidates = await CandidateExpensePayments(payment.PaidOn, payment.PaidOn)
            .ToListAsync(cancellationToken);
        var matchingCandidates = FindCandidates(payment, candidates);
        Company? company = null;
        if (decision == LegacyImportDecisionStatus.Include)
        {
            if (request.MatchedExpensePaymentId.HasValue)
            {
                var match = matchingCandidates.FirstOrDefault(x =>
                    x.ExpensePaymentId == request.MatchedExpensePaymentId.Value);
                if (match is null)
                    return BadRequest("A despesa associada deve ter o mesmo valor e data do pagamento profissional.");
                if (request.CompanyId.HasValue && request.CompanyId != match.CompanyId)
                    return BadRequest("A empresa deve ser a mesma do pagamento de despesa associado.");
                company = await db.Companies.FirstOrDefaultAsync(
                    x => x.Id == match.CompanyId,
                    cancellationToken);
            }
            else if (request.CompanyId.HasValue)
            {
                company = await db.Companies.FirstOrDefaultAsync(
                    x => x.Id == request.CompanyId.Value,
                    cancellationToken);
            }

            if (company is null)
                return BadRequest("Selecione a empresa para incluir este pagamento no fluxo de caixa.");

            if (request.MatchedExpensePaymentId.HasValue &&
                await db.LegacyPaymentImportReviews.AnyAsync(x =>
                    x.Status == LegacyImportDecisionStatus.Include &&
                    x.MatchedExpensePaymentId == request.MatchedExpensePaymentId &&
                    x.ProfessionalPaymentId != professionalPaymentId,
                    cancellationToken))
            {
                return Conflict("Este pagamento de despesa já está associado a outro pagamento profissional.");
            }
        }

        var review = await db.LegacyPaymentImportReviews.FirstOrDefaultAsync(
            x => x.ProfessionalPaymentId == professionalPaymentId,
            cancellationToken);
        if (review is null)
        {
            review = new LegacyPaymentImportReview { ProfessionalPaymentId = professionalPaymentId };
            db.LegacyPaymentImportReviews.Add(review);
        }

        review.Status = decision;
        review.CompanyId = company?.Id;
        review.MatchedExpensePaymentId =
            decision == LegacyImportDecisionStatus.Include ? request.MatchedExpensePaymentId : null;
        review.CandidateExpensePaymentIdsJson = JsonSerializer.Serialize(
            matchingCandidates.Select(x => x.ExpensePaymentId));
        review.DecisionJustification = request.Justification.Trim();
        review.ReviewedByUserId = Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var reviewerId) ? reviewerId : null;
        review.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return Ok(Map(payment, review, matchingCandidates));
    }

    private IQueryable<ExpensePayment> CandidateExpensePayments(DateOnly start, DateOnly end) =>
        db.ExpensePayments.AsNoTracking()
            .Include(x => x.Expense).ThenInclude(x => x.Company)
            .Where(x => x.PaidOn >= start && x.PaidOn <= end);

    private static IReadOnlyList<LegacyExpensePaymentCandidateResponse> FindCandidates(
        ProfessionalPayment payment,
        IEnumerable<ExpensePayment> expensePayments) =>
        expensePayments
            .Where(x => x.Amount == payment.Amount && x.PaidOn == payment.PaidOn)
            .OrderBy(x => x.Expense.Company.Name)
            .ThenBy(x => x.Expense.Description)
            .Select(x => new LegacyExpensePaymentCandidateResponse(
                x.Id,
                x.Expense.CompanyId,
                x.Expense.Company.Name,
                x.Expense.Description,
                x.Amount,
                x.PaidOn))
            .ToList();

    private static LegacyPaymentReviewResponse Map(
        ProfessionalPayment payment,
        LegacyPaymentImportReview? review,
        IReadOnlyList<LegacyExpensePaymentCandidateResponse> candidates) =>
        new(
            payment.Id,
            payment.Closing.Professional.Name,
            payment.Closing.Year,
            payment.Closing.Month,
            payment.Amount,
            payment.PaidOn,
            payment.Notes,
            review?.Status.ToString() ?? LegacyImportDecisionStatus.Pending.ToString(),
            review?.CompanyId,
            review?.MatchedExpensePaymentId,
            review?.DecisionJustification,
            candidates);
}
