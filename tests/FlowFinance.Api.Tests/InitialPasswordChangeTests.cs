using FlowFinance.Api.Controllers;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FlowFinance.Api.Tests;

public sealed class InitialPasswordChangeTests
{
    private const string Email = "admin@example.test";
    private const string InitialPassword = "test fixture initial password";
    private const string NewPassword = "test fixture different password";

    [Fact]
    public async Task InitialPassword_DoesNotCreateSession_AndIsInvalidAfterChange()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await using var db = await CreateDatabase(connection, mustChangePassword: true);
        var controller = CreateController(db);

        var first = Response(await controller.Login(new(Email, InitialPassword), default));
        Assert.True(first.MustChangePassword);
        Assert.Null(first.Token);

        Assert.IsType<UnauthorizedObjectResult>((await controller.ChangeInitialPassword(
            new(Email, "wrong password", NewPassword), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.ChangeInitialPassword(
            new(Email, InitialPassword, InitialPassword), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.ChangeInitialPassword(
            new(Email, InitialPassword, new string('á', 37)), default)).Result);

        var changed = Response(await controller.ChangeInitialPassword(new(Email, InitialPassword, NewPassword), default));
        Assert.False(changed.MustChangePassword);
        Assert.False(string.IsNullOrEmpty(changed.Token));
        var user = await db.Users.AsNoTracking().SingleAsync();
        Assert.False(user.MustChangePassword);
        Assert.True(BCrypt.Net.BCrypt.Verify(NewPassword, user.PasswordHash));
        Assert.IsType<UnauthorizedObjectResult>((await controller.Login(new(Email, InitialPassword), default)).Result);
        Assert.IsType<UnauthorizedObjectResult>((await controller.ChangeInitialPassword(
            new(Email, NewPassword, "another test fixture password"), default)).Result);
        Assert.False(string.IsNullOrEmpty(Response(await controller.Login(new(Email, NewPassword), default)).Token));
    }

    [Fact]
    public async Task ExistingUser_SignsInWithoutFirstLoginPrompt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await using var db = await CreateDatabase(connection, mustChangePassword: false);
        var controller = CreateController(db);

        var result = Response(await controller.Login(new(Email, InitialPassword), default));
        Assert.False(result.MustChangePassword);
        Assert.False(string.IsNullOrEmpty(result.Token));
    }

    [Fact]
    public void SqlServerModel_IsCoveredByMigrations()
    {
        using var db = new SqlServerDesignFactory().CreateDbContext([]);
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Contains(db.Database.GetMigrations(), migration => migration.EndsWith("_InitialPasswordChange"));
    }

    private static LoginResponse Response(ActionResult<LoginResponse> action) =>
        Assert.IsType<LoginResponse>(Assert.IsType<OkObjectResult>(action.Result).Value);

    private static AuthController CreateController(FlowFinanceDbContext db) =>
        new(db, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "unit-test-signing-key-not-a-deployment-secret",
            ["Jwt:Issuer"] = "test",
            ["Jwt:Audience"] = "test"
        }).Build());

    private static async Task<FlowFinanceDbContext> CreateDatabase(SqliteConnection connection, bool mustChangePassword)
    {
        await connection.OpenAsync();
        var db = new FlowFinanceDbContext(new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.Users.Add(new AppUser
        {
            Name = "Test admin",
            Email = Email,
            Role = "Admin",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(InitialPassword),
            MustChangePassword = mustChangePassword
        });
        await db.SaveChangesAsync();
        return db;
    }
}
