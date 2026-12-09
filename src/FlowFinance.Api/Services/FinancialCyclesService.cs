using System.Text.Json;
using System.Text.Json.Serialization;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Domain.Calculations;
using FlowFinance.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Services;

public sealed class FinancialCyclesService(FlowFinanceDbContext db) : IFinancialCyclesService
{
    private static readonly JsonSerializerOptions FormulaJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<IReadOnlyList<FinancialCycleResponse>> GetAllAsync(
        DateOnly competence,
        Guid? companyId,
        CancellationToken cancellationToken)
    {
        var query = db.FinancialCycles.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Contract).ThenInclude(x => x.Client)
            .Include(x => x.ReceiptSchedule)
            .Include(x => x.Lines).ThenInclude(x => x.ContractLine)
            .Include(x => x.Revenue).ThenInclude(x => x!.Receipts)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Beneficiary)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Payments)
            .Include(x => x.PayingDistributions).ThenInclude(x => x.Beneficiary)
            .Include(x => x.PayingDistributions).ThenInclude(x => x.Payments)
            .Include(x => x.ExpenseAllocations).ThenInclude(x => x.Expense).ThenInclude(x => x.Payments)
            .Include(x => x.AuditEvents)
            .AsSplitQuery()
            .Where(x => x.Competence == competence);

        if (companyId.HasValue)
            query = query.Where(x => x.CompanyId == companyId.Value);

        var cycles = await query
            .OrderBy(x => x.ReceiptDate)
            .ThenBy(x => x.Contract.Client.Name)
            .ThenBy(x => x.Contract.Name)
            .ToListAsync(cancellationToken);

        var expenseTotals = await GetExpenseAllocationTotalsAsync(
            cycles.SelectMany(x => x.ExpenseAllocations).Select(x => x.ExpenseId).Distinct().ToArray(),
            cancellationToken);
        return cycles.Select(cycle => Map(cycle, expenseTotals)).ToList();
    }

    public async Task<FinancialCycleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var cycle = await LoadCycleAsync(id, cancellationToken);
        if (cycle is null)
            return null;
        var expenseTotals = await GetExpenseAllocationTotalsAsync(
            cycle.ExpenseAllocations.Select(x => x.ExpenseId).Distinct().ToArray(),
            cancellationToken);
        return Map(cycle, expenseTotals);
    }

    public async Task<FinancialCycleResponse?> UpdateLineInputAsync(
        Guid cycleId,
        Guid contractLineId,
        UpdateFinancialCycleLineInputRequest request,
        string actorDisplayName,
        CancellationToken cancellationToken)
    {
        var cycle = await db.FinancialCycles
            .Include(x => x.Company)
            .Include(x => x.Contract).ThenInclude(x => x.Client)
            .Include(x => x.Lines).ThenInclude(x => x.ContractLine)
            .Include(x => x.Revenue).ThenInclude(x => x!.Receipts)
            .FirstOrDefaultAsync(x => x.Id == cycleId, cancellationToken);
        if (cycle is null)
            return null;

        if (cycle.Status is not (FinancialCycleStatus.UnderReview or FinancialCycleStatus.Reopened))
            throw new InvalidOperationException("Somente ciclos em revisão ou reabertos podem ser ajustados.");

        var line = cycle.Lines.FirstOrDefault(x => x.ContractLineId == contractLineId);
        if (line is null)
            return null;

        var before = JsonSerializer.Serialize(new
        {
            line.ContractLineId,
            line.QuantityOrHours,
            line.UnitRate,
            line.GrossAmount,
            line.InputValuesJson
        });

        switch (line.AmountTypeSnapshot)
        {
            case ContractLineAmountType.Hours when request.Hours.HasValue && !request.Amount.HasValue:
                line.QuantityOrHours = request.Hours.Value;
                line.UnitRate = line.ContractLine.HourlyRate
                    ?? throw new InvalidOperationException("A linha não possui valor por hora cadastrado.");
                line.GrossAmount = decimal.Round(
                    line.QuantityOrHours * line.UnitRate,
                    2,
                    MidpointRounding.AwayFromZero);
                line.InputValuesJson = JsonSerializer.Serialize(new { hours = line.QuantityOrHours });
                break;
            case ContractLineAmountType.Variable when request.Amount.HasValue && !request.Hours.HasValue:
                line.QuantityOrHours = 1m;
                line.UnitRate = request.Amount.Value;
                line.GrossAmount = request.Amount.Value;
                line.InputValuesJson = JsonSerializer.Serialize(new { amount = request.Amount.Value });
                break;
            default:
                throw new ArgumentException("Informe somente horas para linhas por horas ou valor para linhas variáveis.");
        }

        if (cycle.Revenue?.Receipts.Count > 0)
            throw new InvalidOperationException("Não é possível alterar a receita após registrar recebimentos.");

        cycle.ExpectedGrossAmount = cycle.Lines.Sum(x => x.GrossAmount);
        cycle.UpdatedAt = DateTimeOffset.UtcNow;
        if (cycle.Lines.All(IsInputComplete))
        {
            if (cycle.Revenue is null)
            {
                var revenue = new Revenue
                {
                    CompanyId = cycle.CompanyId,
                    ClientId = cycle.Contract.ClientId,
                    FinancialCycleId = cycle.Id,
                    Description = $"Ciclo {cycle.Contract.Name} {cycle.Competence:yyyy-MM}",
                    Reference = cycle.Contract.Reference,
                    Competence = cycle.Competence,
                    ExpectedReceiptDate = cycle.ReceiptDate,
                    GrossAmount = cycle.ExpectedGrossAmount,
                    WithheldAmount = 0m
                };
                db.Revenues.Add(revenue);
                cycle.Revenue = revenue;
            }
            else
            {
                cycle.Revenue.GrossAmount = cycle.ExpectedGrossAmount;
            }
        }

        await RecalculateCyclesAsync([cycle.Id], cancellationToken);

        var after = JsonSerializer.Serialize(new
        {
            line.ContractLineId,
            line.QuantityOrHours,
            line.UnitRate,
            line.GrossAmount,
            line.InputValuesJson
        });
        db.CycleAuditEvents.Add(new CycleAuditEvent
        {
            FinancialCycleId = cycle.Id,
            ActorDisplayName = actorDisplayName,
            Action = "LineInputUpdated",
            Justification = request.Justification.Trim(),
            BeforeSnapshotJson = before,
            AfterSnapshotJson = after
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(cycle.Id, cancellationToken);
    }

    public async Task RecalculateLineCyclesAsync(
        Guid contractLineId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        CancellationToken cancellationToken)
    {
        var firstCompetence = new DateOnly(effectiveFrom.Year, effectiveFrom.Month, 1);
        var lastCompetence = effectiveTo.HasValue
            ? new DateOnly(effectiveTo.Value.Year, effectiveTo.Value.Month, 1)
            : DateOnly.MaxValue;
        var cycleIds = await db.FinancialCycles
            .Where(x =>
                x.Status != FinancialCycleStatus.Confirmed &&
                x.Status != FinancialCycleStatus.Completed &&
                x.Competence >= firstCompetence &&
                x.Competence <= lastCompetence &&
                x.Lines.Any(line => line.ContractLineId == contractLineId))
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);

        await RecalculateCyclesAsync(cycleIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<FinancialCycleResponse?> ConfirmAsync(
        Guid cycleId,
        string actorDisplayName,
        CycleActionRequest request,
        CancellationToken cancellationToken)
    {
        var cycle = await LoadTrackedCycleAsync(cycleId, cancellationToken);
        if (cycle is null)
            return null;
        if (cycle.Status is not (FinancialCycleStatus.UnderReview or FinancialCycleStatus.Reopened))
            throw new InvalidOperationException("Somente ciclos em revisão ou reabertos podem ser confirmados.");
        if (cycle.Lines.Any(x => !IsInputComplete(x)) || !IsCalculationComplete(cycle.RulesSnapshotJson))
            throw new InvalidOperationException("Resolva os dados e pendências de cálculo antes de confirmar.");

        var before = SerializeCycleState(cycle);
        cycle.Status = FinancialCycleStatus.Confirmed;
        cycle.UpdatedAt = DateTimeOffset.UtcNow;
        AddAudit(cycle, actorDisplayName, "Confirmed", request.Justification, before, SerializeCycleState(cycle));
        await db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(cycleId, cancellationToken);
    }

    public async Task<FinancialCycleResponse?> CompleteAsync(
        Guid cycleId,
        string actorDisplayName,
        CompleteFinancialCycleRequest request,
        CancellationToken cancellationToken)
    {
        var cycle = await LoadTrackedCycleAsync(cycleId, cancellationToken);
        if (cycle is null)
            return null;
        if (cycle.Status != FinancialCycleStatus.Confirmed)
            throw new InvalidOperationException("Somente um ciclo confirmado pode ser concluído.");
        if (!IsCalculationComplete(cycle.RulesSnapshotJson))
            throw new InvalidOperationException("O cálculo do ciclo possui pendências.");

        var requiredRevenue = cycle.Revenue is null
            ? 0m
            : cycle.Revenue.GrossAmount - cycle.Revenue.WithheldAmount;
        var receivedAmount = cycle.Revenue?.Receipts.Sum(x => x.Amount) ?? 0m;
        if (receivedAmount < requiredRevenue)
            throw new InvalidOperationException("O recebimento do ciclo ainda possui saldo pendente.");

        var unpaidDistributions = cycle.PayingDistributions
            .Where(x => x.Status != CycleDistributionStatus.Cancelled &&
                x.DistributionRule?.BaseType != DistributionBaseType.Remainder)
            .Any(x => (x.AdjustedAmount ?? x.ExpectedAmount ?? 0m) > x.Payments.Sum(p => p.Amount));
        if (unpaidDistributions)
            throw new InvalidOperationException("Há distribuições obrigatórias ainda não pagas.");

        var expenseTotals = await GetExpenseAllocationTotalsAsync(
            cycle.ExpenseAllocations.Select(x => x.ExpenseId).Distinct().ToArray(),
            cancellationToken);
        var unpaidExpenses = cycle.ExpenseAllocations.Any(allocation =>
        {
            var totalAllocated = expenseTotals.GetValueOrDefault(allocation.ExpenseId, allocation.AllocatedAmount);
            return allocation.AllocatedAmount > GetPaidExpenseAllocationAmount(allocation, totalAllocated);
        });
        if (unpaidExpenses)
            throw new InvalidOperationException("Há despesas rateadas ainda não pagas.");

        if (cycle.OwnerRemainder < 0m &&
            (!request.ConfirmDeficit || string.IsNullOrWhiteSpace(request.DeficitJustification)))
        {
            throw new InvalidOperationException("Confirme o déficit e informe a justificativa para concluir o ciclo.");
        }

        var before = SerializeCycleState(cycle);
        cycle.DeficitConfirmed = cycle.OwnerRemainder < 0m && request.ConfirmDeficit;
        cycle.DeficitJustification = cycle.DeficitConfirmed
            ? request.DeficitJustification!.Trim()
            : null;
        cycle.Status = FinancialCycleStatus.Completed;
        cycle.CompletedAt = DateTimeOffset.UtcNow;
        cycle.UpdatedAt = cycle.CompletedAt.Value;
        AddAudit(cycle, actorDisplayName, "Completed", request.Justification, before, SerializeCycleState(cycle));
        await db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(cycleId, cancellationToken);
    }

    public async Task<FinancialCycleResponse?> ReopenAsync(
        Guid cycleId,
        string actorDisplayName,
        CycleActionRequest request,
        CancellationToken cancellationToken)
    {
        var cycle = await LoadTrackedCycleAsync(cycleId, cancellationToken);
        if (cycle is null)
            return null;
        if (cycle.Status != FinancialCycleStatus.Completed)
            throw new InvalidOperationException("Somente ciclos concluídos podem ser reabertos.");

        var before = SerializeCycleState(cycle);
        cycle.Status = FinancialCycleStatus.Reopened;
        cycle.CompletedAt = null;
        cycle.ReopenedAt = DateTimeOffset.UtcNow;
        cycle.DeficitConfirmed = false;
        cycle.DeficitJustification = null;
        cycle.UpdatedAt = cycle.ReopenedAt.Value;
        AddAudit(cycle, actorDisplayName, "Reopened", request.Justification, before, SerializeCycleState(cycle));
        await db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(cycleId, cancellationToken);
    }

    public async Task<FinancialCycleResponse?> AdjustDistributionAsync(
        Guid cycleId,
        Guid distributionId,
        string actorDisplayName,
        AdjustCycleDistributionRequest request,
        CancellationToken cancellationToken)
    {
        var cycle = await LoadTrackedCycleAsync(cycleId, cancellationToken);
        if (cycle is null)
            return null;
        if (cycle.Status is not (FinancialCycleStatus.UnderReview or FinancialCycleStatus.Reopened))
            throw new InvalidOperationException("Reabra ou coloque o ciclo em revisão antes de ajustar distribuições.");
        if (!IsCalculationComplete(cycle.RulesSnapshotJson))
            throw new InvalidOperationException("Resolva as pendências de cálculo antes de ajustar distribuições.");

        var distribution = await db.CycleDistributions
            .Include(x => x.Payments)
            .Include(x => x.DistributionRule)
            .Include(x => x.SourceCycle).ThenInclude(x => x!.SourceDistributions)
                .ThenInclude(x => x.DistributionRule)
            .Include(x => x.SourceCycle).ThenInclude(x => x!.SourceDistributions)
                .ThenInclude(x => x.Payments)
            .FirstOrDefaultAsync(
                x => x.Id == distributionId &&
                    (x.SourceCycleId == cycleId || x.PayingCycleId == cycleId),
                cancellationToken);
        if (distribution is null)
            return null;
        if (distribution.Payments.Count > 0)
            throw new InvalidOperationException("Uma distribuição com pagamentos não pode ser ajustada.");
        if (distribution.SourceCycle.Status is FinancialCycleStatus.Confirmed or FinancialCycleStatus.Completed)
            throw new InvalidOperationException("Reabra o ciclo de origem antes de ajustar a distribuição.");
        if (request.AdjustedAmount < 0m &&
            distribution.DistributionRule?.BaseType != DistributionBaseType.Remainder)
        {
            throw new ArgumentException("Somente a sobra pode ter valor negativo.");
        }

        var before = JsonSerializer.Serialize(new
        {
            distribution.ExpectedAmount,
            distribution.AdjustedAmount,
            distribution.Status
        });
        var previousAmount = distribution.AdjustedAmount ?? distribution.ExpectedAmount ?? 0m;
        var changeToRemainder = previousAmount - request.AdjustedAmount;
        distribution.AdjustedAmount = request.AdjustedAmount;
        distribution.AdjustmentJustification = request.Justification.Trim();

        if (distribution.DistributionRule?.BaseType == DistributionBaseType.Remainder)
        {
            distribution.SourceCycle.OwnerRemainder += request.AdjustedAmount - previousAmount;
        }
        else if (distribution.FinancialCycleLineId.HasValue)
        {
            var remainderDistribution = distribution.SourceCycle.SourceDistributions.FirstOrDefault(x =>
                x.FinancialCycleLineId == distribution.FinancialCycleLineId &&
                x.DistributionRule?.BaseType == DistributionBaseType.Remainder &&
                x.Status != CycleDistributionStatus.Cancelled);
            if (remainderDistribution is not null)
            {
                if (remainderDistribution.Payments.Count > 0)
                    throw new InvalidOperationException("A sobra já possui pagamento e não pode ser ajustada automaticamente.");

                var previousRemainder = remainderDistribution.AdjustedAmount ??
                    remainderDistribution.ExpectedAmount ?? 0m;
                remainderDistribution.AdjustedAmount = previousRemainder + changeToRemainder;
                distribution.SourceCycle.OwnerRemainder += changeToRemainder;
                remainderDistribution.AdjustmentJustification =
                    $"Ajuste derivado: {request.Justification.Trim()}";
            }
        }

        var after = JsonSerializer.Serialize(new
        {
            distribution.ExpectedAmount,
            distribution.AdjustedAmount,
            distribution.Status
        });
        AddAudit(
            distribution.SourceCycle,
            actorDisplayName,
            "DistributionAdjusted",
            request.Justification,
            before,
            after);
        distribution.SourceCycle.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(cycleId, cancellationToken);
    }

    public async Task<FinancialCycleResponse?> AddDistributionPaymentAsync(
        Guid cycleId,
        Guid distributionId,
        string actorDisplayName,
        CycleDistributionPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            throw new ArgumentException("A solicitação precisa de um identificador para evitar duplicidades.");

        var existingRequest = await db.IdempotencyRecords.FirstOrDefaultAsync(
            x => x.RequestId == request.RequestId,
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ResourceType != "CycleDistributionPayment" ||
                existingRequest.ResourceId != distributionId)
            {
                throw new InvalidOperationException("Este identificador já foi usado em outra operação.");
            }

            return await GetByIdAsync(cycleId, cancellationToken);
        }

        if (request.PaidOn <= DateOnly.MinValue)
            throw new ArgumentException("Informe uma data válida para o pagamento.");

        var cycle = await LoadTrackedCycleAsync(cycleId, cancellationToken);
        if (cycle is null)
            return null;
        if (cycle.Status is not (FinancialCycleStatus.Confirmed or FinancialCycleStatus.Reopened))
            throw new InvalidOperationException("Confirme o ciclo antes de registrar pagamentos.");

        var distribution = cycle.PayingDistributions.FirstOrDefault(x => x.Id == distributionId);
        if (distribution is null)
            return null;
        if (distribution.Status == CycleDistributionStatus.Cancelled ||
            distribution.ConfigurationStatus != RuleConfigurationStatus.Configured)
        {
            throw new InvalidOperationException("A distribuição não está disponível para pagamento.");
        }

        var expected = distribution.AdjustedAmount ?? distribution.ExpectedAmount
            ?? throw new InvalidOperationException("A distribuição ainda não possui valor calculado.");
        var pending = expected - distribution.Payments.Sum(x => x.Amount);
        if (pending <= 0m || request.Amount > pending)
            throw new ArgumentException("O pagamento excede o saldo pendente da distribuição.");

        var payment = new CycleDistributionPayment
        {
            CycleDistributionId = distribution.Id,
            Amount = request.Amount,
            PaidOn = request.PaidOn,
            Notes = Clean(request.Notes)
        };
        db.CycleDistributionPayments.Add(payment);
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            RequestId = request.RequestId,
            ResourceType = "CycleDistributionPayment",
            ResourceId = distributionId
        });
        db.CashMovements.Add(new CashMovement
        {
            CompanyId = cycle.CompanyId,
            Direction = CashMovementDirection.Outflow,
            SourceType = CashMovementSourceType.CycleDistributionPayment,
            SourceId = payment.Id,
            Amount = payment.Amount,
            EffectiveDate = payment.PaidOn,
            Description = Truncate(
                $"{distribution.RuleNameSnapshot} - {distribution.Beneficiary.Name}",
                240)
        });

        var before = JsonSerializer.Serialize(new
        {
            distribution.Status,
            PaidAmount = distribution.Payments.Sum(x => x.Amount)
        });
        distribution.Payments.Add(payment);
        distribution.Status = distribution.Payments.Sum(x => x.Amount) >= expected
            ? CycleDistributionStatus.Paid
            : CycleDistributionStatus.PartiallyPaid;
        AddAudit(cycle, actorDisplayName, "DistributionPaymentRecorded", request.Notes, before,
            JsonSerializer.Serialize(new
            {
                distribution.Status,
                PaidAmount = distribution.Payments.Sum(x => x.Amount)
            }));

        await db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(cycleId, cancellationToken);
    }

    public async Task<FinancialCycleResponse?> AddExpenseAllocationAsync(
        Guid cycleId,
        string actorDisplayName,
        CreateCycleExpenseAllocationRequest request,
        CancellationToken cancellationToken)
    {
        var cycle = await LoadTrackedCycleAsync(cycleId, cancellationToken);
        if (cycle is null)
            return null;
        if (cycle.Status is not (FinancialCycleStatus.UnderReview or FinancialCycleStatus.Reopened))
            throw new InvalidOperationException("Somente ciclos em revisão ou reabertos podem receber rateios.");

        var expense = await db.Expenses.FirstOrDefaultAsync(x => x.Id == request.ExpenseId, cancellationToken);
        if (expense is null)
            throw new KeyNotFoundException("A despesa informada não existe.");
        if (expense.CompanyId != cycle.CompanyId || expense.Competence != cycle.Competence)
            throw new ArgumentException("A despesa deve pertencer à mesma empresa e competência do ciclo.");
        if (cycle.ExpenseAllocations.Any(x => x.ExpenseId == expense.Id))
            throw new InvalidOperationException("A despesa já possui um rateio neste ciclo.");
        if (!Enum.TryParse<CycleExpenseAllocationType>(request.AllocationType, out var allocationType))
            throw new ArgumentException("Tipo de rateio inválido.");

        var inputValue = request.InputValue ?? 0m;
        decimal allocatedAmount;
        switch (allocationType)
        {
            case CycleExpenseAllocationType.Direct:
                allocatedAmount = expense.Amount;
                inputValue = expense.Amount;
                break;
            case CycleExpenseAllocationType.Percentage when request.InputValue is > 0m and <= 100m:
                allocatedAmount = decimal.Round(expense.Amount * inputValue / 100m, 2, MidpointRounding.AwayFromZero);
                break;
            case CycleExpenseAllocationType.FixedAmount when request.InputValue is > 0m:
                allocatedAmount = inputValue;
                break;
            default:
                throw new ArgumentException("Informe um percentual entre 0 e 100 ou um valor fixo positivo.");
        }

        var alreadyAllocated = await db.CycleExpenseAllocations
            .Where(x => x.ExpenseId == expense.Id)
            .SumAsync(x => (decimal?)x.AllocatedAmount, cancellationToken) ?? 0m;
        if (allocatedAmount <= 0m || alreadyAllocated + allocatedAmount > expense.Amount)
            throw new ArgumentException("O rateio ultrapassa o valor ainda não alocado da despesa.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var before = SerializeCycleState(cycle);
        var allocation = new CycleExpenseAllocation
        {
            FinancialCycleId = cycle.Id,
            ExpenseId = expense.Id,
            AllocationType = allocationType,
            InputValue = inputValue,
            AllocatedAmount = allocatedAmount,
            RoundingAdjustment = allocationType == CycleExpenseAllocationType.Percentage
                ? allocatedAmount - decimal.Round(expense.Amount * inputValue / 100m, 4, MidpointRounding.AwayFromZero)
                : 0m,
            Justification = request.Justification.Trim()
        };
        db.CycleExpenseAllocations.Add(allocation);
        cycle.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await RecalculateCyclesAsync([cycle.Id], cancellationToken);
        AddAudit(cycle, actorDisplayName, "ExpenseAllocated", request.Justification, before, SerializeCycleState(cycle));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetByIdAsync(cycle.Id, cancellationToken);
    }

    public async Task<FinancialCycleResponse?> RemoveExpenseAllocationAsync(
        Guid cycleId,
        Guid allocationId,
        string actorDisplayName,
        CycleActionRequest request,
        CancellationToken cancellationToken)
    {
        var cycle = await LoadTrackedCycleAsync(cycleId, cancellationToken);
        if (cycle is null)
            return null;
        if (cycle.Status is not (FinancialCycleStatus.UnderReview or FinancialCycleStatus.Reopened))
            throw new InvalidOperationException("Somente ciclos em revisão ou reabertos podem alterar rateios.");
        var allocation = cycle.ExpenseAllocations.FirstOrDefault(x => x.Id == allocationId);
        if (allocation is null)
            return null;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var before = SerializeCycleState(cycle);
        db.CycleExpenseAllocations.Remove(allocation);
        cycle.ExpenseAllocations.Remove(allocation);
        cycle.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await RecalculateCyclesAsync([cycle.Id], cancellationToken);
        AddAudit(cycle, actorDisplayName, "ExpenseAllocationRemoved", request.Justification, before, SerializeCycleState(cycle));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetByIdAsync(cycle.Id, cancellationToken);
    }

    public async Task<FinancialCycleGenerationResponse> GenerateAsync(
        GenerateFinancialCyclesRequest request,
        CancellationToken cancellationToken)
    {
        var competence = new DateOnly(request.Year, request.Month, 1);
        var competenceEnd = competence.AddMonths(1).AddDays(-1);
        var contracts = await db.ClientContracts
            .Include(x => x.Company)
            .Include(x => x.Client)
            .Include(x => x.Lines)
            .Include(x => x.ReceiptSchedules)
            .Where(x =>
                x.Status == ContractStatus.Active &&
                (!request.ContractId.HasValue || x.Id == request.ContractId.Value) &&
                x.EffectiveFrom <= competenceEnd &&
                (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= competence))
            .OrderBy(x => x.CompanyId)
            .ThenBy(x => x.Client.Name)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken);

        foreach (var contract in contracts.Where(x => x.ReceiptSchedules.Count == 0))
        {
            var legacySchedule = new ContractReceiptSchedule
            {
                Id = contract.Id,
                ContractId = contract.Id,
                RuleType = contract.ReceiptRuleType,
                BusinessDayNumber = contract.ReceiptBusinessDayNumber,
                DayOfMonth = contract.ReceiptDayOfMonth,
                EffectiveFrom = contract.EffectiveFrom,
                EffectiveTo = contract.EffectiveTo
            };
            contract.ReceiptSchedules.Add(legacySchedule);
            db.ContractReceiptSchedules.Add(legacySchedule);
        }

        var companyIds = contracts.Select(x => x.CompanyId).Distinct().ToArray();
        var policies = await db.CompanyCashPolicies
            .Where(x => companyIds.Contains(x.CompanyId))
            .ToDictionaryAsync(x => x.CompanyId, cancellationToken);
        var initializedPolicyCount = 0;
        foreach (var companyId in companyIds)
        {
            if (policies.ContainsKey(companyId))
                continue;

            var policy = new CompanyCashPolicy { CompanyId = companyId };
            db.CompanyCashPolicies.Add(policy);
            policies.Add(companyId, policy);
            initializedPolicyCount++;
        }

        var existingCycles = await db.FinancialCycles
            .Where(x => x.Competence == competence)
            .Select(x => new { x.ContractId, x.ReceiptScheduleId })
            .ToListAsync(cancellationToken);
        var existingOccurrences = existingCycles
            .Where(x => x.ReceiptScheduleId.HasValue)
            .Select(x => (x.ContractId, x.ReceiptScheduleId!.Value))
            .ToHashSet();
        var createdCycles = new List<FinancialCycle>();
        var existingCount = 0;
        var skippedBeforeStartCount = 0;
        var skippedWithoutLinesCount = 0;

        foreach (var contract in contracts)
        {
            var lines = contract.Lines
                .Where(x =>
                    x.Active &&
                    x.EffectiveFrom <= competenceEnd &&
                    (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= competence))
                .OrderBy(x => x.EffectiveFrom)
                .ThenBy(x => x.Name)
                .ToList();

            foreach (var schedule in contract.ReceiptSchedules
                .Where(x => x.EffectiveFrom <= competenceEnd &&
                    (!request.ReceiptScheduleId.HasValue || x.Id == request.ReceiptScheduleId.Value) &&
                    (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= competence)))
            {
                if (existingOccurrences.Contains((contract.Id, schedule.Id)))
                {
                    existingCount++;
                    continue;
                }

                if (competence < policies[contract.CompanyId].CycleGenerationStartCompetence)
                {
                    skippedBeforeStartCount++;
                    continue;
                }

                if (lines.Count == 0)
                {
                    skippedWithoutLinesCount++;
                    continue;
                }

                var cycle = new FinancialCycle
                {
                    CompanyId = contract.CompanyId,
                    ContractId = contract.Id,
                    ReceiptScheduleId = schedule.Id,
                    ReceiptSchedule = schedule,
                    Competence = competence,
                    ReceiptDate = CalculateReceiptDate(schedule, competence),
                    Status = FinancialCycleStatus.UnderReview,
                    RulesSnapshotJson = "[]"
                };

                foreach (var line in lines)
                {
                    var fixedLine = line.AmountType == ContractLineAmountType.Fixed;
                    var amount = fixedLine ? line.FixedAmount!.Value : 0m;
                    cycle.Lines.Add(new FinancialCycleLine
                    {
                        ContractLineId = line.Id,
                        LineNameSnapshot = line.Name,
                        AmountTypeSnapshot = line.AmountType,
                        QuantityOrHours = fixedLine ? 1m : 0m,
                        UnitRate = line.FixedAmount ?? line.HourlyRate ?? 0m,
                        GrossAmount = amount,
                        InputValuesJson = fixedLine
                            ? JsonSerializer.Serialize(new { fixedAmount = amount })
                            : "{}",
                        CalculationSnapshotJson = "[]"
                    });
                }

                cycle.ExpectedGrossAmount = cycle.Lines.Sum(x => x.GrossAmount);
                var inputsComplete = lines.All(x => x.AmountType == ContractLineAmountType.Fixed);
                if (inputsComplete)
                {
                    cycle.Revenue = new Revenue
                    {
                        CompanyId = contract.CompanyId,
                        ClientId = contract.ClientId,
                        FinancialCycleId = cycle.Id,
                        Description = $"Ciclo {contract.Name} {competence:yyyy-MM}",
                        Reference = contract.Reference,
                        Competence = competence,
                        ExpectedReceiptDate = cycle.ReceiptDate,
                        GrossAmount = cycle.ExpectedGrossAmount,
                        WithheldAmount = 0m
                    };
                }

                db.FinancialCycles.Add(cycle);
                createdCycles.Add(cycle);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var createdIds = createdCycles.Select(x => x.Id).ToArray();
        await RecalculateCyclesAsync(createdIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var created = createdIds.Length == 0
            ? []
            : await db.FinancialCycles.AsNoTracking()
                .Include(x => x.Company)
                .Include(x => x.Contract).ThenInclude(x => x.Client)
                .Include(x => x.ReceiptSchedule)
                .Include(x => x.Lines).ThenInclude(x => x.ContractLine)
                .Include(x => x.Revenue).ThenInclude(x => x!.Receipts)
                .Include(x => x.SourceDistributions).ThenInclude(x => x.Beneficiary)
                .Include(x => x.SourceDistributions).ThenInclude(x => x.Payments)
                .Include(x => x.PayingDistributions).ThenInclude(x => x.Beneficiary)
                .Include(x => x.PayingDistributions).ThenInclude(x => x.Payments)
                .Include(x => x.ExpenseAllocations).ThenInclude(x => x.Expense).ThenInclude(x => x.Payments)
                .Include(x => x.AuditEvents)
                .AsSplitQuery()
                .Where(x => createdIds.Contains(x.Id))
                .OrderBy(x => x.ReceiptDate)
                .ThenBy(x => x.Contract.Client.Name)
                .ThenBy(x => x.Contract.Name)
                .ToListAsync(cancellationToken);

        return new FinancialCycleGenerationResponse(
            competence,
            createdCycles.Count,
            existingCount,
            skippedBeforeStartCount,
            skippedWithoutLinesCount,
            initializedPolicyCount,
            created.Select(cycle => Map(cycle)).ToList());
    }

    private async Task<FinancialCycle?> LoadCycleAsync(Guid id, CancellationToken cancellationToken) =>
        await db.FinancialCycles.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Contract).ThenInclude(x => x.Client)
            .Include(x => x.ReceiptSchedule)
            .Include(x => x.Lines).ThenInclude(x => x.ContractLine)
            .Include(x => x.Revenue).ThenInclude(x => x!.Receipts)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Beneficiary)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Payments)
            .Include(x => x.PayingDistributions).ThenInclude(x => x.Beneficiary)
            .Include(x => x.PayingDistributions).ThenInclude(x => x.Payments)
            .Include(x => x.ExpenseAllocations).ThenInclude(x => x.Expense).ThenInclude(x => x.Payments)
            .Include(x => x.AuditEvents)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    private static FinancialCycleResponse Map(
        FinancialCycle cycle,
        IReadOnlyDictionary<Guid, decimal>? expenseAllocationTotals = null)
    {
        var inputsComplete = cycle.Lines.All(IsInputComplete);
        var receivedAmount = cycle.Revenue?.Receipts.Sum(x => x.Amount) ?? 0m;
        var calculationComplete = IsCalculationComplete(cycle.RulesSnapshotJson);
        var lines = cycle.Lines
            .OrderBy(x => x.LineNameSnapshot)
            .Select(line =>
            {
                var complete = IsInputComplete(line);
                return new FinancialCycleLineResponse(
                    line.ContractLineId,
                    line.LineNameSnapshot,
                    line.AmountTypeSnapshot.ToString(),
                    complete ? line.QuantityOrHours : null,
                    complete ? line.UnitRate : null,
                    complete ? line.GrossAmount : null,
                    !complete);
            })
            .ToList();

        return new FinancialCycleResponse(
            cycle.Id,
            cycle.CompanyId,
            cycle.Company.Name,
            cycle.Contract.ClientId,
            cycle.Contract.Client.Name,
            cycle.ContractId,
            cycle.Contract.Name,
            cycle.ReceiptScheduleId,
            OccurrenceLabel(cycle.ReceiptSchedule),
            cycle.Competence,
            cycle.ReceiptDate,
            cycle.Status.ToString(),
            inputsComplete ? cycle.ExpectedGrossAmount : null,
            receivedAmount,
            cycle.Revenue?.Id,
            cycle.Revenue is null
                ? null
                : Math.Max(0m, cycle.Revenue.GrossAmount - cycle.Revenue.WithheldAmount - receivedAmount),
            cycle.Revenue?.Receipts.OrderBy(x => x.ReceivedOn)
                .Select(x => new FinancialCycleReceiptResponse(x.Id, x.Amount, x.ReceivedOn, x.Notes))
                .ToList() ?? [],
            calculationComplete ? cycle.OwnerRemainder : null,
            calculationComplete,
            GetPendingItems(cycle),
            lines,
            cycle.SourceDistributions
                .Concat(cycle.PayingDistributions)
                .DistinctBy(x => x.Id)
                .OrderBy(x => x.PaymentDueDate)
                .ThenBy(x => x.Beneficiary.Name)
                .Select(x => MapDistribution(x, cycle.Id))
                .ToList(),
            cycle.ExpenseAllocations.OrderBy(x => x.Expense.DueDate)
                .Select(x =>
                {
                    var totalAllocated = expenseAllocationTotals?.GetValueOrDefault(x.ExpenseId, x.AllocatedAmount)
                        ?? x.AllocatedAmount;
                    var paidAmount = GetPaidExpenseAllocationAmount(x, totalAllocated);
                    return new CycleExpenseAllocationResponse(
                        x.Id,
                        x.ExpenseId,
                        x.Expense.Description,
                        x.Expense.Amount,
                        paidAmount,
                        x.AllocatedAmount,
                        Math.Max(0m, x.AllocatedAmount - paidAmount),
                        x.AllocationType.ToString(),
                        x.InputValue,
                        x.Expense.DueDate,
                        x.Justification);
                })
                .ToList(),
            cycle.AuditEvents.OrderByDescending(x => x.CreatedAt)
                .Select(x => new CycleAuditEventResponse(
                    x.Id,
                    x.ActorDisplayName,
                    x.Action,
                    x.Justification,
                    x.BeforeSnapshotJson,
                    x.AfterSnapshotJson,
                    x.CreatedAt))
                .ToList());
    }

    private async Task RecalculateCyclesAsync(
        IReadOnlyCollection<Guid> sourceCycleIds,
        CancellationToken cancellationToken)
    {
        if (sourceCycleIds.Count == 0)
            return;

        var sources = await db.FinancialCycles
            .Include(x => x.Contract)
            .Include(x => x.Lines).ThenInclude(x => x.ContractLine)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Payments)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Beneficiary)
            .Include(x => x.ExpenseAllocations)
            .Where(x => sourceCycleIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        foreach (var group in sources.GroupBy(x => new { x.CompanyId, x.Competence }))
        {
            var peers = await db.FinancialCycles
                .Include(x => x.Contract)
                .Where(x => x.CompanyId == group.Key.CompanyId && x.Competence == group.Key.Competence)
                .ToListAsync(cancellationToken);
            var cyclesByContract = peers
                .GroupBy(x => x.ContractId)
                .ToDictionary(
                    x => x.Key,
                    x => x.OrderBy(cycle => cycle.ReceiptDate).First());
            var lineIds = group.SelectMany(x => x.Lines).Select(x => x.ContractLineId).Distinct().ToArray();
            var ruleLines = await db.DistributionRules
                .Include(x => x.Beneficiary)
                .Where(x => lineIds.Contains(x.ContractLineId))
                .ToListAsync(cancellationToken);
            var rulesByLine = ruleLines
                .GroupBy(x => x.ContractLineId)
                .ToDictionary(x => x.Key, x => x.ToList());

            foreach (var source in group)
                RecalculateCycle(source, cyclesByContract, rulesByLine);
        }
    }

    private void RecalculateCycle(
        FinancialCycle cycle,
        IReadOnlyDictionary<Guid, FinancialCycle> cyclesByContract,
        IReadOnlyDictionary<Guid, List<DistributionRule>> rulesByLine)
    {
        if (cycle.Status is FinancialCycleStatus.Confirmed or FinancialCycleStatus.Completed)
            return;

        if (cycle.SourceDistributions.Any(x => x.Payments.Count > 0))
            throw new InvalidOperationException("Um ciclo com pagamentos registrados não pode ter o cálculo substituído.");

        foreach (var oldDistribution in cycle.SourceDistributions)
            oldDistribution.Status = CycleDistributionStatus.Cancelled;

        var pendingItems = new List<string>();
        var ruleSnapshots = new List<object>();
        var ownerRemainder = 0m;

        foreach (var line in cycle.Lines)
        {
            if (!IsInputComplete(line))
            {
                pendingItems.Add($"Informe os dados da linha “{line.LineNameSnapshot}”.");
                continue;
            }

            var rules = rulesByLine.TryGetValue(line.ContractLineId, out var configuredRules)
                ? configuredRules
                    .Where(x => x.EffectiveFrom <= cycle.Competence.AddMonths(1).AddDays(-1) &&
                        (!x.EffectiveTo.HasValue || x.EffectiveTo.Value >= cycle.Competence))
                    .Where(x => x.ConfigurationStatus != RuleConfigurationStatus.Disabled)
                    .OrderBy(x => x.CalculationOrder)
                    .ToList()
                : [];

            if (rules.Count == 0)
            {
                pendingItems.Add($"A linha “{line.LineNameSnapshot}” não possui regras de distribuição vigentes.");
                continue;
            }

            var linePendingReasons = new List<string>();
            if (rules.Any(x => x.ConfigurationStatus == RuleConfigurationStatus.Pending))
                linePendingReasons.Add($"A linha “{line.LineNameSnapshot}” possui uma regra pendente.");
            if (rules.Count(x => x.BaseType == DistributionBaseType.Remainder) != 1)
                linePendingReasons.Add($"A linha “{line.LineNameSnapshot}” precisa de uma única regra de sobra.");
            if (rules.Any(x => x.BaseType == DistributionBaseType.Remainder &&
                x.Beneficiary.Type != BeneficiaryType.Owner))
                linePendingReasons.Add($"A sobra da linha “{line.LineNameSnapshot}” deve pertencer a um beneficiário do tipo sócio.");

            if (linePendingReasons.Count > 0)
            {
                pendingItems.AddRange(linePendingReasons);
                ruleSnapshots.AddRange(rules.Select(ToRuleSnapshot));
                continue;
            }

            try
            {
                var calculationRules = rules.Select(rule =>
                {
                    if (rule.ConfigurationStatus != RuleConfigurationStatus.Configured || rule.FormulaJson is null)
                        throw new DistributionFormulaValidationException(
                            $"A regra “{rule.Name}” não possui uma fórmula ativa.");

                    var formula = JsonSerializer.Deserialize<DistributionExpression>(
                        rule.FormulaJson,
                        FormulaJsonOptions) ?? throw new JsonException($"A fórmula “{rule.Name}” está vazia.");
                    var parameters = JsonSerializer.Deserialize<Dictionary<string, decimal>>(rule.ParametersJson)
                        ?? throw new JsonException($"Os parâmetros da regra “{rule.Name}” estão vazios.");

                    return new DistributionRuleCalculation(
                        rule.Id.ToString("N"),
                        rule.CalculationOrder,
                        rule.BeneficiaryId.ToString("N"),
                        ResultBaseName(rule.Id),
                        formula,
                        rule.OnlyWhenGrossIsPositive,
                        rule.BaseType == DistributionBaseType.TaxPercentOfGross,
                        parameters);
                }).ToList();

                var baseValues = new Dictionary<string, decimal>
                {
                    ["line.gross"] = line.GrossAmount,
                    ["line.hours"] = line.AmountTypeSnapshot == ContractLineAmountType.Hours
                        ? line.QuantityOrHours
                        : 0m,
                    ["line.billingHourlyRate"] = line.AmountTypeSnapshot == ContractLineAmountType.Hours
                        ? line.UnitRate
                        : 0m
                };
                var results = DistributionFormulaEngine.Calculate(calculationRules, baseValues);
                var rulesById = rules.ToDictionary(x => x.Id);
                var lineSnapshots = new List<object>();
                var calculatedDistributions = new List<CycleDistribution>();
                var lineOwnerRemainder = 0m;
                var taxTotal = 0m;

                foreach (var result in results)
                {
                    var rule = rulesById[Guid.ParseExact(result.RuleId, "N")];
                    if (rule.BaseType == DistributionBaseType.TaxPercentOfGross)
                    {
                        taxTotal += result.Amount;
                        if (result.Amount < 0m || taxTotal > line.GrossAmount)
                            throw new ArgumentException($"O imposto da linha “{line.LineNameSnapshot}” está fora dos limites permitidos.");
                    }
                    else if (rule.BaseType != DistributionBaseType.Remainder && result.Amount < 0m)
                    {
                        throw new ArgumentException($"A regra “{rule.Name}” produziu uma distribuição negativa.");
                    }

                    var payingContractId = rule.PayingContractId ?? cycle.ContractId;
                    if (!cyclesByContract.TryGetValue(payingContractId, out var payingCycle) ||
                        payingCycle.Status == FinancialCycleStatus.Completed)
                    {
                        pendingItems.Add($"Não há ciclo pagador disponível para a regra “{rule.Name}”.");
                        continue;
                    }

                    if (rule.BaseType == DistributionBaseType.Remainder)
                        lineOwnerRemainder += result.Amount;

                    var distribution = new CycleDistribution
                    {
                        SourceCycleId = cycle.Id,
                        PayingCycleId = payingCycle.Id,
                        FinancialCycleLineId = line.Id,
                        DistributionRuleId = rule.Id,
                        BeneficiaryId = rule.BeneficiaryId,
                        RuleNameSnapshot = rule.Name,
                        ConfigurationStatus = RuleConfigurationStatus.Configured,
                        FormulaSnapshotJson = rule.FormulaJson,
                        BaseValuesSnapshotJson = JsonSerializer.Serialize(result.BaseValues, FormulaJsonOptions),
                        ExpectedAmount = result.Amount,
                        PaymentDueDate = CalculatePaymentDate(rule, payingCycle.ReceiptDate),
                        Status = CycleDistributionStatus.Pending
                    };
                    calculatedDistributions.Add(distribution);
                    lineSnapshots.Add(new
                    {
                        ruleId = rule.Id,
                        ruleName = rule.Name,
                        rule.BaseType,
                        result.Amount,
                        result.Formula,
                        result.BaseValues
                    });
                    ruleSnapshots.Add(ToRuleSnapshot(rule));
                }

                line.CalculationSnapshotJson = JsonSerializer.Serialize(lineSnapshots, FormulaJsonOptions);
                db.CycleDistributions.AddRange(calculatedDistributions);
                ownerRemainder += lineOwnerRemainder;
            }
            catch (Exception exception) when (
                exception is ArgumentException or JsonException or OverflowException)
            {
                pendingItems.Add($"Falha no cálculo da linha “{line.LineNameSnapshot}”: {exception.Message}");
            }
        }

        var complete = pendingItems.Count == 0;
        var allocatedExpenses = cycle.ExpenseAllocations.Sum(x => x.AllocatedAmount);
        ownerRemainder -= allocatedExpenses;
        cycle.OwnerRemainder = complete ? ownerRemainder : 0m;
        cycle.RulesSnapshotJson = JsonSerializer.Serialize(new
        {
            calculationComplete = complete,
            pendingItems,
            allocatedExpenses,
            rules = ruleSnapshots
        }, FormulaJsonOptions);
        cycle.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public async Task<FinancialCycleResponse> PreviewDraftAsync(
        FinancialClosingDraftRequest request,
        string actorDisplayName,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            return await BuildDraftAsync(request, actorDisplayName, cancellationToken);
        }
        finally
        {
            await transaction.RollbackAsync(cancellationToken);
        }
    }

    public async Task<int> RemoveEmptyDraftsAsync(DateOnly competence, CancellationToken cancellationToken)
    {
        var ids = await db.FinancialCycles
            .Where(x => x.Competence == competence && x.Status == FinancialCycleStatus.UnderReview &&
                (x.Revenue == null || !x.Revenue.Receipts.Any()) &&
                !x.SourceDistributions.Any(d => d.Payments.Any()) &&
                !x.PayingDistributions.Any(d => d.Payments.Any()))
            .Select(x => x.Id).ToArrayAsync(cancellationToken);
        if (ids.Length == 0) return 0;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.CycleDistributions.Where(x => ids.Contains(x.SourceCycleId) || ids.Contains(x.PayingCycleId)).ExecuteDeleteAsync(cancellationToken);
        await db.CycleExpenseAllocations.Where(x => ids.Contains(x.FinancialCycleId)).ExecuteDeleteAsync(cancellationToken);
        await db.CycleAuditEvents.Where(x => ids.Contains(x.FinancialCycleId)).ExecuteDeleteAsync(cancellationToken);
        await db.FinancialCycleLines.Where(x => ids.Contains(x.FinancialCycleId)).ExecuteDeleteAsync(cancellationToken);
        await db.Revenues.Where(x => x.FinancialCycleId.HasValue && ids.Contains(x.FinancialCycleId.Value)).ExecuteDeleteAsync(cancellationToken);
        await db.FinancialCycles.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ids.Length;
    }

    public async Task<FinancialCycleResponse> ApproveDraftAsync(
        FinancialClosingDraftRequest request,
        string actorDisplayName,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await BuildDraftAsync(request, actorDisplayName, cancellationToken);
        var tracked = await LoadTrackedCycleAsync(result.Id, cancellationToken)
            ?? throw new InvalidOperationException("Fechamento não encontrado.");
        AddAudit(tracked, actorDisplayName, "ApprovedAndRecorded", request.Notes, null, SerializeCycleState(tracked));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetByIdAsync(result.Id, cancellationToken) ?? result;
    }

    private async Task<FinancialCycleResponse> BuildDraftAsync(
        FinancialClosingDraftRequest request,
        string actorDisplayName,
        CancellationToken cancellationToken)
    {
        var generated = await GenerateAsync(new GenerateFinancialCyclesRequest
        {
            Year = request.Year,
            Month = request.Month,
            ContractId = request.ContractId,
            ReceiptScheduleId = request.ReceiptScheduleId
        }, cancellationToken);
        if (generated.CreatedCycles.Count != 1)
            throw new InvalidOperationException("Este recebimento já possui fechamento ou não está disponível nesta competência.");

        var cycle = generated.CreatedCycles.Single();
        foreach (var input in request.LineInputs)
        {
            cycle = await UpdateLineInputAsync(cycle.Id, input.ContractLineId,
                new UpdateFinancialCycleLineInputRequest
                {
                    Hours = input.Hours,
                    Amount = input.Amount,
                    Justification = "Informado durante a preparação do fechamento."
                }, actorDisplayName, cancellationToken)
                ?? throw new InvalidOperationException("Não foi possível calcular a linha do contrato.");
        }

        var competence = new DateOnly(request.Year, request.Month, 1);
        var automaticExpenses = await db.Expenses
            .Where(x => x.CompanyId == cycle.CompanyId && x.Competence == competence &&
                !db.CycleExpenseAllocations.Any(a => a.ExpenseId == x.Id))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        foreach (var expenseId in automaticExpenses)
        {
            cycle = await AddExpenseAllocationAsync(cycle.Id, actorDisplayName,
                new CreateCycleExpenseAllocationRequest
                {
                    ExpenseId = expenseId,
                    AllocationType = CycleExpenseAllocationType.Direct.ToString(),
                    Justification = "Despesa da competência vinculada automaticamente."
                }, cancellationToken) ?? throw new InvalidOperationException("Não foi possível incluir uma despesa da competência.");
        }

        if (!cycle.CalculationComplete || cycle.RevenueId is null || cycle.ExpectedGrossAmount is null)
            throw new InvalidOperationException("Preencha os dados obrigatórios do contrato antes de continuar.");
        if (request.ReceivedAmount > cycle.ExpectedGrossAmount.Value)
            throw new ArgumentException("O valor recebido não pode ser maior que o valor previsto.");

        var receipt = new RevenueReceipt
        {
            RevenueId = cycle.RevenueId.Value,
            Amount = request.ReceivedAmount,
            ReceivedOn = request.ReceivedOn,
            Notes = Clean(request.Notes)
        };
        db.RevenueReceipts.Add(receipt);
        db.CashMovements.Add(new CashMovement
        {
            CompanyId = cycle.CompanyId,
            Direction = CashMovementDirection.Inflow,
            SourceType = CashMovementSourceType.RevenueReceipt,
            SourceId = receipt.Id,
            Amount = receipt.Amount,
            EffectiveDate = receipt.ReceivedOn,
            Description = $"Recebimento: {cycle.ClientName}"
        });
        await db.SaveChangesAsync(cancellationToken);

        cycle = await ConfirmAsync(cycle.Id, actorDisplayName,
            new CycleActionRequest { Justification = "Fechamento conferido pelo administrador." },
            cancellationToken) ?? throw new InvalidOperationException("Não foi possível confirmar o fechamento.");

        foreach (var payment in request.Payments.Where(x => x.Amount > 0m))
        {
            var distribution = cycle.Distributions.SingleOrDefault(x =>
                x.BeneficiaryId == payment.BeneficiaryId && x.RuleName == payment.RuleName)
                ?? throw new ArgumentException($"O pagamento de {payment.RuleName} não pertence a este fechamento.");
            cycle = await AddDistributionPaymentAsync(cycle.Id, distribution.Id, actorDisplayName,
                new CycleDistributionPaymentRequest
                {
                    RequestId = Guid.NewGuid(),
                    Amount = payment.Amount,
                    PaidOn = payment.PaidOn,
                    Notes = "Registrado na aprovação do fechamento."
                }, cancellationToken) ?? throw new InvalidOperationException("Não foi possível registrar o pagamento.");
        }

        return cycle;
    }

    private static object ToRuleSnapshot(DistributionRule rule) => new
    {
        rule.Id,
        rule.Name,
        rule.BaseType,
        rule.ConfigurationStatus,
        rule.FormulaJson,
        rule.ParametersJson,
        rule.OnlyWhenGrossIsPositive,
        rule.CalculationOrder,
        rule.PayingContractId,
        rule.PaymentDateType,
        rule.PaymentDayOfMonth,
        rule.EffectiveFrom,
        rule.EffectiveTo
    };

    private static CycleDistributionResponse MapDistribution(CycleDistribution distribution, Guid currentCycleId)
    {
        var paid = distribution.Payments.Sum(x => x.Amount);
        var expected = distribution.AdjustedAmount ?? distribution.ExpectedAmount;
        decimal? pending = expected.HasValue
            ? Math.Max(0m, expected.Value - paid)
            : null;

        return new CycleDistributionResponse(
            distribution.Id,
            distribution.SourceCycleId,
            distribution.PayingCycleId,
            distribution.BeneficiaryId,
            distribution.Beneficiary.Name,
            distribution.RuleNameSnapshot,
            expected,
            paid,
            pending,
            distribution.PaymentDueDate,
            distribution.Status.ToString(),
            distribution.SourceCycleId == currentCycleId,
            distribution.FormulaSnapshotJson,
            distribution.BaseValuesSnapshotJson,
            distribution.Payments.OrderBy(x => x.PaidOn)
                .Select(x => new CycleDistributionPaymentResponse(x.Id, x.Amount, x.PaidOn, x.Notes))
                .ToList());
    }

    private static bool IsCalculationComplete(string snapshotJson)
    {
        using var snapshot = JsonDocument.Parse(snapshotJson);
        return snapshot.RootElement.ValueKind == JsonValueKind.Object &&
            snapshot.RootElement.TryGetProperty("calculationComplete", out var value) &&
            value.ValueKind == JsonValueKind.True;
    }

    private static IReadOnlyList<string> GetPendingItems(FinancialCycle cycle)
    {
        var pending = new List<string>();
        pending.AddRange(cycle.Lines
            .Where(x => !IsInputComplete(x))
            .Select(x => $"Informe os dados da linha “{x.LineNameSnapshot}”."));
        using var snapshot = JsonDocument.Parse(cycle.RulesSnapshotJson);
        if (snapshot.RootElement.ValueKind == JsonValueKind.Object &&
            snapshot.RootElement.TryGetProperty("pendingItems", out var values) &&
            values.ValueKind == JsonValueKind.Array)
        {
            pending.AddRange(values.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString()!)
                .Where(x => !string.IsNullOrWhiteSpace(x)));
        }

        return pending.Distinct(StringComparer.Ordinal).ToList();
    }

    private static string ResultBaseName(Guid id) => $"distribution.{id:N}";

    private async Task<FinancialCycle?> LoadTrackedCycleAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.FinancialCycles
            .Include(x => x.Company)
            .Include(x => x.Contract).ThenInclude(x => x.Client)
            .Include(x => x.ReceiptSchedule)
            .Include(x => x.Lines).ThenInclude(x => x.ContractLine)
            .Include(x => x.Revenue).ThenInclude(x => x!.Receipts)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Beneficiary)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.Payments)
            .Include(x => x.SourceDistributions).ThenInclude(x => x.DistributionRule)
            .Include(x => x.PayingDistributions).ThenInclude(x => x.Beneficiary)
            .Include(x => x.PayingDistributions).ThenInclude(x => x.Payments)
            .Include(x => x.PayingDistributions).ThenInclude(x => x.DistributionRule)
            .Include(x => x.ExpenseAllocations).ThenInclude(x => x.Expense).ThenInclude(x => x.Payments)
            .Include(x => x.AuditEvents)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    private static string SerializeCycleState(FinancialCycle cycle) =>
        JsonSerializer.Serialize(new
        {
            cycle.Status,
            cycle.ExpectedGrossAmount,
            cycle.OwnerRemainder,
            cycle.DeficitConfirmed,
            cycle.DeficitJustification,
            cycle.RulesSnapshotJson
        }, FormulaJsonOptions);

    private void AddAudit(
        FinancialCycle cycle,
        string actorDisplayName,
        string action,
        string? justification,
        string? before,
        string? after)
    {
        db.CycleAuditEvents.Add(new CycleAuditEvent
        {
            FinancialCycleId = cycle.Id,
            ActorDisplayName = Truncate(actorDisplayName.Trim(), 160),
            Action = action,
            Justification = string.IsNullOrWhiteSpace(justification)
                ? null
                : Truncate(justification.Trim(), 1000),
            BeforeSnapshotJson = before,
            AfterSnapshotJson = after
        });
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateOnly CalculatePaymentDate(DistributionRule rule, DateOnly cycleReceiptDate)
    {
        if (rule.PaymentDateType == DistributionPaymentDateType.CycleReceiptDate)
            return cycleReceiptDate;
        if (rule.PaymentDateType != DistributionPaymentDateType.FixedDayOfMonth ||
            !rule.PaymentDayOfMonth.HasValue)
        {
            throw new InvalidOperationException("Data de pagamento da regra está incompleta.");
        }

        return new DateOnly(
            cycleReceiptDate.Year,
            cycleReceiptDate.Month,
            Math.Min(rule.PaymentDayOfMonth.Value, DateTime.DaysInMonth(
                cycleReceiptDate.Year,
                cycleReceiptDate.Month)));
    }

    private static bool IsInputComplete(FinancialCycleLine line)
    {
        if (line.AmountTypeSnapshot == ContractLineAmountType.Fixed)
            return true;

        using var document = JsonDocument.Parse(line.InputValuesJson);
        var requiredProperty = line.AmountTypeSnapshot == ContractLineAmountType.Hours ? "hours" : "amount";
        return document.RootElement.TryGetProperty(requiredProperty, out var value) &&
            value.ValueKind == JsonValueKind.Number &&
            value.TryGetDecimal(out var amount) &&
            amount >= 0m;
    }

    private async Task<Dictionary<Guid, decimal>> GetExpenseAllocationTotalsAsync(
        Guid[] expenseIds,
        CancellationToken cancellationToken)
    {
        if (expenseIds.Length == 0)
            return [];

        return await db.CycleExpenseAllocations
            .Where(x => expenseIds.Contains(x.ExpenseId))
            .GroupBy(x => x.ExpenseId)
            .Select(group => new { ExpenseId = group.Key, Total = group.Sum(x => x.AllocatedAmount) })
            .ToDictionaryAsync(x => x.ExpenseId, x => x.Total, cancellationToken);
    }

    private static decimal GetPaidExpenseAllocationAmount(
        CycleExpenseAllocation allocation,
        decimal totalAllocated)
    {
        if (totalAllocated <= 0m)
            return 0m;

        var paidAmount = Math.Min(
            allocation.Expense.Payments.Sum(payment => payment.Amount),
            totalAllocated);
        var allocatedPaid = decimal.Round(
            paidAmount * allocation.AllocatedAmount / totalAllocated,
            2,
            MidpointRounding.AwayFromZero);
        return Math.Clamp(allocatedPaid, 0m, allocation.AllocatedAmount);
    }

    private static DateOnly CalculateReceiptDate(ContractReceiptSchedule schedule, DateOnly competence) =>
        schedule.RuleType switch
        {
            ContractReceiptRuleType.NthBusinessDay =>
                BrazilianBusinessCalendar.NthBusinessDay(
                    competence.Year,
                    competence.Month,
                    schedule.BusinessDayNumber!.Value),
            ContractReceiptRuleType.FixedDayOfMonth =>
                new DateOnly(
                    competence.Year,
                    competence.Month,
                    Math.Min(
                        schedule.DayOfMonth!.Value,
                        DateTime.DaysInMonth(competence.Year, competence.Month))),
            ContractReceiptRuleType.LastDayOfMonth =>
                new DateOnly(
                    competence.Year,
                    competence.Month,
                    DateTime.DaysInMonth(competence.Year, competence.Month)),
            _ => throw new InvalidOperationException("Regra de recebimento não suportada.")
        };

    private static string OccurrenceLabel(ContractReceiptSchedule? schedule) =>
        schedule?.RuleType switch
        {
            ContractReceiptRuleType.NthBusinessDay => $"{schedule.BusinessDayNumber}º dia útil",
            ContractReceiptRuleType.FixedDayOfMonth => $"Dia {schedule.DayOfMonth}",
            ContractReceiptRuleType.LastDayOfMonth => "Último dia do mês",
            _ => "Recebimento legado"
        };
}
