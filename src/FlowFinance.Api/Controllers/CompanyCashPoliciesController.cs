using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/companies/{companyId:guid}/cash-policy")]
[Authorize]
public sealed class CompanyCashPoliciesController(ICompanyCashPolicyService service) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Consultar política de caixa da empresa")]
    [ProducesResponseType(typeof(CompanyCashPolicyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CompanyCashPolicyResponse>> Get(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var policy = await service.GetAsync(companyId, cancellationToken);
        return policy is null ? NotFound() : Ok(policy);
    }

    [HttpPut]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Atualizar política de caixa da empresa")]
    [ProducesResponseType(typeof(CompanyCashPolicyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CompanyCashPolicyResponse>> Update(
        Guid companyId,
        UpdateCompanyCashPolicyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var policy = await service.UpdateAsync(companyId, request, cancellationToken);
            return policy is null ? NotFound() : Ok(policy);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }
}
