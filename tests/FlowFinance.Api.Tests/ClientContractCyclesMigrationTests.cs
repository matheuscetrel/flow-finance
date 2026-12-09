using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Tests;

public sealed class ClientContractCyclesMigrationTests
{
    [Fact]
    public void ReceiptScheduleMigrationBackfillsContractsAndExistingCycles()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;

        using var db = new FlowFinanceDbContext(options);
        db.Database.Migrate("20261203223437_LegacyPaymentReviewDeduplication");

        var companyId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        var contractId = Guid.NewGuid();
        var cycleId = Guid.NewGuid();
        const string createdAt = "2026-09-01T00:00:00.0000000+00:00";

        db.Database.ExecuteSqlRaw(
            "INSERT INTO Companies (Id, Name, Active, CreatedAt, UpdatedAt) VALUES ({0}, {1}, 1, {2}, {2})",
            companyId.ToString(), "Receipt Schedule Test Company", createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO Clients (Id, Name, Active, CreatedAt, UpdatedAt) VALUES ({0}, {1}, 1, {2}, {2})",
            clientId.ToString(), "Receipt Schedule Test Client", createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO ClientContracts (Id, CompanyId, ClientId, Name, EffectiveFrom, Status, ReceiptRuleType, ReceiptBusinessDayNumber, CreatedAt, UpdatedAt) " +
            "VALUES ({0}, {1}, {2}, 'Legacy contract', '2026-01-01', 'Active', 'NthBusinessDay', 5, {3}, {3})",
            contractId.ToString(), companyId.ToString(), clientId.ToString(), createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO FinancialCycles (Id, CompanyId, ContractId, Competence, ReceiptDate, Status, ExpectedGrossAmount, CarryForwardBalanceApplied, OwnerRemainder, DeficitConfirmed, RulesSnapshotJson, CreatedAt, UpdatedAt) " +
            "VALUES ({0}, {1}, {2}, '2026-09-01', '2026-09-08', 'UnderReview', 7800, 0, 0, 0, '[]', {3}, {3})",
            cycleId.ToString(), companyId.ToString(), contractId.ToString(), createdAt);

        db.Database.Migrate();

        var schedule = db.ContractReceiptSchedules.AsNoTracking().Single();
        Assert.Equal(contractId, schedule.Id);
        Assert.Equal(ContractReceiptRuleType.NthBusinessDay, schedule.RuleType);
        Assert.Equal(5, schedule.BusinessDayNumber);
        Assert.Equal(contractId, schedule.ContractId);
        Assert.Equal(contractId, db.FinancialCycles.AsNoTracking().Single().ReceiptScheduleId);
        Assert.Equal(cycleId, db.FinancialCycles.AsNoTracking().Single().Id);
    }

    [Fact]
    public void AdditiveMigrationPreservesLegacyFinancialRecords()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FlowFinanceDbContext>()
            .UseSqlite(connection)
            .Options;

        using var db = new FlowFinanceDbContext(options);
        db.Database.Migrate("20261203185217_Phase3ProfessionalsAndInvoices");

        var companyId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var professionalId = Guid.NewGuid();
        var closingId = Guid.NewGuid();
        var revenueId = Guid.NewGuid();
        var receiptId = Guid.NewGuid();
        var expenseId = Guid.NewGuid();
        var expensePaymentId = Guid.NewGuid();
        var professionalPaymentId = Guid.NewGuid();
        const string createdAt = "2026-09-01T00:00:00.0000000+00:00";

        db.Database.ExecuteSqlRaw(
            "INSERT INTO Companies (Id, Name, Active, CreatedAt, UpdatedAt) VALUES ({0}, {1}, 1, {2}, {2})",
            companyId.ToString(), "Migration Test Company", createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO Clients (Id, Name, Active, CreatedAt, UpdatedAt) VALUES ({0}, {1}, 1, {2}, {2})",
            clientId.ToString(), "Migration Test Client", createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO Suppliers (Id, Name, Active, CreatedAt, UpdatedAt) VALUES ({0}, {1}, 1, {2}, {2})",
            supplierId.ToString(), "Migration Test Supplier", createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO Professionals (Id, Name, ContractType, PaymentDeadlineType, PaymentMonthOffset, Active, CreatedAt, UpdatedAt) " +
            "VALUES ({0}, {1}, 'PJ', 'None', 0, 1, {2}, {2})",
            professionalId.ToString(), "Migration Test Professional", createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO ProfessionalClosings (Id, ProfessionalId, Year, Month, ClosingDate, PaymentDeadlineDescription, Status, ApprovedAmount, CreatedAt, UpdatedAt) " +
            "VALUES ({0}, {1}, 2026, 9, '2026-09-30', 'Prazo legado', 'Approved', 800, {2}, {2})",
            closingId.ToString(), professionalId.ToString(), createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO Revenues (Id, CompanyId, ClientId, Description, Competence, ExpectedReceiptDate, GrossAmount, WithheldAmount, CreatedAt) " +
            "VALUES ({0}, {1}, {2}, 'Receita legada', '2026-09-01', '2026-09-08', 7800, 468, {3})",
            revenueId.ToString(), companyId.ToString(), clientId.ToString(), createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO RevenueReceipts (Id, RevenueId, Amount, ReceivedOn, CreatedAt) VALUES ({0}, {1}, 3000, '2026-09-08', {2})",
            receiptId.ToString(), revenueId.ToString(), createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO Expenses (Id, CompanyId, SupplierId, Description, Category, Competence, DueDate, Amount, CreatedAt) " +
            "VALUES ({0}, {1}, {2}, 'Despesa legada', 'Serviço', '2026-09-01', '2026-09-15', 400, {3})",
            expenseId.ToString(), companyId.ToString(), supplierId.ToString(), createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO ExpensePayments (Id, ExpenseId, Amount, PaidOn, CreatedAt) VALUES ({0}, {1}, 400, '2026-09-15', {2})",
            expensePaymentId.ToString(), expenseId.ToString(), createdAt);
        db.Database.ExecuteSqlRaw(
            "INSERT INTO ProfessionalPayments (Id, ClosingId, Amount, PaidOn, CreatedAt) VALUES ({0}, {1}, 800, '2026-09-18', {2})",
            professionalPaymentId.ToString(), closingId.ToString(), createdAt);

        db.Database.Migrate();

        Assert.Equal(7800m, db.Revenues.AsNoTracking().Single().GrossAmount);
        Assert.Equal(3000m, db.RevenueReceipts.AsNoTracking().Single().Amount);
        Assert.Equal(400m, db.Expenses.AsNoTracking().Single().Amount);
        Assert.Equal(400m, db.ExpensePayments.AsNoTracking().Single().Amount);
        Assert.Equal(800m, db.ProfessionalPayments.AsNoTracking().Single().Amount);
        Assert.Null(db.Revenues.AsNoTracking().Single().FinancialCycleId);
        Assert.Empty(db.CashMovements.AsNoTracking());
        Assert.Empty(db.LegacyPaymentImportReviews.AsNoTracking());
    }
}
