using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/clients")]
[Authorize]
public class ClientsController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PartyResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var clients = await db.Clients.AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);
        return Ok(clients.Select(Map).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PartyResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.Clients.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return client is null ? NotFound() : Ok(Map(client));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PartyResponse>> Create(PartyRequest request, CancellationToken cancellationToken)
    {
        var client = new Client
        {
            Name = request.Name.Trim(),
            TaxId = Clean(request.TaxId),
            Email = Clean(request.Email),
            Phone = Clean(request.Phone),
            Active = request.Active
        };
        db.Clients.Add(client);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = client.Id }, Map(client));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PartyResponse>> Update(
        Guid id,
        PartyRequest request,
        CancellationToken cancellationToken)
    {
        var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (client is null)
            return NotFound();

        client.Name = request.Name.Trim();
        client.TaxId = Clean(request.TaxId);
        client.Email = Clean(request.Email);
        client.Phone = Clean(request.Phone);
        client.Active = request.Active;
        client.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(Map(client));
    }

    private static PartyResponse Map(Client client) =>
        new(client.Id, client.Name, client.TaxId, client.Email, client.Phone, client.Active);

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
