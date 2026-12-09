using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/beneficiaries")]
[Authorize]
public sealed class BeneficiariesController(IFinancialConfigurationService configurationService) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List beneficiaries")]
    [EndpointDescription("Returns active and inactive beneficiaries available to distribution rules.")]
    [ProducesResponseType(typeof(IReadOnlyList<BeneficiaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BeneficiaryResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var beneficiaries = await configurationService.GetBeneficiariesAsync(cancellationToken);
        return Ok(beneficiaries);
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Get a beneficiary")]
    [ProducesResponseType(typeof(BeneficiaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BeneficiaryResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var beneficiary = await configurationService.GetBeneficiaryAsync(id, cancellationToken);
        return beneficiary is null ? NotFound() : Ok(beneficiary);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Create a beneficiary")]
    [ProducesResponseType(typeof(BeneficiaryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BeneficiaryResponse>> Create(
        CreateBeneficiaryRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var beneficiary = await configurationService.CreateBeneficiaryAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = beneficiary.Id }, beneficiary);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Update a beneficiary")]
    [ProducesResponseType(typeof(BeneficiaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BeneficiaryResponse>> Update(
        Guid id,
        UpdateBeneficiaryRequest request,
        CancellationToken cancellationToken)
    {
        var beneficiary = await configurationService.UpdateBeneficiaryAsync(id, request, cancellationToken);
        return beneficiary is null ? NotFound() : Ok(beneficiary);
    }
}
