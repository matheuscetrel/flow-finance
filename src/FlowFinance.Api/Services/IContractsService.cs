using FlowFinance.Api.Dtos;

namespace FlowFinance.Api.Services;

public interface IContractsService
{
    Task<IReadOnlyList<ClientContractResponse>> GetAllAsync(Guid? companyId, CancellationToken cancellationToken);
    Task<ClientContractResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ClientContractResponse> CreateAsync(CreateClientContractRequest request, CancellationToken cancellationToken);
    Task<ClientContractResponse?> UpdateAsync(Guid id, UpdateClientContractRequest request, CancellationToken cancellationToken);
    Task<ContractLineResponse?> GetLineByIdAsync(Guid contractId, Guid lineId, CancellationToken cancellationToken);
    Task<ContractLineResponse?> CreateLineAsync(Guid contractId, ContractLineRequest request, CancellationToken cancellationToken);
    Task<ContractLineResponse?> UpdateLineAsync(
        Guid contractId,
        Guid lineId,
        ContractLineRequest request,
        CancellationToken cancellationToken);
    Task<ContractReceiptScheduleResponse?> AddReceiptScheduleAsync(
        Guid contractId,
        AddContractReceiptScheduleRequest request,
        CancellationToken cancellationToken);
}
