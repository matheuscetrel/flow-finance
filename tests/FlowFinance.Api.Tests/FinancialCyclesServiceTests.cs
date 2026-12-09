using System.Text.Json;
using System.Text.Json.Serialization;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Domain.Calculations;
using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Tests;

public sealed class FinancialCyclesServiceTests
{
    [Fact]
    public async Task GenerationCreatesOneCycleForEachEffectiveReceiptSchedule()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var company = new Company { Name = "MB Flow" };
        var client = new Client { Name = "Client" };
        var contract = Contract(company, client, "Multiple receipts");
        FixedLine(contract, "Monthly service", 10000m);
        contract.ReceiptSchedules.Add(new ContractReceiptSchedule
        {
            ContractId = contract.Id,
            RuleType = ContractReceiptRuleType.FixedDayOfMonth,
            DayOfMonth = 5,
            EffectiveFrom = new DateOnly(2026, 1, 1)
        });
        contract.ReceiptSchedules.Add(new ContractReceiptSchedule
        {
            ContractId = contract.Id,
            RuleType = ContractReceiptRuleType.FixedDayOfMonth,
            DayOfMonth = 20,
            EffectiveFrom = new DateOnly(2026, 1, 1)
        });
        db.Companies.Add(company);
        db.Clients.Add(client);
        db.ClientContracts.Add(contract);
        db.CompanyCashPolicies.Add(new CompanyCashPolicy
        {
            CompanyId = company.Id,
            CycleGenerationStartCompetence = new DateOnly(2026, 1, 1)
        });
        await db.SaveChangesAsync();

        var service = new FinancialCyclesService(db);
        var result = await service.GenerateAsync(
            new GenerateFinancialCyclesRequest { Year = 2026, Month = 12 },
            CancellationToken.None);

