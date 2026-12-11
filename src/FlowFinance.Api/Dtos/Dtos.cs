using System.ComponentModel.DataAnnotations;

namespace FlowFinance.Api.Dtos;

public record CompanyRequest(
    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")] string Name,
    [MaxLength(160)] string? TradeName,
    [MaxLength(18)] string? TaxId,
    bool Active = true);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record LoginResponse(string? Token, string Name, string Email, string Role, bool MustChangePassword);

public record ChangeInitialPasswordRequest(
    [Required, EmailAddress, MaxLength(160)] string Email,
    [Required, MaxLength(72)] string CurrentPassword,
    [Required, MaxLength(72)] string NewPassword);

public record PartyRequest(
    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")] string Name,
    [MaxLength(18)] string? TaxId,
    [EmailAddress, MaxLength(160)] string? Email,
    [MaxLength(30)] string? Phone,
    bool Active = true);

public record PartyResponse(
    Guid Id,
    string Name,
    string? TaxId,
    string? Email,
    string? Phone,
    bool Active);

public record RevenueRequest(
    Guid CompanyId,
    Guid ClientId,
    [Required, MinLength(2), MaxLength(200), RegularExpression(@".*\S.*")] string Description,
    [MaxLength(80)] string? Reference,
    DateOnly Competence,
    DateOnly? IssuedOn,
    DateOnly ExpectedReceiptDate,
    [Range(0.01, 999999999999.99)] decimal GrossAmount,
    [Range(0, 999999999999.99)] decimal WithheldAmount,
    [MaxLength(1000)] string? Notes,
    Guid RequestId);

public record RevenueReceiptRequest(
    [Range(0.01, 999999999999.99)] decimal Amount,
    DateOnly ReceivedOn,
    [MaxLength(1000)] string? Notes,
    Guid RequestId);

public record RevenueReceiptResponse(Guid Id, decimal Amount, DateOnly ReceivedOn, string? Notes);

public record RevenueResponse(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid ClientId,
    string ClientName,
    string Description,
    string? Reference,
    DateOnly Competence,
    DateOnly? IssuedOn,
    DateOnly ExpectedReceiptDate,
    decimal GrossAmount,
    decimal WithheldAmount,
    decimal ExpectedAmount,
    decimal ReceivedAmount,
    decimal PendingAmount,
    string Status,
    string? Notes,
    IReadOnlyList<RevenueReceiptResponse> Receipts);

public record ExpenseRequest(
    Guid CompanyId,
    Guid? SupplierId,
    [Required, MinLength(2), MaxLength(200), RegularExpression(@".*\S.*")] string Description,
    [Required, MinLength(2), MaxLength(80), RegularExpression(@".*\S.*")] string Category,
    DateOnly Competence,
    DateOnly DueDate,
    [Range(0.01, 999999999999.99)] decimal Amount,
    [MaxLength(1000)] string? Notes,
    Guid RequestId);

public record ExpensePaymentRequest(
    [Range(0.01, 999999999999.99)] decimal Amount,
    DateOnly PaidOn,
    [MaxLength(1000)] string? Notes,
    Guid RequestId);

public record ExpensePaymentResponse(Guid Id, decimal Amount, DateOnly PaidOn, string? Notes);

public record ExpenseResponse(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid? SupplierId,
    string? SupplierName,
    string Description,
    string Category,
    DateOnly Competence,
    DateOnly DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal PendingAmount,
    string Status,
    string? Notes,
    IReadOnlyList<ExpensePaymentResponse> Payments);

public record CashFlowDayResponse(
    DateOnly Date,
    decimal RealizedInflows,
    decimal ProjectedInflows,
    decimal RealizedOutflows,
    decimal ProjectedOutflows,
    decimal Inflows,
    decimal Outflows,
    decimal Net,
    decimal CumulativeBalance,
    IReadOnlyList<CashFlowEventResponse> Events);

public record CashFlowEventResponse(
    DateOnly Date,
    string Description,
    string CompanyName,
    string Kind,
    string Direction,
    bool IsRealized,
    decimal Amount);

public record CashFlowResponse(
    int Year,
    int Month,
    string View,
    IReadOnlyList<CashFlowDayResponse> Days,
    decimal TotalInflows,
    decimal TotalOutflows,
    decimal Net,
    decimal StartingBalance,
    decimal AvailableAmount,
    decimal CommittedAmount);

