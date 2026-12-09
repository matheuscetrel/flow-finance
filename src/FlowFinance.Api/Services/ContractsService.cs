using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Services;

public sealed class ContractsService(FlowFinanceDbContext db) : IContractsService
{
    public async Task<IReadOnlyList<ClientContractResponse>> GetAllAsync(
        Guid? companyId,
        CancellationToken cancellationToken)
    {
        var query = db.ClientContracts.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Client)
            .Include(x => x.Lines)
            .Include(x => x.ReceiptSchedules)
            .AsQueryable();

        if (companyId.HasValue)
            query = query.Where(x => x.CompanyId == companyId.Value);

        var contracts = await query.AsSplitQuery().OrderBy(x => x.Client.Name).ThenBy(x => x.Name)
            .ToListAsync(cancellationToken);
        return contracts.Select(Map).ToList();
    }

    public async Task<ClientContractResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var contract = await LoadContractAsync(id, cancellationToken);
        return contract is null ? null : Map(contract);
    }

    public async Task<ClientContractResponse> CreateAsync(
        CreateClientContractRequest request,
        CancellationToken cancellationToken)
    {
        ValidateContractDates(request.EffectiveFrom, request.EffectiveTo);
        var status = ParseEnum<ContractStatus>(request.Status, nameof(request.Status));
        var receiptRuleType = ParseEnum<ContractReceiptRuleType>(request.ReceiptRuleType, nameof(request.ReceiptRuleType));
        ValidateReceiptRule(
            receiptRuleType,
            request.ReceiptBusinessDayNumber,
            request.ReceiptDayOfMonth);

        var company = await db.Companies.FirstOrDefaultAsync(
            x => x.Id == request.CompanyId && x.Active,
            cancellationToken);
        if (company is null)
            throw new ArgumentException("Selecione uma empresa ativa.", nameof(request.CompanyId));

        var client = await db.Clients.FirstOrDefaultAsync(
            x => x.Id == request.ClientId && x.Active,
            cancellationToken);
        if (client is null)
            throw new ArgumentException("Selecione um cliente ativo.", nameof(request.ClientId));

        var contract = new ClientContract
        {
            CompanyId = company.Id,
            ClientId = client.Id,
            Name = request.Name.Trim(),
            Reference = Clean(request.Reference),
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            Status = status,
            ReceiptRuleType = receiptRuleType,
            ReceiptBusinessDayNumber = request.ReceiptBusinessDayNumber,
            ReceiptDayOfMonth = request.ReceiptDayOfMonth
        };
        contract.ReceiptSchedules.Add(new ContractReceiptSchedule
        {
            Id = contract.Id,
            RuleType = receiptRuleType,
            BusinessDayNumber = request.ReceiptBusinessDayNumber,
            DayOfMonth = request.ReceiptDayOfMonth,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo
        });
        db.ClientContracts.Add(contract);
        await db.SaveChangesAsync(cancellationToken);

        var created = await LoadContractAsync(contract.Id, cancellationToken);
        return Map(created!);
    }

    public async Task<ClientContractResponse?> UpdateAsync(
        Guid id,
        UpdateClientContractRequest request,
        CancellationToken cancellationToken)
    {
        var contract = await db.ClientContracts
            .Include(x => x.Company)
            .Include(x => x.Client)
            .Include(x => x.Lines)
            .Include(x => x.ReceiptSchedules)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (contract is null)
            return null;

        ValidateContractDates(contract.EffectiveFrom, request.EffectiveTo);
        contract.Name = request.Name.Trim();
        contract.Reference = Clean(request.Reference);
        contract.Status = ParseEnum<ContractStatus>(request.Status, nameof(request.Status));
        contract.EffectiveTo = request.EffectiveTo;
        contract.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(contract);
    }

    public async Task<ContractLineResponse?> CreateLineAsync(
        Guid contractId,
        ContractLineRequest request,
        CancellationToken cancellationToken)
    {
        if (!await db.ClientContracts.AnyAsync(x => x.Id == contractId, cancellationToken))
            return null;

        ValidateLine(request);
        var line = new ContractLine
        {
            ContractId = contractId,
            Name = request.Name.Trim(),
            AmountType = ParseEnum<ContractLineAmountType>(request.AmountType, nameof(request.AmountType)),
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            FixedAmount = request.FixedAmount,
            HourlyRate = request.HourlyRate,
            Active = request.Active
        };
        db.ContractLines.Add(line);
        await db.SaveChangesAsync(cancellationToken);
        return Map(line);
    }

    public async Task<ContractLineResponse?> GetLineByIdAsync(
        Guid contractId,
        Guid lineId,
        CancellationToken cancellationToken)
    {
        var line = await db.ContractLines.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == lineId && x.ContractId == contractId, cancellationToken);
        return line is null ? null : Map(line);
    }

    public async Task<ContractLineResponse?> UpdateLineAsync(
        Guid contractId,
        Guid lineId,
        ContractLineRequest request,
        CancellationToken cancellationToken)
    {
        var line = await db.ContractLines.FirstOrDefaultAsync(
            x => x.Id == lineId && x.ContractId == contractId,
            cancellationToken);
        if (line is null)
            return null;

        ValidateLine(request);
        line.Name = request.Name.Trim();
        line.AmountType = ParseEnum<ContractLineAmountType>(request.AmountType, nameof(request.AmountType));
        line.EffectiveFrom = request.EffectiveFrom;
        line.EffectiveTo = request.EffectiveTo;
        line.FixedAmount = request.FixedAmount;
        line.HourlyRate = request.HourlyRate;
        line.Active = request.Active;
        await db.SaveChangesAsync(cancellationToken);
        return Map(line);
    }

    public async Task<ContractReceiptScheduleResponse?> AddReceiptScheduleAsync(
        Guid contractId,
        AddContractReceiptScheduleRequest request,
        CancellationToken cancellationToken)
    {
        var contract = await db.ClientContracts
            .FirstOrDefaultAsync(x => x.Id == contractId, cancellationToken);
        if (contract is null)
            return null;

        var ruleType = ParseEnum<ContractReceiptRuleType>(request.RuleType, nameof(request.RuleType));
        ValidateReceiptRule(ruleType, request.BusinessDayNumber, request.DayOfMonth);
        ValidateContractDates(request.EffectiveFrom, request.EffectiveTo);
        if (request.EffectiveFrom < contract.EffectiveFrom ||
            (contract.EffectiveTo.HasValue &&
             (!request.EffectiveTo.HasValue || request.EffectiveTo.Value > contract.EffectiveTo.Value)))
        {
            throw new ArgumentException("A vigência da ocorrência deve estar dentro da vigência do contrato.");
        }

        var schedule = new ContractReceiptSchedule
        {
            ContractId = contract.Id,
            RuleType = ruleType,
            BusinessDayNumber = request.BusinessDayNumber,
            DayOfMonth = request.DayOfMonth,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo
        };
        db.ContractReceiptSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);
        return Map(schedule);
    }

    private async Task<ClientContract?> LoadContractAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ClientContracts.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Client)
            .Include(x => x.Lines)
            .Include(x => x.ReceiptSchedules)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    private static ClientContractResponse Map(ClientContract contract) =>
        new(
            contract.Id,
            contract.CompanyId,
            contract.Company.Name,
            contract.ClientId,
            contract.Client.Name,
            contract.Name,
            contract.Reference,
            contract.EffectiveFrom,
            contract.EffectiveTo,
            contract.Status.ToString(),
            contract.ReceiptRuleType.ToString(),
            contract.ReceiptBusinessDayNumber,
            contract.ReceiptDayOfMonth,
            contract.Lines.OrderBy(x => x.EffectiveFrom).ThenBy(x => x.Name)
                .Select(Map).ToList(),
            contract.ReceiptSchedules.OrderBy(x => x.EffectiveFrom)
                .ThenBy(x => x.RuleType)
                .Select(Map).ToList());

    private static ContractReceiptScheduleResponse Map(ContractReceiptSchedule schedule) =>
        new(
            schedule.Id,
            schedule.RuleType.ToString(),
            schedule.BusinessDayNumber,
            schedule.DayOfMonth,
            schedule.EffectiveFrom,
            schedule.EffectiveTo);

    private static ContractLineResponse Map(ContractLine line) =>
        new(
            line.Id,
            line.Name,
            line.AmountType.ToString(),
            line.EffectiveFrom,
            line.EffectiveTo,
            line.FixedAmount,
            line.HourlyRate,
            line.Active);

    private static void ValidateContractDates(DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (effectiveFrom <= DateOnly.MinValue || effectiveTo < effectiveFrom)
            throw new ArgumentException("Informe uma vigência válida.");
    }

    private static void ValidateReceiptRule(
        ContractReceiptRuleType ruleType,
        int? businessDayNumber,
        int? dayOfMonth)
    {
        var valid = ruleType switch
        {
            ContractReceiptRuleType.NthBusinessDay =>
                businessDayNumber is >= 1 and <= 23 && !dayOfMonth.HasValue,
            ContractReceiptRuleType.FixedDayOfMonth =>
                dayOfMonth is >= 1 and <= 31 && !businessDayNumber.HasValue,
            ContractReceiptRuleType.LastDayOfMonth =>
                !businessDayNumber.HasValue && !dayOfMonth.HasValue,
            _ => false
        };

        if (!valid)
            throw new ArgumentException("Os parâmetros não correspondem à regra de recebimento.");
    }

    private static void ValidateLine(ContractLineRequest request)
    {
        if (request.EffectiveFrom <= DateOnly.MinValue || request.EffectiveTo < request.EffectiveFrom)
            throw new ArgumentException("Informe uma vigência válida para a linha.");

        var type = ParseEnum<ContractLineAmountType>(request.AmountType, nameof(request.AmountType));
        var valid = type switch
        {
            ContractLineAmountType.Fixed => request.FixedAmount > 0m && !request.HourlyRate.HasValue,
            ContractLineAmountType.Hours => request.HourlyRate > 0m && !request.FixedAmount.HasValue,
            ContractLineAmountType.Variable => !request.FixedAmount.HasValue && !request.HourlyRate.HasValue,
            _ => false
        };

        if (!valid)
            throw new ArgumentException("Informe apenas os valores compatíveis com o tipo da linha.");
    }

    private static TEnum ParseEnum<TEnum>(string value, string fieldName)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse<TEnum>(value, ignoreCase: false, out var result) ||
            !Enum.IsDefined(result))
        {
            throw new ArgumentException($"Valor inválido para {fieldName}.");
        }

        return result;
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
