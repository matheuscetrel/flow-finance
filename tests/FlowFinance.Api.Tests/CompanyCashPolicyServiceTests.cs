using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using FlowFinance.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Tests;

public sealed class CompanyCashPolicyServiceTests
{
    [Fact]
    public async Task PolicyDefaultsToNoCarryForwardAndCanBeConfigured()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var company = new Company { Name = "MB Flow" };
        db.Companies.Add(company);
        await db.SaveChangesAsync();

        var service = new CompanyCashPolicyService(db);
        var defaults = await service.GetAsync(company.Id, CancellationToken.None);
        Assert.NotNull(defaults);
        Assert.False(defaults.CarryForwardBalance);
        Assert.Equal(new DateOnly(2026, 12, 1), defaults.CycleGenerationStartCompetence);

        var updated = await service.UpdateAsync(
            company.Id,
            new UpdateCompanyCashPolicyRequest
            {
                CarryForwardBalance = true,
                CycleGenerationStartCompetence = new DateOnly(2027, 1, 1)
            },
            CancellationToken.None);

        Assert.NotNull(updated);
        Assert.True(updated.CarryForwardBalance);
        Assert.Equal(new DateOnly(2027, 1, 1), updated.CycleGenerationStartCompetence);
    }

    [Fact]
    public async Task PolicyRejectsCompetenceThatIsNotTheFirstDayOfMonth()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new FlowFinanceDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var company = new Company { Name = "MB Flow" };
        db.Companies.Add(company);
        await db.SaveChangesAsync();

        var service = new CompanyCashPolicyService(db);
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(
            company.Id,
            new UpdateCompanyCashPolicyRequest
            {
                CarryForwardBalance = false,
                CycleGenerationStartCompetence = new DateOnly(2027, 1, 2)
            },
            CancellationToken.None));
    }
}