public record ProfessionalRuleRequest(
    [Required, MinLength(2), MaxLength(120), RegularExpression(@".*\S.*")] string Name,
    [Required, RegularExpression("MonthlyFixed|Hourly|Project|Benefit")] string Type,
    [Range(0.01, 999999999999.99)] decimal Amount,
    [Range(0.01, 10000)] decimal? MonthlyHours,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);

public record ProfessionalRequest(
    [Required, MinLength(2), MaxLength(160), RegularExpression(@".*\S.*")] string Name,
    [Required, MinLength(2), MaxLength(40)] string ContractType,
    [MaxLength(18)] string? TaxId,
    [EmailAddress, MaxLength(160)] string? Email,
    [MaxLength(30)] string? Phone,
    [Range(1, 31)] int? ClosingDay,
    [Required, RegularExpression("None|FixedDay|FifthBusinessDay")] string PaymentDeadlineType,
    [Range(1, 31)] int? PaymentDay,
    [Range(0, 2)] int PaymentMonthOffset,
    [MaxLength(1000)] string? Notes,
    bool Active,
    IReadOnlyList<ProfessionalRuleRequest>? Rules);

public record ProfessionalRuleResponse(
    Guid Id,
    string Name,
    string Type,
    decimal Amount,
    decimal? MonthlyHours,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);

public record ProfessionalResponse(
    Guid Id,
    string Name,
    string ContractType,
    string? TaxId,
    string? Email,
    string? Phone,
    int? ClosingDay,
    string PaymentDeadlineType,
    int? PaymentDay,
    int PaymentMonthOffset,
    string? Notes,
    bool Active,
    IReadOnlyList<ProfessionalRuleResponse> Rules);

public record ProfessionalClosingGenerateRequest(
    [Range(2000, 2100)] int Year,
    [Range(1, 12)] int Month);

public record ProfessionalClosingLineRequest(
    [Required, RegularExpression("Hours|Project|Additional|Deduction")] string Type,
    [Required, MinLength(2), MaxLength(200), RegularExpression(@".*\S.*")] string Description,
    Guid? CompensationRuleId,
    [Range(0.01, 10000)] decimal Quantity,
    [Range(0.01, 999999999999.99)] decimal UnitAmount,
    [MaxLength(500)] string? Justification,
    Guid RequestId);

public record ProfessionalPaymentRequest(
    [Range(0.01, 999999999999.99)] decimal Amount,
    DateOnly PaidOn,
    [MaxLength(1000)] string? Notes,
    Guid RequestId);

public record ProfessionalClosingLineResponse(
    Guid Id,
    Guid? CompensationRuleId,
    string Type,
    string Description,
    decimal Quantity,
    decimal UnitAmount,
    decimal Amount,
    string? Justification);

public record ProfessionalPaymentResponse(Guid Id, decimal Amount, DateOnly PaidOn, string? Notes);

public record ProfessionalClosingResponse(
    Guid Id,
    Guid ProfessionalId,
    string ProfessionalName,
    string ContractType,
    int Year,
    int Month,
    DateOnly ClosingDate,
    DateOnly? DueDate,
    string PaymentDeadlineDescription,
    string Status,
    decimal CalculatedAmount,
    decimal? ApprovedAmount,
    decimal PaidAmount,
    decimal PendingAmount,
    DateTimeOffset? ApprovedAt,
    IReadOnlyList<ProfessionalClosingLineResponse> Lines,
    IReadOnlyList<ProfessionalPaymentResponse> Payments);

public record InvoiceImportResponse(
    Guid Id,
    string FileName,
    string Status,
    int PageCount,
    string ExtractedText,
    string? SuggestedNumber,
    string? SuggestedIssueDate,
    string? SuggestedGrossAmount,
    string? SuggestedServiceDescription,
    DateTimeOffset CreatedAt);

public record InvoiceImportSummaryResponse(
    Guid Id,
    string FileName,
    string Status,
    int PageCount,
    DateTimeOffset CreatedAt,
    Guid? RevenueId);

public record InvoiceImportConfirmRequest(
    Guid CompanyId,
    Guid ClientId,
    [Required, MinLength(2), MaxLength(200), RegularExpression(@".*\S.*")] string Description,
    [Required] DateOnly Competence,
    DateOnly? IssuedOn,
    [Required] DateOnly ExpectedReceiptDate,
    [Range(0.01, 999999999999.99)] decimal GrossAmount,
    [Range(0, 999999999999.99)] decimal WithheldAmount,
    [MaxLength(80)] string? Reference,
    [MaxLength(1000)] string? Notes);
