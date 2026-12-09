using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/contracts/{contractId:guid}/lines/{lineId:guid}/distribution-rules")]
[Authorize]
public sealed class ContractDistributionRulesController(
    IFinancialConfigurationService configurationService) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List a contract line's distribution rules")]
    [ProducesResponseType(typeof(IReadOnlyList<DistributionRuleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DistributionRuleResponse>>> GetAll(
        Guid contractId,
        Guid lineId,
        CancellationToken cancellationToken)
    {
        var rules = await configurationService.GetDistributionRulesAsync(contractId, lineId, cancellationToken);
        return rules is null ? NotFound() : Ok(rules);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Create a versioned distribution rule")]
    [ProducesResponseType(typeof(DistributionRuleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DistributionRuleResponse>> Create(
        Guid contractId,
        Guid lineId,
        CreateDistributionRuleRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var rule = await configurationService.CreateDistributionRuleAsync(
                contractId,
                lineId,
                request,
                cancellationToken);
            return rule is null
                ? NotFound()
                : CreatedAtRoute("GetDistributionRuleById", new { id = rule.Id }, rule);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }
}
