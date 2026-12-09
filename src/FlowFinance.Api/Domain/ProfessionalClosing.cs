namespace FlowFinance.Api.Domain;

public class ProfessionalClosing
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfessionalId { get; set; }
    public Professional Professional { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public DateOnly ClosingDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public required string PaymentDeadlineDescription { get; set; }
    public required string Status { get; set; } = "Draft";
    public decimal? ApprovedAmount { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<ProfessionalClosingLine> Lines { get; set; } = [];
    public ICollection<ProfessionalPayment> Payments { get; set; } = [];
}
