using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/distribution-rules")]
[Authorize]
public sealed class DistributionRulesController(IFinancialConfigurationService configurationService) : ControllerBase
{
    [HttpGet("{id:guid}", Name = "GetDistributionRuleById")]
    [EndpointSummary("Get a distribution rule")]
    [ProducesResponseType(typeof(DistributionRuleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DistributionRuleResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var rule = await configurationService.GetDistributionRuleAsync(id, cancellationToken);
        return rule is null ? NotFound() : Ok(rule);
    }

    [HttpPut("{id:guid}/effective-to")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("End a distribution rule version")]
    [ProducesResponseType(typeof(DistributionRuleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DistributionRuleResponse>> End(
        Guid id,
        EndDistributionRuleRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var rule = await configurationService.EndDistributionRuleAsync(id, request, cancellationToken);
            return rule is null ? NotFound() : Ok(rule);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }
}
