using FlowFinance.Api.Dtos;

namespace FlowFinance.Api.Services;

public interface ICashFlowService
{
    Task<CashFlowResponse> GetAsync(
        int year,
        int month,
        Guid? companyId,
        string view,
        CancellationToken cancellationToken);
}
