using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/expenses")]
[Authorize]
public class ExpensesController(FlowFinanceDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ExpenseResponse>>> GetAll(
        [FromQuery] Guid? companyId,
        [FromQuery] int? year,
        [FromQuery] int? month,
        CancellationToken cancellationToken)
    {
        if (!TryGetPeriod(year, month, out var start, out var end))
            return BadRequest("Informe um ano entre 2000 e 2100 e um mês entre 1 e 12.");

        var query = db.Expenses.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Supplier)
            .Include(x => x.Payments)
            .AsQueryable();

        if (companyId.HasValue)
            query = query.Where(x => x.CompanyId == companyId.Value);
        if (start.HasValue && end.HasValue)
            query = query.Where(x => x.Competence >= start.Value && x.Competence <= end.Value);

        var expenses = await query.OrderByDescending(x => x.Competence).ThenBy(x => x.Description)
            .ToListAsync(cancellationToken);
        return Ok(expenses.Select(Map).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ExpenseResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var expense = await LoadExpense(id, cancellationToken);
        return expense is null ? NotFound() : Ok(Map(expense));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ExpenseResponse>> Create(
        ExpenseRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            return BadRequest("A solicitação precisa de um identificador para evitar duplicidades.");
        var existingRequest = await db.IdempotencyRecords.FirstOrDefaultAsync(
            x => x.RequestId == request.RequestId,
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ResourceType != "Expense")
                return Conflict("Este identificador já foi usado em outra operação.");
            var existingExpense = await LoadExpense(existingRequest.ResourceId, cancellationToken);
            return existingExpense is null
                ? Conflict("A solicitação já foi processada, mas o lançamento não está disponível.")
                : Ok(Map(existingExpense));
        }

        if (!ValidDate(request.Competence) || !ValidDate(request.DueDate))
            return BadRequest("Informe datas válidas para competência e vencimento.");

        var companyExists = await db.Companies.AnyAsync(
            x => x.Id == request.CompanyId && x.Active, cancellationToken);
        if (!companyExists)
            return BadRequest("Selecione uma empresa ativa.");

        if (request.SupplierId.HasValue)
        {
            var supplierExists = await db.Suppliers.AnyAsync(
                x => x.Id == request.SupplierId.Value && x.Active, cancellationToken);
            if (!supplierExists)
                return BadRequest("Selecione um fornecedor ativo.");
        }

        var expense = new Expense
        {
            CompanyId = request.CompanyId,
            SupplierId = request.SupplierId,
            Description = request.Description.Trim(),
            Category = request.Category.Trim(),
            Competence = request.Competence,
            DueDate = request.DueDate,
            Amount = request.Amount,
            Notes = Clean(request.Notes)
        };
        db.Expenses.Add(expense);
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            RequestId = request.RequestId,
            ResourceType = "Expense",
            ResourceId = expense.Id
        });
        await db.SaveChangesAsync(cancellationToken);

        var created = await LoadExpense(expense.Id, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = expense.Id }, Map(created!));
    }

    [HttpPost("{id:guid}/payments")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ExpenseResponse>> AddPayment(
        Guid id,
        ExpensePaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            return BadRequest("A solicitação precisa de um identificador para evitar duplicidades.");
        var existingRequest = await db.IdempotencyRecords.FirstOrDefaultAsync(
            x => x.RequestId == request.RequestId,
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ResourceType != "ExpensePayment" || existingRequest.ResourceId != id)
                return Conflict("Este identificador já foi usado em outra operação.");
            var existingExpense = await LoadExpense(id, cancellationToken);
            return existingExpense is null
                ? NotFound()
                : Ok(Map(existingExpense));
        }

        if (!ValidDate(request.PaidOn))
            return BadRequest("Informe uma data válida para o pagamento.");

        var expense = await db.Expenses.Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (expense is null)
            return NotFound();

        var pending = expense.Amount - expense.Payments.Sum(x => x.Amount);
        if (request.Amount > pending)
            return BadRequest("O pagamento não pode ser maior que o saldo pendente.");

        var payment = new ExpensePayment
        {
            ExpenseId = id,
            Amount = request.Amount,
            PaidOn = request.PaidOn,
            Notes = Clean(request.Notes)
        };
        db.ExpensePayments.Add(payment);
        db.CashMovements.Add(new CashMovement
        {
            CompanyId = expense.CompanyId,
            Direction = CashMovementDirection.Outflow,
            SourceType = CashMovementSourceType.ExpensePayment,
            SourceId = payment.Id,
            Amount = payment.Amount,
            EffectiveDate = payment.PaidOn,
            Description = $"Pagamento: {expense.Description}"
        });
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            RequestId = request.RequestId,
            ResourceType = "ExpensePayment",
            ResourceId = id
        });
        await db.SaveChangesAsync(cancellationToken);

        var updated = await LoadExpense(id, cancellationToken);
        return Ok(Map(updated!));
    }

    private async Task<Expense?> LoadExpense(Guid id, CancellationToken cancellationToken) =>
        await db.Expenses.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Supplier)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    private static ExpenseResponse Map(Expense expense)
    {
        var paid = expense.Payments.Sum(x => x.Amount);
        var pending = expense.Amount - paid;
        var status = pending <= 0
            ? "Paga"
            : paid > 0
                ? "Parcialmente paga"
                : expense.DueDate < DateOnly.FromDateTime(DateTime.Now)
                    ? "Vencida"
                    : "Pendente";

        return new ExpenseResponse(
            expense.Id,
            expense.CompanyId,
            expense.Company.Name,
            expense.SupplierId,
            expense.Supplier?.Name,
            expense.Description,
            expense.Category,
            expense.Competence,
            expense.DueDate,
            expense.Amount,
            paid,
            pending,
            status,
            expense.Notes,
            expense.Payments.OrderBy(x => x.PaidOn)
                .Select(x => new ExpensePaymentResponse(x.Id, x.Amount, x.PaidOn, x.Notes)).ToList());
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
