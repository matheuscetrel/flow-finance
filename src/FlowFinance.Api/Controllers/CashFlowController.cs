using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/cashflow")]
[Authorize]
public sealed class CashFlowController(ICashFlowService cashFlowService) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Consultar fluxo de caixa consolidado")]
    [ProducesResponseType(typeof(CashFlowResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CashFlowResponse>> Get(
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] Guid? companyId,
        [FromQuery] string view = "consolidated",
        CancellationToken cancellationToken = default)
    {
        if (year < 2000 || year > 2100 || month < 1 || month > 12)
            return BadRequest("Informe um ano entre 2000 e 2100 e um mês entre 1 e 12.");

        var normalizedView = view.Trim().ToLowerInvariant();
        if (normalizedView is not ("realized" or "projected" or "consolidated"))
            return BadRequest("A visão deve ser realized, projected ou consolidated.");

        var result = await cashFlowService.GetAsync(
            year,
            month,
            companyId,
            normalizedView,
            cancellationToken);
        return Ok(result);
    }
}
