namespace FlowFinance.Api.Domain;

public class IdempotencyRecord
{
    public Guid RequestId { get; set; }
    public required string ResourceType { get; set; }
    public Guid ResourceId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
