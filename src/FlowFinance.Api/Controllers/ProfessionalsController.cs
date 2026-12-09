using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/professionals")]
[Authorize]
public class ProfessionalsController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProfessionalResponse>>> GetAll(
        [FromQuery] bool? active,
        CancellationToken cancellationToken)
    {
        var query = db.Professionals.AsNoTracking().Include(x => x.CompensationRules).AsQueryable();
        if (active.HasValue)
            query = query.Where(x => x.Active == active.Value);

        var professionals = await query.OrderBy(x => x.Name).ToListAsync(cancellationToken);
        return Ok(professionals.Select(Map).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProfessionalResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var professional = await db.Professionals.AsNoTracking()
            .Include(x => x.CompensationRules)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return professional is null ? NotFound() : Ok(Map(professional));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ProfessionalResponse>> Create(
        ProfessionalRequest request,
        CancellationToken cancellationToken)
    {
        if (!ValidDeadline(request.PaymentDeadlineType, request.PaymentDay, request.PaymentMonthOffset))
            return BadRequest("Configure um prazo de pagamento válido.");

        var name = request.Name.Trim();
        if (await db.Professionals.AnyAsync(x => x.Name.ToUpper() == name.ToUpper(), cancellationToken))
            return Conflict("Já existe um profissional com este nome.");

        var professional = new Professional
        {
            Name = name,
            ContractType = request.ContractType.Trim(),
            TaxId = Clean(request.TaxId),
            Email = Clean(request.Email),
            Phone = Clean(request.Phone),
            ClosingDay = request.ClosingDay,
            PaymentDeadlineType = request.PaymentDeadlineType,
            PaymentDay = request.PaymentDeadlineType == "FixedDay" ? request.PaymentDay : null,
            PaymentMonthOffset = request.PaymentMonthOffset,
            Notes = Clean(request.Notes),
            Active = request.Active
        };

        foreach (var rule in request.Rules ?? [])
        {
            if (!ValidRule(rule))
                return BadRequest($"A regra '{rule.Name}' possui vigência ou valores inválidos.");

            professional.CompensationRules.Add(MapRule(rule));
        }

        db.Professionals.Add(professional);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = professional.Id }, Map(professional));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ProfessionalResponse>> Update(
        Guid id,
        ProfessionalRequest request,
        CancellationToken cancellationToken)
    {
        var professional = await db.Professionals.Include(x => x.CompensationRules)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (professional is null)
            return NotFound();
        if (!ValidDeadline(request.PaymentDeadlineType, request.PaymentDay, request.PaymentMonthOffset))
            return BadRequest("Configure um prazo de pagamento válido.");

        var name = request.Name.Trim();
        if (await db.Professionals.AnyAsync(
                x => x.Id != id && x.Name.ToUpper() == name.ToUpper(), cancellationToken))
            return Conflict("Já existe um profissional com este nome.");

        professional.Name = name;
        professional.ContractType = request.ContractType.Trim();
        professional.TaxId = Clean(request.TaxId);
        professional.Email = Clean(request.Email);
        professional.Phone = Clean(request.Phone);
        professional.ClosingDay = request.ClosingDay;
        professional.PaymentDeadlineType = request.PaymentDeadlineType;
        professional.PaymentDay = request.PaymentDeadlineType == "FixedDay" ? request.PaymentDay : null;
        professional.PaymentMonthOffset = request.PaymentMonthOffset;
        professional.Notes = Clean(request.Notes);
        professional.Active = request.Active;
        professional.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(Map(professional));
    }

    [HttpPost("{id:guid}/rules")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ProfessionalResponse>> AddRule(
        Guid id,
        ProfessionalRuleRequest request,
        CancellationToken cancellationToken)
    {
        var professional = await db.Professionals.Include(x => x.CompensationRules)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (professional is null)
            return NotFound();
        if (!ValidRule(request))
            return BadRequest("A regra possui vigência ou valores inválidos.");

        var matchingRules = professional.CompensationRules
            .Where(x => x.Type == request.Type &&
                string.Equals(x.Name, request.Name.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matchingRules.Any(x => x.EffectiveFrom >= request.EffectiveFrom))
            return Conflict("A nova regra deve começar depois da vigência de uma regra existente com o mesmo nome.");

        foreach (var previousRule in matchingRules.Where(x =>
                     !x.EffectiveTo.HasValue || x.EffectiveTo.Value >= request.EffectiveFrom))
            previousRule.EffectiveTo = request.EffectiveFrom.AddDays(-1);

        professional.CompensationRules.Add(MapRule(request));
        professional.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(Map(professional));
    }

    private static ProfessionalResponse Map(Professional professional) =>
        new(
            professional.Id,
            professional.Name,
            professional.ContractType,
            professional.TaxId,
            professional.Email,
            professional.Phone,
            professional.ClosingDay,
            professional.PaymentDeadlineType,
            professional.PaymentDay,
            professional.PaymentMonthOffset,
            professional.Notes,
            professional.Active,
            professional.CompensationRules.OrderBy(x => x.EffectiveFrom)
                .ThenBy(x => x.Name)
                .Select(x => new ProfessionalRuleResponse(
                    x.Id, x.Name, x.Type, x.Amount, x.MonthlyHours, x.EffectiveFrom, x.EffectiveTo))
                .ToList());

    private static ProfessionalCompensationRule MapRule(ProfessionalRuleRequest request) =>
        new()
        {
            Name = request.Name.Trim(),
            Type = request.Type,
            Amount = request.Amount,
            MonthlyHours = request.MonthlyHours,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo
        };

    private static bool ValidRule(ProfessionalRuleRequest request) =>
        request.EffectiveFrom > DateOnly.MinValue &&
        (!request.EffectiveTo.HasValue || request.EffectiveTo.Value >= request.EffectiveFrom) &&
        (request.Type != "MonthlyFixed" || !request.MonthlyHours.HasValue ||
         request.MonthlyHours.Value > 0);

    private static bool ValidDeadline(string type, int? day, int monthOffset) =>
        type switch
        {
            "None" => !day.HasValue,
            "FixedDay" => day is >= 1 and <= 31 && monthOffset is >= 0 and <= 2,
            "FifthBusinessDay" => !day.HasValue && monthOffset is >= 0 and <= 2,
            _ => false
        };

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
