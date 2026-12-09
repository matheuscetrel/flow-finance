using FlowFinance.Api.Dtos;

namespace FlowFinance.Api.Services;

public interface IFinancialCyclesService
{
    Task<IReadOnlyList<FinancialCycleResponse>> GetAllAsync(
        DateOnly competence,
        Guid? companyId,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> UpdateLineInputAsync(
        Guid cycleId,
        Guid contractLineId,
        UpdateFinancialCycleLineInputRequest request,
        string actorDisplayName,
        CancellationToken cancellationToken);

    Task RecalculateLineCyclesAsync(
        Guid contractLineId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        CancellationToken cancellationToken);

    Task<FinancialCycleGenerationResponse> GenerateAsync(
        GenerateFinancialCyclesRequest request,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse> PreviewDraftAsync(FinancialClosingDraftRequest request, string actorDisplayName, CancellationToken cancellationToken);
    Task<FinancialCycleResponse> ApproveDraftAsync(FinancialClosingDraftRequest request, string actorDisplayName, CancellationToken cancellationToken);
    Task<int> RemoveEmptyDraftsAsync(DateOnly competence, CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> ConfirmAsync(
        Guid cycleId,
        string actorDisplayName,
        CycleActionRequest request,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> CompleteAsync(
        Guid cycleId,
        string actorDisplayName,
        CompleteFinancialCycleRequest request,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> ReopenAsync(
        Guid cycleId,
        string actorDisplayName,
        CycleActionRequest request,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> AdjustDistributionAsync(
        Guid cycleId,
        Guid distributionId,
        string actorDisplayName,
        AdjustCycleDistributionRequest request,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> AddDistributionPaymentAsync(
        Guid cycleId,
        Guid distributionId,
        string actorDisplayName,
        CycleDistributionPaymentRequest request,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> AddExpenseAllocationAsync(
        Guid cycleId,
        string actorDisplayName,
        CreateCycleExpenseAllocationRequest request,
        CancellationToken cancellationToken);

    Task<FinancialCycleResponse?> RemoveExpenseAllocationAsync(
        Guid cycleId,
        Guid allocationId,
        string actorDisplayName,
        CycleActionRequest request,
        CancellationToken cancellationToken);
}
