using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlowFinance.Api.Migrations
{
    /// <inheritdoc />
    public partial class ContractReceiptSchedules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FinancialCycles_ContractId_Competence",
                table: "FinancialCycles");

            migrationBuilder.AddColumn<Guid>(
                name: "ReceiptScheduleId",
                table: "FinancialCycles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContractReceiptSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContractId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RuleType = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    BusinessDayNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    DayOfMonth = table.Column<int>(type: "INTEGER", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContractReceiptSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContractReceiptSchedules_ClientContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "ClientContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO ContractReceiptSchedules
                    (Id, ContractId, RuleType, BusinessDayNumber, DayOfMonth, EffectiveFrom, EffectiveTo, CreatedAt)
                SELECT Id, Id, ReceiptRuleType, ReceiptBusinessDayNumber, ReceiptDayOfMonth, EffectiveFrom, EffectiveTo, CreatedAt
                FROM ClientContracts;

                UPDATE FinancialCycles
                SET ReceiptScheduleId = ContractId
                WHERE ReceiptScheduleId IS NULL
                    AND EXISTS (
                        SELECT 1
                        FROM ContractReceiptSchedules
                        WHERE ContractReceiptSchedules.ContractId = FinancialCycles.ContractId
                    );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialCycles_ContractId_Competence_ReceiptScheduleId",
                table: "FinancialCycles",
                columns: new[] { "ContractId", "Competence", "ReceiptScheduleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialCycles_ReceiptScheduleId",
                table: "FinancialCycles",
                column: "ReceiptScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_ContractReceiptSchedules_ContractId_EffectiveFrom_EffectiveTo",
                table: "ContractReceiptSchedules",
                columns: new[] { "ContractId", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.AddForeignKey(
                name: "FK_FinancialCycles_ContractReceiptSchedules_ReceiptScheduleId",
                table: "FinancialCycles",
                column: "ReceiptScheduleId",
                principalTable: "ContractReceiptSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FinancialCycles_ContractReceiptSchedules_ReceiptScheduleId",
                table: "FinancialCycles");

            migrationBuilder.DropTable(
                name: "ContractReceiptSchedules");

            migrationBuilder.DropIndex(
                name: "IX_FinancialCycles_ContractId_Competence_ReceiptScheduleId",
                table: "FinancialCycles");

            migrationBuilder.DropIndex(
                name: "IX_FinancialCycles_ReceiptScheduleId",
                table: "FinancialCycles");

            migrationBuilder.DropColumn(
                name: "ReceiptScheduleId",
                table: "FinancialCycles");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialCycles_ContractId_Competence",
                table: "FinancialCycles",
                columns: new[] { "ContractId", "Competence" },
                unique: true);
        }
    }
}
