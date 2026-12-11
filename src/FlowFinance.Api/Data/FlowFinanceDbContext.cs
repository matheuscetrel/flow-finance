using FlowFinance.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Data;

public class FlowFinanceDbContext : DbContext
{
    public FlowFinanceDbContext(DbContextOptions<FlowFinanceDbContext> options) : base(options) { }
    protected FlowFinanceDbContext(DbContextOptions options) : base(options) { }

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Revenue> Revenues => Set<Revenue>();
    public DbSet<RevenueReceipt> RevenueReceipts => Set<RevenueReceipt>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ExpensePayment> ExpensePayments => Set<ExpensePayment>();
    public DbSet<Professional> Professionals => Set<Professional>();
    public DbSet<ProfessionalCompensationRule> ProfessionalCompensationRules => Set<ProfessionalCompensationRule>();
    public DbSet<ProfessionalClosing> ProfessionalClosings => Set<ProfessionalClosing>();
    public DbSet<ProfessionalClosingLine> ProfessionalClosingLines => Set<ProfessionalClosingLine>();
    public DbSet<ProfessionalPayment> ProfessionalPayments => Set<ProfessionalPayment>();
    public DbSet<InvoiceImport> InvoiceImports => Set<InvoiceImport>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<ClientContract> ClientContracts => Set<ClientContract>();
    public DbSet<ContractReceiptSchedule> ContractReceiptSchedules => Set<ContractReceiptSchedule>();
    public DbSet<ContractLine> ContractLines => Set<ContractLine>();
    public DbSet<Beneficiary> Beneficiaries => Set<Beneficiary>();
    public DbSet<DistributionRule> DistributionRules => Set<DistributionRule>();
    public DbSet<FinancialCycle> FinancialCycles => Set<FinancialCycle>();
    public DbSet<FinancialCycleLine> FinancialCycleLines => Set<FinancialCycleLine>();
    public DbSet<CycleDistribution> CycleDistributions => Set<CycleDistribution>();
    public DbSet<CycleDistributionPayment> CycleDistributionPayments => Set<CycleDistributionPayment>();
    public DbSet<CycleExpenseAllocation> CycleExpenseAllocations => Set<CycleExpenseAllocation>();
    public DbSet<CycleAuditEvent> CycleAuditEvents => Set<CycleAuditEvent>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<CompanyCashPolicy> CompanyCashPolicies => Set<CompanyCashPolicy>();
    public DbSet<LegacyPaymentImportReview> LegacyPaymentImportReviews => Set<LegacyPaymentImportReview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Company>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.TradeName).HasMaxLength(160);
            entity.Property(x => x.TaxId).HasMaxLength(18);
            entity.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(160).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.TaxId).HasMaxLength(18);
            entity.Property(x => x.Email).HasMaxLength(160);
            entity.Property(x => x.Phone).HasMaxLength(30);
            entity.HasIndex(x => x.Name);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.TaxId).HasMaxLength(18);
            entity.Property(x => x.Email).HasMaxLength(160);
            entity.Property(x => x.Phone).HasMaxLength(30);
            entity.HasIndex(x => x.Name);
        });

        modelBuilder.Entity<Revenue>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(80);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.GrossAmount).HasPrecision(18, 2);
            entity.Property(x => x.WithheldAmount).HasPrecision(18, 2);
            entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.FinancialCycle).WithOne(x => x.Revenue)
                .HasForeignKey<Revenue>(x => x.FinancialCycleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RevenueReceipt>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasOne(x => x.Revenue).WithMany(x => x.Receipts).HasForeignKey(x => x.RevenueId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Expense>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExpensePayment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasOne(x => x.Expense).WithMany(x => x.Payments).HasForeignKey(x => x.ExpenseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Professional>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.ContractType).HasMaxLength(40).IsRequired();
            entity.Property(x => x.TaxId).HasMaxLength(18);
            entity.Property(x => x.Email).HasMaxLength(160);
            entity.Property(x => x.Phone).HasMaxLength(30);
            entity.Property(x => x.PaymentDeadlineType).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<ProfessionalCompensationRule>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Type).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.MonthlyHours).HasPrecision(9, 2);
            entity.HasOne(x => x.Professional).WithMany(x => x.CompensationRules)
                .HasForeignKey(x => x.ProfessionalId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProfessionalClosing>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PaymentDeadlineDescription).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.ApprovedAmount).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.ProfessionalId, x.Year, x.Month }).IsUnique();
            entity.HasOne(x => x.Professional).WithMany().HasForeignKey(x => x.ProfessionalId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProfessionalClosingLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(12, 2);
            entity.Property(x => x.UnitAmount).HasPrecision(18, 2);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Justification).HasMaxLength(500);
            entity.HasOne(x => x.Closing).WithMany(x => x.Lines).HasForeignKey(x => x.ClosingId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProfessionalCompensationRule>().WithMany().HasForeignKey(x => x.CompensationRuleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProfessionalPayment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasOne(x => x.Closing).WithMany(x => x.Payments).HasForeignKey(x => x.ClosingId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InvoiceImport>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FileName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.PdfBytes).IsRequired();
            entity.Property(x => x.ExtractedText).IsRequired();
            entity.Property(x => x.PageCount);
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.ContentHash).IsUnique();
            entity.HasOne(x => x.Revenue).WithMany().HasForeignKey(x => x.RevenueId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<IdempotencyRecord>(entity =>
        {
            entity.HasKey(x => x.RequestId);
            entity.Property(x => x.ResourceType).HasMaxLength(40).IsRequired();
            entity.HasIndex(x => new { x.ResourceType, x.ResourceId });
        });

        modelBuilder.Entity<ClientContract>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(80);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.ReceiptRuleType).HasConversion<string>().HasMaxLength(30);
            entity.HasIndex(x => new { x.CompanyId, x.ClientId, x.Status });
            entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContractReceiptSchedule>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RuleType).HasConversion<string>().HasMaxLength(30);
            entity.HasIndex(x => new { x.ContractId, x.EffectiveFrom, x.EffectiveTo });
            entity.HasOne(x => x.Contract).WithMany(x => x.ReceiptSchedules)
                .HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContractLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.AmountType).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.FixedAmount).HasPrecision(18, 2);
            entity.Property(x => x.HourlyRate).HasPrecision(18, 2);
            entity.HasOne(x => x.Contract).WithMany(x => x.Lines).HasForeignKey(x => x.ContractId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Beneficiary>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            entity.HasOne(x => x.Professional).WithMany().HasForeignKey(x => x.ProfessionalId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DistributionRule>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.BaseType).HasConversion<string>().HasMaxLength(24);
            entity.Property(x => x.ConfigurationStatus).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.FormulaJson).HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");
            entity.Property(x => x.ParametersJson).IsRequired();
            entity.Property(x => x.PaymentDateType).HasConversion<string>().HasMaxLength(24);
            entity.HasIndex(x => new { x.ContractLineId, x.EffectiveFrom, x.EffectiveTo });
            entity.HasOne(x => x.ContractLine).WithMany(x => x.DistributionRules)
                .HasForeignKey(x => x.ContractLineId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Beneficiary).WithMany().HasForeignKey(x => x.BeneficiaryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.PayingContract).WithMany().HasForeignKey(x => x.PayingContractId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinancialCycle>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.ExpectedGrossAmount).HasPrecision(18, 2);
            entity.Property(x => x.CarryForwardBalanceApplied).HasPrecision(18, 2);
            entity.Property(x => x.OwnerRemainder).HasPrecision(18, 2);
            entity.Property(x => x.DeficitJustification).HasMaxLength(1000);
            entity.Property(x => x.RulesSnapshotJson).IsRequired();
            entity.HasIndex(x => new { x.ContractId, x.Competence, x.ReceiptScheduleId }).IsUnique();
            entity.HasIndex(x => new { x.CompanyId, x.Competence });
            entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Contract).WithMany().HasForeignKey(x => x.ContractId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ReceiptSchedule).WithMany().HasForeignKey(x => x.ReceiptScheduleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinancialCycleLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.LineNameSnapshot).HasMaxLength(160).IsRequired();
            entity.Property(x => x.AmountTypeSnapshot).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.QuantityOrHours).HasPrecision(18, 4);
            entity.Property(x => x.UnitRate).HasPrecision(18, 4);
            entity.Property(x => x.GrossAmount).HasPrecision(18, 2);
            entity.Property(x => x.InputValuesJson).IsRequired();
            entity.Property(x => x.CalculationSnapshotJson).IsRequired();
            entity.HasIndex(x => new { x.FinancialCycleId, x.ContractLineId }).IsUnique();
            entity.HasOne(x => x.FinancialCycle).WithMany(x => x.Lines)
                .HasForeignKey(x => x.FinancialCycleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ContractLine).WithMany().HasForeignKey(x => x.ContractLineId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CycleDistribution>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RuleNameSnapshot).HasMaxLength(160).IsRequired();
            entity.Property(x => x.ConfigurationStatus).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.FormulaSnapshotJson).HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");
            entity.Property(x => x.BaseValuesSnapshotJson).IsRequired();
            entity.Property(x => x.ExpectedAmount).HasPrecision(18, 2);
            entity.Property(x => x.AdjustedAmount).HasPrecision(18, 2);
            entity.Property(x => x.AdjustmentJustification).HasMaxLength(1000);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(x => new { x.PayingCycleId, x.PaymentDueDate });
            entity.HasOne(x => x.SourceCycle).WithMany(x => x.SourceDistributions)
                .HasForeignKey(x => x.SourceCycleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.PayingCycle).WithMany(x => x.PayingDistributions)
                .HasForeignKey(x => x.PayingCycleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.FinancialCycleLine).WithMany().HasForeignKey(x => x.FinancialCycleLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.DistributionRule).WithMany().HasForeignKey(x => x.DistributionRuleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Beneficiary).WithMany().HasForeignKey(x => x.BeneficiaryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CycleDistributionPayment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasOne(x => x.CycleDistribution).WithMany(x => x.Payments)
                .HasForeignKey(x => x.CycleDistributionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CycleExpenseAllocation>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AllocationType).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.InputValue).HasPrecision(18, 4);
            entity.Property(x => x.AllocatedAmount).HasPrecision(18, 2);
            entity.Property(x => x.RoundingAdjustment).HasPrecision(18, 2);
            entity.Property(x => x.Justification).HasMaxLength(1000);
            entity.HasIndex(x => new { x.ExpenseId, x.FinancialCycleId }).IsUnique();
            entity.HasOne(x => x.FinancialCycle).WithMany(x => x.ExpenseAllocations)
                .HasForeignKey(x => x.FinancialCycleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Expense).WithMany().HasForeignKey(x => x.ExpenseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CycleAuditEvent>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ActorDisplayName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(60).IsRequired();
            entity.Property(x => x.Justification).HasMaxLength(1000);
            entity.Property(x => x.BeforeSnapshotJson).HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");
            entity.Property(x => x.AfterSnapshotJson).HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");
            entity.HasIndex(x => new { x.FinancialCycleId, x.CreatedAt });
            entity.HasOne(x => x.FinancialCycle).WithMany(x => x.AuditEvents)
                .HasForeignKey(x => x.FinancialCycleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ActorUser).WithMany().HasForeignKey(x => x.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CashMovement>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
            entity.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
            entity.HasIndex(x => new { x.SourceType, x.SourceId }).IsUnique();
            entity.HasIndex(x => new { x.CompanyId, x.EffectiveDate });
            entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CompanyCashPolicy>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.CompanyId).IsUnique();
            entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LegacyPaymentImportReview>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.CandidateExpensePaymentIdsJson).IsRequired();
            entity.Property(x => x.DecisionJustification).HasMaxLength(1000);
            entity.HasIndex(x => x.ProfessionalPaymentId).IsUnique();
            entity.HasIndex(x => x.MatchedExpensePaymentId).IsUnique();
            entity.HasOne(x => x.ProfessionalPayment).WithMany().HasForeignKey(x => x.ProfessionalPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.MatchedExpensePayment).WithMany().HasForeignKey(x => x.MatchedExpensePaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ReviewedByUser).WithMany().HasForeignKey(x => x.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
