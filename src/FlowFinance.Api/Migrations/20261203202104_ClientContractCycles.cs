using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlowFinance.Api.Migrations
{
    /// <inheritdoc />
    public partial class ClientContractCycles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FinancialCycleId",
                table: "Revenues",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Beneficiaries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SupplierId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Active = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Beneficiaries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Beneficiaries_Professionals_ProfessionalId",
                        column: x => x.ProfessionalId,
                        principalTable: "Professionals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Beneficiaries_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompanyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    SourceType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    SourceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 240, nullable: false),
                    IsLegacy = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashMovements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashMovements_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClientContracts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompanyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClientId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Reference = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ReceiptRuleType = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    ReceiptBusinessDayNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    ReceiptDayOfMonth = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientContracts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClientContracts_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClientContracts_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyCashPolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompanyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CarryForwardBalance = table.Column<bool>(type: "INTEGER", nullable: false),
                    CycleGenerationStartCompetence = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyCashPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompanyCashPolicies_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyPaymentImportReviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProfessionalPaymentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CandidateExpensePaymentIdsJson = table.Column<string>(type: "TEXT", nullable: false),
                    DecisionJustification = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyPaymentImportReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegacyPaymentImportReviews_ProfessionalPayments_ProfessionalPaymentId",
                        column: x => x.ProfessionalPaymentId,
                        principalTable: "ProfessionalPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LegacyPaymentImportReviews_Users_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContractLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContractId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    AmountType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    FixedAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    HourlyRate = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    Active = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContractLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContractLines_ClientContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "ClientContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialCycles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompanyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContractId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Competence = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    ReceiptDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ExpectedGrossAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    CarryForwardBalanceApplied = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    OwnerRemainder = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    DeficitConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                    DeficitJustification = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    RulesSnapshotJson = table.Column<string>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    ReopenedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialCycles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinancialCycles_ClientContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "ClientContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialCycles_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DistributionRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContractLineId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BeneficiaryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PayingContractId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    BaseType = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    ConfigurationStatus = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FormulaJson = table.Column<string>(type: "TEXT", nullable: true),
                    ParametersJson = table.Column<string>(type: "TEXT", nullable: false),
                    OnlyWhenGrossIsPositive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CalculationOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    PaymentDateType = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    PaymentDayOfMonth = table.Column<int>(type: "INTEGER", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DistributionRules_Beneficiaries_BeneficiaryId",
                        column: x => x.BeneficiaryId,
                        principalTable: "Beneficiaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionRules_ClientContracts_PayingContractId",
                        column: x => x.PayingContractId,
                        principalTable: "ClientContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionRules_ContractLines_ContractLineId",
                        column: x => x.ContractLineId,
                        principalTable: "ContractLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CycleAuditEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FinancialCycleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ActorDisplayName = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Justification = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    BeforeSnapshotJson = table.Column<string>(type: "TEXT", nullable: true),
                    AfterSnapshotJson = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CycleAuditEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CycleAuditEvents_FinancialCycles_FinancialCycleId",
                        column: x => x.FinancialCycleId,
                        principalTable: "FinancialCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CycleAuditEvents_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CycleExpenseAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FinancialCycleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AllocationType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    InputValue = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    AllocatedAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    RoundingAdjustment = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Justification = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CycleExpenseAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CycleExpenseAllocations_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CycleExpenseAllocations_FinancialCycles_FinancialCycleId",
                        column: x => x.FinancialCycleId,
                        principalTable: "FinancialCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialCycleLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FinancialCycleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContractLineId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    AmountTypeSnapshot = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    QuantityOrHours = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    UnitRate = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    InputValuesJson = table.Column<string>(type: "TEXT", nullable: false),
                    CalculationSnapshotJson = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialCycleLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinancialCycleLines_ContractLines_ContractLineId",
                        column: x => x.ContractLineId,
                        principalTable: "ContractLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialCycleLines_FinancialCycles_FinancialCycleId",
                        column: x => x.FinancialCycleId,
                        principalTable: "FinancialCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CycleDistributions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceCycleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PayingCycleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FinancialCycleLineId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DistributionRuleId = table.Column<Guid>(type: "TEXT", nullable: true),
                    BeneficiaryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RuleNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    ConfigurationStatus = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FormulaSnapshotJson = table.Column<string>(type: "TEXT", nullable: true),
                    BaseValuesSnapshotJson = table.Column<string>(type: "TEXT", nullable: false),
                    ExpectedAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    AdjustedAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    AdjustmentJustification = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    PaymentDueDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CycleDistributions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CycleDistributions_Beneficiaries_BeneficiaryId",
                        column: x => x.BeneficiaryId,
                        principalTable: "Beneficiaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CycleDistributions_DistributionRules_DistributionRuleId",
                        column: x => x.DistributionRuleId,
                        principalTable: "DistributionRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CycleDistributions_FinancialCycleLines_FinancialCycleLineId",
                        column: x => x.FinancialCycleLineId,
                        principalTable: "FinancialCycleLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CycleDistributions_FinancialCycles_PayingCycleId",
                        column: x => x.PayingCycleId,
                        principalTable: "FinancialCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CycleDistributions_FinancialCycles_SourceCycleId",
                        column: x => x.SourceCycleId,
                        principalTable: "FinancialCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CycleDistributionPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CycleDistributionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CycleDistributionPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CycleDistributionPayments_CycleDistributions_CycleDistributionId",
                        column: x => x.CycleDistributionId,
                        principalTable: "CycleDistributions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Revenues_FinancialCycleId",
                table: "Revenues",
                column: "FinancialCycleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Beneficiaries_ProfessionalId",
                table: "Beneficiaries",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_Beneficiaries_SupplierId",
                table: "Beneficiaries",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_CompanyId_EffectiveDate",
                table: "CashMovements",
                columns: new[] { "CompanyId", "EffectiveDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_SourceType_SourceId",
                table: "CashMovements",
                columns: new[] { "SourceType", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClientContracts_ClientId",
                table: "ClientContracts",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_ClientContracts_CompanyId_ClientId_Status",
                table: "ClientContracts",
                columns: new[] { "CompanyId", "ClientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCashPolicies_CompanyId",
                table: "CompanyCashPolicies",
                column: "CompanyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContractLines_ContractId",
                table: "ContractLines",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleAuditEvents_ActorUserId",
                table: "CycleAuditEvents",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleAuditEvents_FinancialCycleId_CreatedAt",
                table: "CycleAuditEvents",
                columns: new[] { "FinancialCycleId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CycleDistributionPayments_CycleDistributionId",
                table: "CycleDistributionPayments",
                column: "CycleDistributionId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleDistributions_BeneficiaryId",
                table: "CycleDistributions",
                column: "BeneficiaryId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleDistributions_DistributionRuleId",
                table: "CycleDistributions",
                column: "DistributionRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleDistributions_FinancialCycleLineId",
                table: "CycleDistributions",
                column: "FinancialCycleLineId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleDistributions_PayingCycleId_PaymentDueDate",
                table: "CycleDistributions",
                columns: new[] { "PayingCycleId", "PaymentDueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CycleDistributions_SourceCycleId",
                table: "CycleDistributions",
                column: "SourceCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_CycleExpenseAllocations_ExpenseId_FinancialCycleId",
                table: "CycleExpenseAllocations",
                columns: new[] { "ExpenseId", "FinancialCycleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CycleExpenseAllocations_FinancialCycleId",
                table: "CycleExpenseAllocations",
                column: "FinancialCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_DistributionRules_BeneficiaryId",
                table: "DistributionRules",
                column: "BeneficiaryId");

            migrationBuilder.CreateIndex(
                name: "IX_DistributionRules_ContractLineId_EffectiveFrom_EffectiveTo",
                table: "DistributionRules",
                columns: new[] { "ContractLineId", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionRules_PayingContractId",
                table: "DistributionRules",
                column: "PayingContractId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialCycleLines_ContractLineId",
                table: "FinancialCycleLines",
                column: "ContractLineId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialCycleLines_FinancialCycleId_ContractLineId",
                table: "FinancialCycleLines",
                columns: new[] { "FinancialCycleId", "ContractLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialCycles_CompanyId_Competence",
                table: "FinancialCycles",
                columns: new[] { "CompanyId", "Competence" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialCycles_ContractId_Competence",
                table: "FinancialCycles",
                columns: new[] { "ContractId", "Competence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacyPaymentImportReviews_ProfessionalPaymentId",
                table: "LegacyPaymentImportReviews",
                column: "ProfessionalPaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacyPaymentImportReviews_ReviewedByUserId",
                table: "LegacyPaymentImportReviews",
                column: "ReviewedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Revenues_FinancialCycles_FinancialCycleId",
                table: "Revenues",
                column: "FinancialCycleId",
                principalTable: "FinancialCycles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Revenues_FinancialCycles_FinancialCycleId",
                table: "Revenues");

            migrationBuilder.DropTable(
                name: "CashMovements");

            migrationBuilder.DropTable(
                name: "CompanyCashPolicies");

            migrationBuilder.DropTable(
                name: "CycleAuditEvents");

            migrationBuilder.DropTable(
                name: "CycleDistributionPayments");

            migrationBuilder.DropTable(
                name: "CycleExpenseAllocations");

            migrationBuilder.DropTable(
                name: "LegacyPaymentImportReviews");

            migrationBuilder.DropTable(
                name: "CycleDistributions");

            migrationBuilder.DropTable(
                name: "DistributionRules");

            migrationBuilder.DropTable(
                name: "FinancialCycleLines");

            migrationBuilder.DropTable(
                name: "Beneficiaries");

            migrationBuilder.DropTable(
                name: "ContractLines");

            migrationBuilder.DropTable(
                name: "FinancialCycles");

            migrationBuilder.DropTable(
                name: "ClientContracts");

            migrationBuilder.DropIndex(
                name: "IX_Revenues_FinancialCycleId",
                table: "Revenues");

            migrationBuilder.DropColumn(
                name: "FinancialCycleId",
                table: "Revenues");
        }
    }
}
