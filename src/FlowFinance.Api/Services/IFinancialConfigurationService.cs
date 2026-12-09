using FlowFinance.Api.Dtos;

namespace FlowFinance.Api.Services;

public interface IFinancialConfigurationService
{
    Task<IReadOnlyList<BeneficiaryResponse>> GetBeneficiariesAsync(CancellationToken cancellationToken);
    Task<BeneficiaryResponse?> GetBeneficiaryAsync(Guid id, CancellationToken cancellationToken);
    Task<BeneficiaryResponse> CreateBeneficiaryAsync(CreateBeneficiaryRequest request, CancellationToken cancellationToken);
    Task<BeneficiaryResponse?> UpdateBeneficiaryAsync(Guid id, UpdateBeneficiaryRequest request, CancellationToken cancellationToken);
    Task<DistributionRuleResponse?> GetDistributionRuleAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<DistributionRuleResponse>?> GetDistributionRulesAsync(
        Guid contractId,
        Guid lineId,
        CancellationToken cancellationToken);
    Task<DistributionRuleResponse?> CreateDistributionRuleAsync(
        Guid contractId,
        Guid lineId,
        CreateDistributionRuleRequest request,
        CancellationToken cancellationToken);
    Task<DistributionRuleResponse?> EndDistributionRuleAsync(
        Guid id,
        EndDistributionRuleRequest request,
        CancellationToken cancellationToken);
}