        Assert.Equal(2, result.CreatedCount);
        Assert.Equal(
            [new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 20)],
            result.CreatedCycles.Select(x => x.ReceiptDate).Order().ToArray());
        Assert.Equal(
            ["Dia 5", "Dia 20"],
            result.CreatedCycles.OrderBy(x => x.ReceiptDate).Select(x => x.OccurrenceLabel).ToArray());

        var repeated = await service.GenerateAsync(
            new GenerateFinancialCyclesRequest { Year = 2026, Month = 12 },
            CancellationToken.None);
        Assert.Equal(0, repeated.CreatedCount);
        Assert.Equal(2, repeated.ExistingCount);
    }

    [Fact]
    public async Task GenerationCreatesEligibleCyclesOnceAndKeepsMissingInputsPending()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var company = new Company { Name = "MB Flow" };
        var fixedClient = new Client { Name = "Fixed client" };
        var variableClient = new Client { Name = "Variable client" };
        var suspendedClient = new Client { Name = "Suspended client" };
        var taxBeneficiary = new Beneficiary { Name = "Tax", Type = BeneficiaryType.Tax };
        var ownerBeneficiary = new Beneficiary { Name = "Owner", Type = BeneficiaryType.Owner };
        db.Companies.Add(company);
        db.Clients.AddRange(fixedClient, variableClient, suspendedClient);
        db.Beneficiaries.AddRange(taxBeneficiary, ownerBeneficiary);
        db.CompanyCashPolicies.Add(new CompanyCashPolicy
        {
            CompanyId = company.Id,
            CycleGenerationStartCompetence = new DateOnly(2026, 12, 1)
        });

        var fixedContract = Contract(company, fixedClient, "Fixed");
        var fixedLine = new ContractLine
        {
            ContractId = fixedContract.Id,
            Name = "Fixed line",
            AmountType = ContractLineAmountType.Fixed,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            FixedAmount = 14000m
        };
        fixedContract.Lines.Add(fixedLine);

        var variableContract = Contract(company, variableClient, "Variable");
        var variableLine = new ContractLine
        {
            ContractId = variableContract.Id,
            Name = "Variable line",
            AmountType = ContractLineAmountType.Variable,
            EffectiveFrom = new DateOnly(2026, 1, 1)
        };
        variableContract.Lines.Add(variableLine);

        var suspendedContract = Contract(company, suspendedClient, "Suspended");
        suspendedContract.Status = ContractStatus.Suspended;
        suspendedContract.Lines.Add(new ContractLine
        {
            ContractId = suspendedContract.Id,
            Name = "Suspended line",
            AmountType = ContractLineAmountType.Fixed,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            FixedAmount = 1000m
        });
        db.ClientContracts.AddRange(fixedContract, variableContract, suspendedContract);
        db.DistributionRules.AddRange(
            TaxRule(fixedLine, taxBeneficiary),
            RemainderRule(fixedLine, ownerBeneficiary),
            TaxRule(variableLine, taxBeneficiary),
            RemainderRule(variableLine, ownerBeneficiary));
        await db.SaveChangesAsync();

        var service = new FinancialCyclesService(db);
        var request = new GenerateFinancialCyclesRequest { Year = 2026, Month = 12 };

        var firstRun = await service.GenerateAsync(request, CancellationToken.None);

        Assert.Equal(2, firstRun.CreatedCount);
        Assert.Equal(0, firstRun.ExistingCount);
        Assert.Equal(0, firstRun.SkippedBeforeStartCount);
        Assert.Equal(0, firstRun.InitializedPolicyCount);
        Assert.All(firstRun.CreatedCycles, cycle => Assert.Equal(new DateOnly(2026, 12, 7), cycle.ReceiptDate));

        var fixedCycle = firstRun.CreatedCycles.Single(x => x.ContractId == fixedContract.Id);
        Assert.Equal(14000m, fixedCycle.ExpectedGrossAmount);
        Assert.False(fixedCycle.Lines.Single().InputRequired);
        Assert.True(fixedCycle.CalculationComplete);
        Assert.Equal(13160m, fixedCycle.OwnerRemainder);
        Assert.Equal(2, fixedCycle.Distributions.Count);

        var variableCycle = firstRun.CreatedCycles.Single(x => x.ContractId == variableContract.Id);
        Assert.Null(variableCycle.ExpectedGrossAmount);
        Assert.True(variableCycle.Lines.Single().InputRequired);

        var updatedVariableCycle = await service.UpdateLineInputAsync(
            variableCycle.Id,
            variableContract.Lines.Single().Id,
            new UpdateFinancialCycleLineInputRequest
            {
                Amount = 8200m,
                Justification = "Valor variável informado para a competência."
            },
            "Administrador",
            CancellationToken.None);
        Assert.NotNull(updatedVariableCycle);
        Assert.Equal(8200m, updatedVariableCycle.ExpectedGrossAmount);
        Assert.False(updatedVariableCycle.Lines.Single().InputRequired);
        Assert.True(updatedVariableCycle.CalculationComplete);
        Assert.Equal(7708m, updatedVariableCycle.OwnerRemainder);
        Assert.Equal(1, await db.CycleAuditEvents.CountAsync());

        var confirmedCycle = await service.ConfirmAsync(
            variableCycle.Id,
            "Administrador",
            new CycleActionRequest { Justification = "Revisão concluída." },
            CancellationToken.None);
        Assert.NotNull(confirmedCycle);
        Assert.Equal(FinancialCycleStatus.Confirmed.ToString(), confirmedCycle.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CompleteAsync(
            variableCycle.Id,
            "Administrador",
            new CompleteFinancialCycleRequest { Justification = "Tentativa sem recebimento." },
            CancellationToken.None));

        var variableRevenueId = await db.Revenues
            .Where(x => x.FinancialCycleId == variableCycle.Id)
            .Select(x => x.Id)
            .SingleAsync();
        db.RevenueReceipts.Add(new RevenueReceipt
        {
            RevenueId = variableRevenueId,
            Amount = 8200m,
            ReceivedOn = new DateOnly(2026, 12, 7)
        });
        await db.SaveChangesAsync();

        var taxDistribution = confirmedCycle.Distributions.Single(x => x.RuleName == "Tax 6%");
        var paymentRequest = new CycleDistributionPaymentRequest
        {
            RequestId = Guid.NewGuid(),
            Amount = 492m,
            PaidOn = new DateOnly(2026, 12, 15),
            Notes = "Pagamento integral do imposto."
        };
        var paidCycle = await service.AddDistributionPaymentAsync(
            variableCycle.Id,
            taxDistribution.Id,
            "Administrador",
            paymentRequest,
            CancellationToken.None);
        Assert.NotNull(paidCycle);
        Assert.Equal(492m, paidCycle.Distributions.Single(x => x.Id == taxDistribution.Id).PaidAmount);

        await service.AddDistributionPaymentAsync(
            variableCycle.Id,
            taxDistribution.Id,
            "Administrador",
            paymentRequest,
            CancellationToken.None);
        Assert.Equal(1, await db.CycleDistributionPayments.CountAsync());
        Assert.Equal(1, await db.CashMovements.CountAsync());

        var completedCycle = await service.CompleteAsync(
            variableCycle.Id,
            "Administrador",
            new CompleteFinancialCycleRequest { Justification = "Obrigações conferidas." },
            CancellationToken.None);
        Assert.NotNull(completedCycle);
        Assert.Equal(FinancialCycleStatus.Completed.ToString(), completedCycle.Status);

        var reopenedCycle = await service.ReopenAsync(
            variableCycle.Id,
            "Administrador",
            new CycleActionRequest { Justification = "Correção autorizada." },
            CancellationToken.None);
        Assert.NotNull(reopenedCycle);
        Assert.Equal(FinancialCycleStatus.Reopened.ToString(), reopenedCycle.Status);

        var secondRun = await service.GenerateAsync(request, CancellationToken.None);
        Assert.Equal(0, secondRun.CreatedCount);
        Assert.Equal(2, secondRun.ExistingCount);
    }

    [Fact]
    public async Task ExpenseAllocationReducesRemainderAndCannotExceedExpenseTotalAcrossCycles()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var company = new Company { Name = "MB Flow" };
        var client = new Client { Name = "Client" };
        var taxBeneficiary = new Beneficiary { Name = "Tax", Type = BeneficiaryType.Tax };
        var ownerBeneficiary = new Beneficiary { Name = "Owner", Type = BeneficiaryType.Owner };
        db.Companies.Add(company);
        db.Clients.Add(client);
        db.Beneficiaries.AddRange(taxBeneficiary, ownerBeneficiary);
        var firstContract = Contract(company, client, "First");
        var secondContract = Contract(company, client, "Second");
        var firstLine = FixedLine(firstContract, "First line", 1000m);
        var secondLine = FixedLine(secondContract, "Second line", 1000m);
        db.ClientContracts.AddRange(firstContract, secondContract);
        db.DistributionRules.AddRange(
            TaxRule(firstLine, taxBeneficiary),
            RemainderRule(firstLine, ownerBeneficiary),
            TaxRule(secondLine, taxBeneficiary),
            RemainderRule(secondLine, ownerBeneficiary));
        db.CompanyCashPolicies.Add(new CompanyCashPolicy
        {
            CompanyId = company.Id,
            CycleGenerationStartCompetence = new DateOnly(2026, 12, 1)
        });
        await db.SaveChangesAsync();

        var service = new FinancialCyclesService(db);
        var generated = await service.GenerateAsync(
            new GenerateFinancialCyclesRequest { Year = 2026, Month = 12 },
            CancellationToken.None);
        var cycles = generated.CreatedCycles.OrderBy(x => x.ContractName).ToArray();
        var expense = new Expense
        {
            CompanyId = company.Id,
            Description = "Shared accounting",
            Category = "Accounting",
            Competence = new DateOnly(2026, 12, 1),
            DueDate = new DateOnly(2026, 12, 31),
            Amount = 400m
        };
        db.Expenses.Add(expense);
        await db.SaveChangesAsync();

        var allocatedCycle = await service.AddExpenseAllocationAsync(
            cycles[0].Id,
            "Administrador",
            new CreateCycleExpenseAllocationRequest
            {
                ExpenseId = expense.Id,
                AllocationType = "Percentage",
                InputValue = 50m,
                Justification = "Rateio igual entre ciclos."
            },
            CancellationToken.None);

        Assert.NotNull(allocatedCycle);
        Assert.Equal(740m, allocatedCycle.OwnerRemainder);
        Assert.Equal(200m, allocatedCycle.ExpenseAllocations.Single().AllocatedAmount);

        await Assert.ThrowsAsync<ArgumentException>(() => service.AddExpenseAllocationAsync(
            cycles[1].Id,
            "Administrador",
            new CreateCycleExpenseAllocationRequest
            {
                ExpenseId = expense.Id,
                AllocationType = "FixedAmount",
                InputValue = 250m,
                Justification = "Rateio que excederia a despesa."
            },
            CancellationToken.None));

        var secondAllocation = await service.AddExpenseAllocationAsync(
            cycles[1].Id,
            "Administrador",
            new CreateCycleExpenseAllocationRequest
            {
                ExpenseId = expense.Id,
                AllocationType = "Percentage",
                InputValue = 50m,
                Justification = "Rateio igual entre ciclos."
            },
            CancellationToken.None);
        Assert.NotNull(secondAllocation);
        db.ExpensePayments.Add(new ExpensePayment
        {
            ExpenseId = expense.Id,
            Amount = 200m,
            PaidOn = new DateOnly(2026, 12, 15)
        });
        await db.SaveChangesAsync();
        var partiallyPaidCycle = await service.GetByIdAsync(cycles[0].Id, CancellationToken.None);
        Assert.NotNull(partiallyPaidCycle);
        Assert.Equal(100m, partiallyPaidCycle.ExpenseAllocations.Single().PaidAmount);
        Assert.Equal(100m, partiallyPaidCycle.ExpenseAllocations.Single().PendingAmount);

        var removedCycle = await service.RemoveExpenseAllocationAsync(
            cycles[0].Id,
            allocatedCycle.ExpenseAllocations.Single().Id,
            "Administrador",
            new CycleActionRequest { Justification = "Rateio removido após revisão." },
            CancellationToken.None);

        Assert.NotNull(removedCycle);
        Assert.Equal(940m, removedCycle.OwnerRemainder);
        Assert.Empty(removedCycle.ExpenseAllocations);
        var remainingCycle = await service.GetByIdAsync(cycles[1].Id, CancellationToken.None);
        Assert.NotNull(remainingCycle);
        Assert.Equal(200m, remainingCycle.ExpenseAllocations.Single().PaidAmount);
        Assert.Equal(0m, remainingCycle.ExpenseAllocations.Single().PendingAmount);
    }

    private static ClientContract Contract(Company company, Client client, string name) =>
        new()
        {
            CompanyId = company.Id,
            ClientId = client.Id,
            Name = name,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            Status = ContractStatus.Active,
            ReceiptRuleType = ContractReceiptRuleType.NthBusinessDay,
            ReceiptBusinessDayNumber = 5
        };

    private static ContractLine FixedLine(ClientContract contract, string name, decimal amount)
    {
        var line = new ContractLine
        {
            ContractId = contract.Id,
            Name = name,
            AmountType = ContractLineAmountType.Fixed,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            FixedAmount = amount
        };
        contract.Lines.Add(line);
        return line;
    }

    private static DistributionRule TaxRule(ContractLine line, Beneficiary beneficiary) =>
        new()
        {
            ContractLineId = line.Id,
            BeneficiaryId = beneficiary.Id,
            Name = "Tax 6%",
            BaseType = DistributionBaseType.TaxPercentOfGross,
            ConfigurationStatus = RuleConfigurationStatus.Configured,
            FormulaJson = SerializeFormula(new DistributionExpression(
                DistributionOperator.Percent,
                Arguments:
                [
                    new DistributionExpression(DistributionOperator.BaseReference, BaseName: "line.gross"),
                    new DistributionExpression(DistributionOperator.BaseReference, BaseName: "rate")
                ])),
            ParametersJson = JsonSerializer.Serialize(new Dictionary<string, decimal> { ["rate"] = 6m }),
            OnlyWhenGrossIsPositive = true,
            CalculationOrder = 1,
            EffectiveFrom = new DateOnly(2026, 1, 1)
        };

    private static DistributionRule RemainderRule(ContractLine line, Beneficiary beneficiary) =>
        new()
        {
            ContractLineId = line.Id,
            BeneficiaryId = beneficiary.Id,
            Name = "Owner remainder",
            BaseType = DistributionBaseType.Remainder,
            ConfigurationStatus = RuleConfigurationStatus.Configured,
            FormulaJson = SerializeFormula(
                new DistributionExpression(DistributionOperator.BaseReference, BaseName: "line.remaining")),
            ParametersJson = "{}",
            CalculationOrder = 2,
            EffectiveFrom = new DateOnly(2026, 1, 1)
        };

    private static string SerializeFormula(DistributionExpression expression) =>
        JsonSerializer.Serialize(
            expression,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter() }
            });
}
