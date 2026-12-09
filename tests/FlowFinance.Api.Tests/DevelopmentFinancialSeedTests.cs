using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Tests;

public sealed class DevelopmentFinancialSeedTests
{
    [Fact]
    public async Task SeedIsIdempotentAndVersionsPerformaitRulesAtConfiguredCompetence()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var company = new Company { Name = "MB FLOW DIGITAL", TradeName = "MB FLOW" };
        db.Companies.Add(company);
        await db.SaveChangesAsync();

        var transition = new DateOnly(2026, 12, 1);
        await DevelopmentFinancialSeed.SeedAsync(db, transition, CancellationToken.None);
        await DevelopmentFinancialSeed.SeedAsync(db, transition, CancellationToken.None);

        Assert.Equal(3, await db.Clients.CountAsync());
        Assert.Equal(3, await db.ClientContracts.CountAsync());
        Assert.Equal(5, await db.ContractLines.CountAsync());
        Assert.Equal(2, await db.Expenses.CountAsync());

        var performait = await db.ClientContracts
            .Include(x => x.Client)
            .Include(x => x.Lines).ThenInclude(x => x.DistributionRules).ThenInclude(x => x.Beneficiary)
            .SingleAsync(x => x.Client.Name == "Performait");
        var line = Assert.Single(performait.Lines);
        Assert.Contains(line.DistributionRules, rule =>
            rule.Beneficiary.Name == "Junior" &&
            rule.EffectiveFrom == new DateOnly(2026, 1, 1) &&
            rule.EffectiveTo == new DateOnly(2026, 11, 30));
        Assert.Contains(line.DistributionRules, rule =>
            rule.Beneficiary.Name == "Layon" &&
            rule.EffectiveFrom == transition &&
            rule.EffectiveTo is null);
        Assert.DoesNotContain(line.DistributionRules, rule =>
            rule.Beneficiary.Name == "João" &&
            rule.EffectiveFrom >= transition);
    }

    [Fact]
    public async Task SeededCetrelRulesMatchSeptemberAndOctoberSpreadsheetValues()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var company = new Company { Name = "MB FLOW DIGITAL" };
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        await DevelopmentFinancialSeed.SeedAsync(db, new DateOnly(2026, 12, 1), CancellationToken.None);
        var policy = await db.CompanyCashPolicies.SingleAsync();
        policy.CycleGenerationStartCompetence = new DateOnly(2026, 1, 1);
        await db.SaveChangesAsync();

        var service = new FinancialCyclesService(db);
        var september = await GenerateCetrelAsync(service, 9, [201m, 178m, 168m]);
        AssertAmount(september, "Imposto - 6% do bruto", 783.90m);
        AssertAmount(september, "Imposto - 6% do bruto", 587.40m);
        AssertAmount(september, "Imposto - 6% do bruto", 554.40m);
        AssertAmount(september, "Miguel - valor fixo", 1000m);
        AssertAmount(september, "Rodrigo - valor fixo", 1500m);
        AssertAmount(september, "Miguel - valor fixo", 1500m);
        AssertAmount(september, "João - repasse por horas e deduções", 1592.48m);
        AssertAmount(september, "Everton - 30% do líquido", 2605.68m);
        AssertAmount(september, "João - 35% do líquido", 3039.96m);

        var october = await GenerateCetrelAsync(service, 10, [210m, 190m, 176m]);
        AssertAmount(october, "Imposto - 6% do bruto", 819m);
        AssertAmount(october, "Imposto - 6% do bruto", 627m);
        AssertAmount(october, "Imposto - 6% do bruto", 580.80m);
        AssertAmount(october, "João - repasse por horas e deduções", 1750.40m);
        AssertAmount(october, "Everton - 30% do líquido", 2729.76m);
        AssertAmount(october, "João - 35% do líquido", 3184.72m);
    }

    private static async Task<IReadOnlyList<CycleDistributionResponse>> GenerateCetrelAsync(
        FinancialCyclesService service,
        int month,
        decimal[] hoursByLine)
    {
        var generated = await service.GenerateAsync(
            new GenerateFinancialCyclesRequest { Year = 2026, Month = month },
            CancellationToken.None);
        var cycle = generated.CreatedCycles.Single(x => x.ClientName == "Cetrel");
        var lines = cycle.Lines.OrderBy(x => x.Name).ToArray();
        var inputs = new Dictionary<string, decimal>
        {
            ["Linha Matheus"] = hoursByLine[0],
            ["Linha Rodrigo"] = hoursByLine[1],
            ["Linha Everton"] = hoursByLine[2]
        };
        foreach (var line in lines)
        {
            cycle = await service.UpdateLineInputAsync(
                cycle.Id,
                line.ContractLineId,
                new UpdateFinancialCycleLineInputRequest
                {
                    Hours = inputs[line.Name],
                    Justification = "Horas douradas da planilha para teste."
                },
                "Teste",
                CancellationToken.None) ?? throw new InvalidOperationException("O ciclo Cetrel não foi encontrado.");
        }

        return cycle.Distributions;
    }

    private static void AssertAmount(
        IReadOnlyList<CycleDistributionResponse> distributions,
        string ruleName,
        decimal expected) =>
        Assert.Contains(distributions, item => item.RuleName == ruleName && item.ExpectedAmount == expected);
}
