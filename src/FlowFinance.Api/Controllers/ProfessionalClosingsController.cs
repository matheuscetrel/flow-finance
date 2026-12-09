using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/professional-closings")]
[Authorize]
public class ProfessionalClosingsController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProfessionalClosingResponse>>> GetAll(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken cancellationToken)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            return BadRequest("Informe um ano entre 2000 e 2100 e um mês entre 1 e 12.");

        var closings = await db.ProfessionalClosings.AsNoTracking()
            .Include(x => x.Professional)
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .Where(x => x.Year == year && x.Month == month)
            .OrderBy(x => x.Professional.Name)
            .ToListAsync(cancellationToken);

        return Ok(closings.Select(Map).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProfessionalClosingResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var closing = await Load(id, cancellationToken);
        return closing is null ? NotFound() : Ok(Map(closing));
    }

    [HttpPost("generate")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IReadOnlyList<ProfessionalClosingResponse>>> Generate(
        ProfessionalClosingGenerateRequest request,
        CancellationToken cancellationToken)
    {
        var professionals = await db.Professionals.AsNoTracking()
            .Include(x => x.CompensationRules)
            .Where(x => x.Active)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
        var existingIds = await db.ProfessionalClosings
            .Where(x => x.Year == request.Year && x.Month == request.Month)
            .Select(x => x.ProfessionalId)
            .ToListAsync(cancellationToken);
        var periodStart = new DateOnly(request.Year, request.Month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var createdClosings = new List<ProfessionalClosing>();

        foreach (var professional in professionals.Where(x => !existingIds.Contains(x.Id)))
        {
            var closingDay = Math.Min(professional.ClosingDay ?? periodEnd.Day, periodEnd.Day);
            var deadlineMonth = periodStart.AddMonths(professional.PaymentMonthOffset);
            var (dueDate, deadlineDescription) = GetDeadline(professional, deadlineMonth);
            var closing = new ProfessionalClosing
            {
                ProfessionalId = professional.Id,
                Year = request.Year,
                Month = request.Month,
                ClosingDate = new DateOnly(request.Year, request.Month, closingDay),
                DueDate = dueDate,
                PaymentDeadlineDescription = deadlineDescription,
                Status = "Draft"
            };

            var applicableRules = professional.CompensationRules.Where(rule =>
                rule.EffectiveFrom <= periodEnd &&
                (!rule.EffectiveTo.HasValue || rule.EffectiveTo.Value >= periodStart));
            foreach (var rule in applicableRules.Where(x => x.Type is "MonthlyFixed" or "Benefit"))
            {
                var activeFrom = rule.EffectiveFrom > periodStart ? rule.EffectiveFrom : periodStart;
                var activeTo = rule.EffectiveTo.HasValue && rule.EffectiveTo.Value < periodEnd
                    ? rule.EffectiveTo.Value
                    : periodEnd;
                var activeDays = activeTo.DayNumber - activeFrom.DayNumber + 1;
                var periodDays = periodEnd.DayNumber - periodStart.DayNumber + 1;
                var amount = decimal.Round(
                    rule.Amount * activeDays / periodDays,
                    2,
                    MidpointRounding.AwayFromZero);

                closing.Lines.Add(new ProfessionalClosingLine
                {
                    CompensationRuleId = rule.Id,
                    Type = rule.Type,
                    Description = rule.Name,
                    Quantity = 1,
                    UnitAmount = amount,
                    Amount = amount
                });
            }

            db.ProfessionalClosings.Add(closing);
            createdClosings.Add(closing);
        }

        await db.SaveChangesAsync(cancellationToken);
        var closings = await db.ProfessionalClosings.AsNoTracking()
            .Include(x => x.Professional)
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .Where(x => x.Year == request.Year && x.Month == request.Month)
            .OrderBy(x => x.Professional.Name)
            .ToListAsync(cancellationToken);

        return Ok(closings.Select(Map).ToList());
    }

    [HttpPost("{id:guid}/lines")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ProfessionalClosingResponse>> AddLine(
        Guid id,
        ProfessionalClosingLineRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            return BadRequest("A solicitação precisa de um identificador para evitar duplicidades.");
        var existingRequest = await db.IdempotencyRecords.FirstOrDefaultAsync(
            x => x.RequestId == request.RequestId,
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ResourceType != "ProfessionalClosingLine" || existingRequest.ResourceId != id)
                return Conflict("Este identificador já foi usado em outra operação.");
            var existingClosing = await Load(id, cancellationToken);
            return existingClosing is null
                ? NotFound()
                : Ok(Map(existingClosing));
        }

        var closing = await db.ProfessionalClosings
            .Include(x => x.Professional)
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (closing is null)
            return NotFound();
        if (closing.Status != "Draft")
            return Conflict("Um fechamento aprovado não pode ser alterado.");
        if (request.Type is "Additional" or "Deduction" && string.IsNullOrWhiteSpace(request.Justification))
            return BadRequest("Informe a justificativa para o adicional ou desconto.");

        ProfessionalCompensationRule? rule = null;
        if (request.CompensationRuleId.HasValue)
        {
            rule = await db.ProfessionalCompensationRules.FirstOrDefaultAsync(
                x => x.Id == request.CompensationRuleId.Value &&
                    x.ProfessionalId == closing.ProfessionalId,
                cancellationToken);
            var expectedRuleType = request.Type == "Hours" ? "Hourly" : request.Type;
            if (rule is null || request.Type is "Additional" or "Deduction" ||
                rule.Type != expectedRuleType)
                return BadRequest("A regra selecionada não é compatível com este item.");

            var periodStart = new DateOnly(closing.Year, closing.Month, 1);
            var periodEnd = periodStart.AddMonths(1).AddDays(-1);
            if (rule.EffectiveFrom > periodEnd ||
                (rule.EffectiveTo.HasValue && rule.EffectiveTo.Value < periodStart))
                return BadRequest("A regra selecionada não estava vigente nesta competência.");
        }

        var unitAmount = rule?.Amount ?? request.UnitAmount;
        var amount = decimal.Round(
            request.Quantity * unitAmount,
            2,
            MidpointRounding.AwayFromZero);
        db.ProfessionalClosingLines.Add(new ProfessionalClosingLine
        {
            ClosingId = closing.Id,
            CompensationRuleId = rule?.Id,
            Type = request.Type,
            Description = request.Description.Trim(),
            Quantity = request.Quantity,
            UnitAmount = unitAmount,
            Amount = amount,
            Justification = Clean(request.Justification)
        });
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            RequestId = request.RequestId,
            ResourceType = "ProfessionalClosingLine",
            ResourceId = id
        });
        closing.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        var updated = await Load(id, cancellationToken);
        return Ok(Map(updated!));
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ProfessionalClosingResponse>> Approve(
        Guid id,
        CancellationToken cancellationToken)
    {
        var closing = await db.ProfessionalClosings
            .Include(x => x.Professional)
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (closing is null)
            return NotFound();
        if (closing.Status == "Approved")
            return Ok(Map(closing));
        if (closing.Status != "Draft")
            return Conflict("Este fechamento já foi aprovado.");

        var calculatedAmount = CalculateAmount(closing.Lines);
        if (calculatedAmount <= 0)
            return BadRequest("O valor calculado deve ser maior que zero para aprovar o fechamento.");

        closing.ApprovedAmount = calculatedAmount;
        closing.ApprovedAt = DateTimeOffset.UtcNow;
        closing.Status = "Approved";
        closing.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(Map(closing));
    }

    [HttpPost("{id:guid}/payments")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ProfessionalClosingResponse>> AddPayment(
        Guid id,
        ProfessionalPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            return BadRequest("A solicitação precisa de um identificador para evitar duplicidades.");
        var existingRequest = await db.IdempotencyRecords.FirstOrDefaultAsync(
            x => x.RequestId == request.RequestId,
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ResourceType != "ProfessionalPayment" || existingRequest.ResourceId != id)
                return Conflict("Este identificador já foi usado em outra operação.");
            var existingClosing = await Load(id, cancellationToken);
            return existingClosing is null
                ? NotFound()
                : Ok(Map(existingClosing));
        }

        if (request.PaidOn <= DateOnly.MinValue)
            return BadRequest("Informe uma data válida para o pagamento.");

        var closing = await db.ProfessionalClosings
            .Include(x => x.Professional)
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (closing is null)
            return NotFound();
        if (closing.Status != "Approved" || !closing.ApprovedAmount.HasValue)
            return Conflict("Aprove o fechamento antes de registrar pagamentos.");

        var pending = closing.ApprovedAmount.Value - closing.Payments.Sum(x => x.Amount);
        if (request.Amount > pending)
            return BadRequest("O pagamento não pode ser maior que o saldo pendente.");

        db.ProfessionalPayments.Add(new ProfessionalPayment
        {
            ClosingId = id,
            Amount = request.Amount,
            PaidOn = request.PaidOn,
            Notes = Clean(request.Notes)
        });
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            RequestId = request.RequestId,
            ResourceType = "ProfessionalPayment",
            ResourceId = id
        });
        closing.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        var updated = await Load(id, cancellationToken);
        return Ok(Map(updated!));
    }

    private async Task<ProfessionalClosing?> Load(Guid id, CancellationToken cancellationToken) =>
        await db.ProfessionalClosings.AsNoTracking()
            .Include(x => x.Professional)
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    private static ProfessionalClosingResponse Map(ProfessionalClosing closing)
    {
        var calculated = CalculateAmount(closing.Lines);
        var paid = closing.Payments.Sum(x => x.Amount);
        var approved = closing.ApprovedAmount;
        var pending = (approved ?? calculated) - paid;
        var status = closing.Status == "Approved" && pending <= 0 ? "Paid" : closing.Status;

        return new ProfessionalClosingResponse(
            closing.Id,
            closing.ProfessionalId,
            closing.Professional.Name,
            closing.Professional.ContractType,
            closing.Year,
            closing.Month,
            closing.ClosingDate,
            closing.DueDate,
            closing.PaymentDeadlineDescription,
            status,
            calculated,
            approved,
            paid,
            pending,
            closing.ApprovedAt,
            closing.Lines.OrderBy(x => x.CreatedAt)
                .Select(x => new ProfessionalClosingLineResponse(
                    x.Id, x.CompensationRuleId, x.Type, x.Description, x.Quantity,
                    x.UnitAmount, x.Amount, x.Justification))
                .ToList(),
            closing.Payments.OrderBy(x => x.PaidOn)
                .Select(x => new ProfessionalPaymentResponse(x.Id, x.Amount, x.PaidOn, x.Notes))
                .ToList());
    }

    private static decimal CalculateAmount(IEnumerable<ProfessionalClosingLine> lines) =>
        lines.Sum(x => x.Type == "Deduction" ? -x.Amount : x.Amount);

    private static (DateOnly? DueDate, string Description) GetDeadline(
        Professional professional,
        DateOnly deadlineMonth)
    {
        if (professional.PaymentDeadlineType == "FixedDay" && professional.PaymentDay.HasValue)
        {
            var day = Math.Min(
                professional.PaymentDay.Value,
                DateTime.DaysInMonth(deadlineMonth.Year, deadlineMonth.Month));
            var description = $"Até dia {professional.PaymentDay} " +
                OffsetDescription(professional.PaymentMonthOffset);
            return (new DateOnly(deadlineMonth.Year, deadlineMonth.Month, day), description);
        }

        if (professional.PaymentDeadlineType == "FifthBusinessDay")
        {
            var description = $"5º dia útil {OffsetDescription(professional.PaymentMonthOffset)}";
            return (
                BrazilianBusinessCalendar.FifthBusinessDay(deadlineMonth.Year, deadlineMonth.Month),
                description + " (feriados nacionais e bancários)");
        }

        return (null, "Prazo de pagamento não definido");
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string OffsetDescription(int offset) =>
        offset switch
        {
            0 => "do mês de fechamento",
            1 => "do mês seguinte",
            _ => "do segundo mês seguinte"
        };
}
