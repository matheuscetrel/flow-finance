using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CompaniesController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Company>>> GetAll(
        [FromQuery] bool? active,
        CancellationToken cancellationToken)
    {
        var query = db.Companies.AsNoTracking();
        if (active.HasValue)
            query = query.Where(x => x.Active == active.Value);

        return Ok(await query.OrderBy(x => x.Name).ToListAsync(cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Company>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var company = await db.Companies.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return company is null ? NotFound() : Ok(company);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<Company>> Create(CompanyRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (name.Length < 2)
            return BadRequest("A razão social deve ter pelo menos dois caracteres.");

        if (await db.Companies.AnyAsync(x => x.Name.ToUpper() == name.ToUpper(), cancellationToken))
            return Conflict("Ja existe uma empresa com este nome.");

        var company = new Company
        {
            Name = name,
            TradeName = request.TradeName?.Trim(),
            TaxId = request.TaxId?.Trim(),
            Active = request.Active
        };
        db.Companies.Add(company);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = company.Id }, company);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<Company>> Update(
        Guid id,
        CompanyRequest request,
        CancellationToken cancellationToken)
    {
        var company = await db.Companies.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (company is null)
            return NotFound();

        var name = request.Name.Trim();
        if (name.Length < 2)
            return BadRequest("A razão social deve ter pelo menos dois caracteres.");

        if (await db.Companies.AnyAsync(
                x => x.Id != id && x.Name.ToUpper() == name.ToUpper(),
                cancellationToken))
            return Conflict("Ja existe uma empresa com este nome.");

        company.Name = name;
        company.TradeName = request.TradeName?.Trim();
        company.TaxId = request.TaxId?.Trim();
        company.Active = request.Active;
        company.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(company);
    }
}
