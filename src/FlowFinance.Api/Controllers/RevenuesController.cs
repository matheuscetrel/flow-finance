using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/revenues")]
[Authorize]
public class RevenuesController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RevenueResponse>>> GetAll(
        [FromQuery] Guid? companyId,
        [FromQuery] int? year,
        [FromQuery] int? month,
        CancellationToken cancellationToken)
    {
        if (!TryGetPeriod(year, month, out var start, out var end))
            return BadRequest("Informe um ano entre 2000 e 2100 e um mês entre 1 e 12.");

        var query = db.Revenues.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Client)
            .Include(x => x.Receipts)
            .AsQueryable();

        if (companyId.HasValue)
            query = query.Where(x => x.CompanyId == companyId.Value);
        if (start.HasValue && end.HasValue)
            query = query.Where(x => x.Competence >= start.Value && x.Competence <= end.Value);

        var revenues = await query.OrderByDescending(x => x.Competence).ThenBy(x => x.Description)
            .ToListAsync(cancellationToken);
        return Ok(revenues.Select(Map).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RevenueResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var revenue = await LoadRevenue(id, cancellationToken);
        return revenue is null ? NotFound() : Ok(Map(revenue));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<RevenueResponse>> Create(
        RevenueRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            return BadRequest("A solicitação precisa de um identificador para evitar duplicidades.");
        var existingRequest = await db.IdempotencyRecords.FirstOrDefaultAsync(
            x => x.RequestId == request.RequestId,
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ResourceType != "Revenue")
                return Conflict("Este identificador já foi usado em outra operação.");
            var existingRevenue = await LoadRevenue(existingRequest.ResourceId, cancellationToken);
            return existingRevenue is null
                ? Conflict("A solicitação já foi processada, mas o lançamento não está disponível.")
                : Ok(Map(existingRevenue));
        }

        if (!ValidDate(request.Competence) || !ValidDate(request.ExpectedReceiptDate) ||
            (request.IssuedOn.HasValue && !ValidDate(request.IssuedOn.Value)))
            return BadRequest("Informe datas válidas para competência, emissão e recebimento previsto.");
        if (request.WithheldAmount > request.GrossAmount)
            return BadRequest("O valor retido não pode ser maior que o valor bruto.");

        var companyExists = await db.Companies.AnyAsync(
            x => x.Id == request.CompanyId && x.Active, cancellationToken);
        if (!companyExists)
            return BadRequest("Selecione uma empresa ativa.");

        var clientExists = await db.Clients.AnyAsync(
            x => x.Id == request.ClientId && x.Active, cancellationToken);
        if (!clientExists)
            return BadRequest("Selecione um cliente ativo.");

        var revenue = new Revenue
        {
            CompanyId = request.CompanyId,
            ClientId = request.ClientId,
            Description = request.Description.Trim(),
            Reference = Clean(request.Reference),
            Competence = request.Competence,
            IssuedOn = request.IssuedOn,
            ExpectedReceiptDate = request.ExpectedReceiptDate,
            GrossAmount = request.GrossAmount,
            WithheldAmount = request.WithheldAmount,
            Notes = Clean(request.Notes)
        };
        db.Revenues.Add(revenue);
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            RequestId = request.RequestId,
            ResourceType = "Revenue",
            ResourceId = revenue.Id
        });
        await db.SaveChangesAsync(cancellationToken);

        var created = await LoadRevenue(revenue.Id, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = revenue.Id }, Map(created!));
    }

    [HttpPost("{id:guid}/receipts")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<RevenueResponse>> AddReceipt(
        Guid id,
        RevenueReceiptRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            return BadRequest("A solicitação precisa de um identificador para evitar duplicidades.");
        var existingRequest = await db.IdempotencyRecords.FirstOrDefaultAsync(
            x => x.RequestId == request.RequestId,
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ResourceType != "RevenueReceipt" || existingRequest.ResourceId != id)
                return Conflict("Este identificador já foi usado em outra operação.");
            var existingRevenue = await LoadRevenue(id, cancellationToken);
            return existingRevenue is null
                ? NotFound()
                : Ok(Map(existingRevenue));
        }

        if (!ValidDate(request.ReceivedOn))
            return BadRequest("Informe uma data válida para o recebimento.");

        var revenue = await db.Revenues.Include(x => x.Receipts)
            .Include(x => x.FinancialCycle)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (revenue is null)
            return NotFound();
        if (revenue.FinancialCycle?.Status == FinancialCycleStatus.Completed)
            return Conflict("O ciclo foi concluído; reabra-o antes de registrar novos recebimentos.");

        var pending = revenue.GrossAmount - revenue.WithheldAmount - revenue.Receipts.Sum(x => x.Amount);
        if (request.Amount > pending)
            return BadRequest("O recebimento não pode ser maior que o saldo pendente.");

        var receipt = new RevenueReceipt
        {
            RevenueId = id,
            Amount = request.Amount,
            ReceivedOn = request.ReceivedOn,
            Notes = Clean(request.Notes)
        };
        db.RevenueReceipts.Add(receipt);
        db.CashMovements.Add(new CashMovement
        {
            CompanyId = revenue.CompanyId,
            Direction = CashMovementDirection.Inflow,
            SourceType = CashMovementSourceType.RevenueReceipt,
            SourceId = receipt.Id,
            Amount = receipt.Amount,
            EffectiveDate = receipt.ReceivedOn,
            Description = $"Recebimento: {revenue.Description}"
        });
        if (revenue.FinancialCycle is { } cycle)
        {
            db.CycleAuditEvents.Add(new CycleAuditEvent
            {
                FinancialCycleId = cycle.Id,
                ActorUserId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)
                    ? actorId
                    : null,
                ActorDisplayName = User.Identity?.Name ?? "Administrador autenticado",
                Action = "ReceiptRecorded",
                Justification = Clean(request.Notes),
                BeforeSnapshotJson = System.Text.Json.JsonSerializer.Serialize(new
                {
                    ReceivedAmount = revenue.Receipts.Sum(x => x.Amount),
                    PendingAmount = pending
                }),
                AfterSnapshotJson = System.Text.Json.JsonSerializer.Serialize(new
                {
                    ReceivedAmount = revenue.Receipts.Sum(x => x.Amount) + receipt.Amount,
                    PendingAmount = pending - receipt.Amount
                })
            });
        }
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            RequestId = request.RequestId,
            ResourceType = "RevenueReceipt",
            ResourceId = id
        });
        await db.SaveChangesAsync(cancellationToken);

        var updated = await LoadRevenue(id, cancellationToken);
        return Ok(Map(updated!));
    }

    private async Task<Revenue?> LoadRevenue(Guid id, CancellationToken cancellationToken) =>
        await db.Revenues.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Client)
            .Include(x => x.Receipts)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    private static RevenueResponse Map(Revenue revenue)
    {
        var received = revenue.Receipts.Sum(x => x.Amount);
        var expected = revenue.GrossAmount - revenue.WithheldAmount;
        var pending = expected - received;
        var status = pending <= 0
            ? "Recebida"
            : received > 0
                ? "Parcialmente recebida"
                : revenue.ExpectedReceiptDate < DateOnly.FromDateTime(DateTime.Now)
                    ? "Vencida"
                    : "Prevista";

        return new RevenueResponse(
            revenue.Id,
            revenue.CompanyId,
            revenue.Company.Name,
            revenue.ClientId,
            revenue.Client.Name,
            revenue.Description,
            revenue.Reference,
            revenue.Competence,
            revenue.IssuedOn,
            revenue.ExpectedReceiptDate,
            revenue.GrossAmount,
            revenue.WithheldAmount,
            expected,
            received,
            pending,
            status,
            revenue.Notes,
            revenue.Receipts.OrderBy(x => x.ReceivedOn)
                .Select(x => new RevenueReceiptResponse(x.Id, x.Amount, x.ReceivedOn, x.Notes)).ToList());
    }

    private static bool TryGetPeriod(int? year, int? month, out DateOnly? start, out DateOnly? end)
    {
        start = null;
        end = null;
        if (!year.HasValue && !month.HasValue)
            return true;
        if (!year.HasValue || !month.HasValue || year < 2000 || year > 2100 || month < 1 || month > 12)
            return false;

        start = new DateOnly(year.Value, month.Value, 1);
        end = start.Value.AddMonths(1).AddDays(-1);
        return true;
    }

    private static bool ValidDate(DateOnly date) => date > DateOnly.MinValue;

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
