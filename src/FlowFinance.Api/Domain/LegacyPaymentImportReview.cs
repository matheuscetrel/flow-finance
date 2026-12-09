namespace FlowFinance.Api.Domain;

public class LegacyPaymentImportReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfessionalPaymentId { get; set; }
    public ProfessionalPayment ProfessionalPayment { get; set; } = null!;
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Guid? MatchedExpensePaymentId { get; set; }
    public ExpensePayment? MatchedExpensePayment { get; set; }
    public LegacyImportDecisionStatus Status { get; set; } = LegacyImportDecisionStatus.Pending;
    public string CandidateExpensePaymentIdsJson { get; set; } = "[]";
    public string? DecisionJustification { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public AppUser? ReviewedByUser { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
