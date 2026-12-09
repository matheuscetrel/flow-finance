namespace FlowFinance.Api.Domain;

public class InvoiceImport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string FileName { get; set; }
    public required string ContentHash { get; set; }
    public required byte[] PdfBytes { get; set; }
    public required string ExtractedText { get; set; }
    public int PageCount { get; set; }
    public required string Status { get; set; } = "Review";
    public Guid? RevenueId { get; set; }
    public Revenue? Revenue { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ImportedAt { get; set; }
}
