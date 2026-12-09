using System.ComponentModel.DataAnnotations;

namespace FlowFinance.Api.Dtos;

public sealed record LegacyExpensePaymentCandidateResponse(
    Guid ExpensePaymentId,
    Guid CompanyId,
    string CompanyName,
    string ExpenseDescription,
    decimal Amount,
    DateOnly PaidOn);

public sealed record LegacyPaymentReviewResponse(
    Guid ProfessionalPaymentId,
    string ProfessionalName,
    int ClosingYear,
    int ClosingMonth,
    decimal Amount,
    DateOnly PaidOn,
    string? Notes,
    string Status,
    Guid? CompanyId,
    Guid? MatchedExpensePaymentId,
    string? DecisionJustification,
    IReadOnlyList<LegacyExpensePaymentCandidateResponse> Candidates);

public sealed record LegacyPaymentReviewDecisionRequest
{
    [Required, RegularExpression("Include|Exclude")]
    public required string Decision { get; init; }

    public Guid? CompanyId { get; init; }
    public Guid? MatchedExpensePaymentId { get; init; }

    [Required, MinLength(2), MaxLength(1000)]
    public required string Justification { get; init; }
}
