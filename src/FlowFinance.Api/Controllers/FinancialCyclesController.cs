using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/financial-cycles")]
[Authorize]
public sealed class FinancialCyclesController(IFinancialCyclesService financialCyclesService) : ControllerBase
{
    [HttpDelete("empty-drafts")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> RemoveEmptyDrafts([FromQuery] DateOnly competence, CancellationToken cancellationToken)
    {
        if (competence.Day != 1) return BadRequest("Informe o primeiro dia da competência.");
        return Ok(new { removed = await financialCyclesService.RemoveEmptyDraftsAsync(competence, cancellationToken) });
    }

    [HttpPost("draft/preview")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<FinancialCycleResponse>> PreviewDraft(FinancialClosingDraftRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await financialCyclesService.PreviewDraftAsync(request, User.Identity?.Name ?? "Administrador", cancellationToken)); }
        catch (ArgumentException exception) { return BadRequest(exception.Message); }
        catch (InvalidOperationException exception) { return Conflict(exception.Message); }
    }

    [HttpPost("draft/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<FinancialCycleResponse>> ApproveDraft(FinancialClosingDraftRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await financialCyclesService.ApproveDraftAsync(request, User.Identity?.Name ?? "Administrador", cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
        }
        catch (ArgumentException exception) { return BadRequest(exception.Message); }
        catch (InvalidOperationException exception) { return Conflict(exception.Message); }
    }

    [HttpGet]
    [EndpointSummary("Listar ciclos por competência")]
    [ProducesResponseType(typeof(IReadOnlyList<FinancialCycleResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FinancialCycleResponse>>> GetAll(
        [FromQuery] DateOnly competence,
        [FromQuery] Guid? companyId,
        CancellationToken cancellationToken)
    {
        if (competence.Day != 1)
            return BadRequest("A competência deve ser informada como o primeiro dia do mês.");

        var cycles = await financialCyclesService.GetAllAsync(competence, companyId, cancellationToken);
        return Ok(cycles);
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Consultar fechamento")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FinancialCycleResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var cycle = await financialCyclesService.GetByIdAsync(id, cancellationToken);
        return cycle is null ? NotFound() : Ok(cycle);
    }

    [HttpPut("{id:guid}/lines/{contractLineId:guid}/input")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Informar valor ou horas da linha")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FinancialCycleResponse>> UpdateLineInput(
        Guid id,
        Guid contractLineId,
        UpdateFinancialCycleLineInputRequest request,
        CancellationToken cancellationToken)
    {
        var actorDisplayName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actorDisplayName))
            return Unauthorized();

        try
        {
            var cycle = await financialCyclesService.UpdateLineInputAsync(
                id,
                contractLineId,
                request,
                actorDisplayName,
                cancellationToken);
            return cycle is null ? NotFound() : Ok(cycle);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpPost("{id:guid}/confirm")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Confirmar revisão do ciclo")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialCycleResponse>> Confirm(
        Guid id,
        CycleActionRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor))
            return Unauthorized();
        try
        {
            var cycle = await financialCyclesService.ConfirmAsync(id, actor, request, cancellationToken);
            return cycle is null ? NotFound() : Ok(cycle);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpPost("{id:guid}/complete")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Concluir ciclo financeiro")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialCycleResponse>> Complete(
        Guid id,
        CompleteFinancialCycleRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor))
            return Unauthorized();
        try
        {
            var cycle = await financialCyclesService.CompleteAsync(id, actor, request, cancellationToken);
            return cycle is null ? NotFound() : Ok(cycle);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpPost("{id:guid}/reopen")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Reabrir ciclo concluído")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialCycleResponse>> Reopen(
        Guid id,
        CycleActionRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor))
            return Unauthorized();
        try
        {
            var cycle = await financialCyclesService.ReopenAsync(id, actor, request, cancellationToken);
            return cycle is null ? NotFound() : Ok(cycle);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpPatch("{id:guid}/distributions/{distributionId:guid}")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Ajustar valor de distribuição")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialCycleResponse>> AdjustDistribution(
        Guid id,
        Guid distributionId,
        AdjustCycleDistributionRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor))
            return Unauthorized();
        try
        {
            var cycle = await financialCyclesService.AdjustDistributionAsync(
                id,
                distributionId,
                actor,
                request,
                cancellationToken);
            return cycle is null ? NotFound() : Ok(cycle);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpPost("{id:guid}/distributions/{distributionId:guid}/payments")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Registrar pagamento de distribuição")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialCycleResponse>> AddDistributionPayment(
        Guid id,
        Guid distributionId,
        CycleDistributionPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor))
            return Unauthorized();
        try
        {
            var cycle = await financialCyclesService.AddDistributionPaymentAsync(
                id,
                distributionId,
                actor,
                request,
                cancellationToken);
            return cycle is null
                ? NotFound()
                : CreatedAtAction(nameof(GetById), new { id }, cycle);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpPost("{id:guid}/expense-allocations")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Vincular ou ratear despesa ao ciclo")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialCycleResponse>> AddExpenseAllocation(
        Guid id,
        CreateCycleExpenseAllocationRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor))
            return Unauthorized();
        try
        {
            var cycle = await financialCyclesService.AddExpenseAllocationAsync(
                id,
                actor,
                request,
                cancellationToken);
            return cycle is null ? NotFound() : CreatedAtAction(nameof(GetById), new { id }, cycle);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(exception.Message);
        }
    }

    [HttpDelete("{id:guid}/expense-allocations/{allocationId:guid}")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Remover rateio de despesa do ciclo")]
    [ProducesResponseType(typeof(FinancialCycleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialCycleResponse>> RemoveExpenseAllocation(
        Guid id,
        Guid allocationId,
        CycleActionRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(actor))
            return Unauthorized();
        try
        {
            var cycle = await financialCyclesService.RemoveExpenseAllocationAsync(
                id,
                allocationId,
                actor,
                request,
                cancellationToken);
            return cycle is null ? NotFound() : Ok(cycle);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(exception.Message);
        }
    }

    [HttpPost("generate")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Gerar fechamentos da competência")]
    [ProducesResponseType(typeof(FinancialCycleGenerationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancialCycleGenerationResponse>> Generate(
        GenerateFinancialCyclesRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financialCyclesService.GenerateAsync(request, cancellationToken);
        return Ok(result);
    }
}
