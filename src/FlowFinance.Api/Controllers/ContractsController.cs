using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/contracts")]
[Authorize]
public sealed class ContractsController(IContractsService contractsService) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Listar contratos")]
    [ProducesResponseType(typeof(IReadOnlyList<ClientContractResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClientContractResponse>>> GetAll(
        [FromQuery] Guid? companyId,
        CancellationToken cancellationToken)
    {
        var contracts = await contractsService.GetAllAsync(companyId, cancellationToken);
        return Ok(contracts);
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Consultar contrato")]
    [ProducesResponseType(typeof(ClientContractResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClientContractResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var contract = await contractsService.GetByIdAsync(id, cancellationToken);
        return contract is null ? NotFound() : Ok(contract);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Cadastrar contrato")]
    [ProducesResponseType(typeof(ClientContractResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ClientContractResponse>> Create(
        CreateClientContractRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var contract = await contractsService.CreateAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = contract.Id }, contract);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Alterar status e identificação do contrato")]
    [ProducesResponseType(typeof(ClientContractResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClientContractResponse>> Update(
        Guid id,
        UpdateClientContractRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var contract = await contractsService.UpdateAsync(id, request, cancellationToken);
            return contract is null ? NotFound() : Ok(contract);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [HttpGet("{contractId:guid}/lines/{lineId:guid}")]
    [EndpointSummary("Consultar linha faturável")]
    [ProducesResponseType(typeof(ContractLineResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractLineResponse>> GetLineById(
        Guid contractId,
        Guid lineId,
        CancellationToken cancellationToken)
    {
        var line = await contractsService.GetLineByIdAsync(contractId, lineId, cancellationToken);
        return line is null ? NotFound() : Ok(line);
    }

    [HttpPost("{contractId:guid}/lines")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Adicionar linha faturável")]
    [ProducesResponseType(typeof(ContractLineResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractLineResponse>> CreateLine(
        Guid contractId,
        ContractLineRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var line = await contractsService.CreateLineAsync(contractId, request, cancellationToken);
            return line is null
                ? NotFound()
                : CreatedAtAction(nameof(GetLineById), new { contractId, lineId = line.Id }, line);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [HttpPut("{contractId:guid}/lines/{lineId:guid}")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Alterar linha faturável")]
    [ProducesResponseType(typeof(ContractLineResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractLineResponse>> UpdateLine(
        Guid contractId,
        Guid lineId,
        ContractLineRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var line = await contractsService.UpdateLineAsync(contractId, lineId, request, cancellationToken);
            return line is null ? NotFound() : Ok(line);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [HttpPost("{contractId:guid}/receipt-schedules")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Adicionar outra data prevista de recebimento")]
    [ProducesResponseType(typeof(ContractReceiptScheduleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractReceiptScheduleResponse>> AddReceiptSchedule(
        Guid contractId,
        AddContractReceiptScheduleRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var schedule = await contractsService.AddReceiptScheduleAsync(
                contractId,
                request,
                cancellationToken);
            return schedule is null
                ? NotFound()
                : CreatedAtAction(nameof(GetById), new { id = contractId }, schedule);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }
}
