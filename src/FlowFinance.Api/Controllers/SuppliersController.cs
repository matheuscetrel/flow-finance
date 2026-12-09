using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/suppliers")]
[Authorize]
public class SuppliersController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PartyResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var suppliers = await db.Suppliers.AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);
        return Ok(suppliers.Select(Map).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PartyResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var supplier = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return supplier is null ? NotFound() : Ok(Map(supplier));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PartyResponse>> Create(PartyRequest request, CancellationToken cancellationToken)
    {
        var supplier = new Supplier
        {
            Name = request.Name.Trim(),
            TaxId = Clean(request.TaxId),
            Email = Clean(request.Email),
            Phone = Clean(request.Phone),
            Active = request.Active
        };
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = supplier.Id }, Map(supplier));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PartyResponse>> Update(
        Guid id,
        PartyRequest request,
        CancellationToken cancellationToken)
    {
        var supplier = await db.Suppliers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (supplier is null)
            return NotFound();

        supplier.Name = request.Name.Trim();
        supplier.TaxId = Clean(request.TaxId);
        supplier.Email = Clean(request.Email);
        supplier.Phone = Clean(request.Phone);
        supplier.Active = request.Active;
        supplier.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(Map(supplier));
    }

    private static PartyResponse Map(Supplier supplier) =>
        new(supplier.Id, supplier.Name, supplier.TaxId, supplier.Email, supplier.Phone, supplier.Active);

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
