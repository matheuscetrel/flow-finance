using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlowFinance.Api.Migrations
{
    /// <inheritdoc />
    public partial class LegacyPaymentReviewDeduplication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "LegacyPaymentImportReviews",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MatchedExpensePaymentId",
                table: "LegacyPaymentImportReviews",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacyPaymentImportReviews_CompanyId",
                table: "LegacyPaymentImportReviews",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LegacyPaymentImportReviews_MatchedExpensePaymentId",
                table: "LegacyPaymentImportReviews",
                column: "MatchedExpensePaymentId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_LegacyPaymentImportReviews_Companies_CompanyId",
                table: "LegacyPaymentImportReviews",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LegacyPaymentImportReviews_ExpensePayments_MatchedExpensePaymentId",
                table: "LegacyPaymentImportReviews",
                column: "MatchedExpensePaymentId",
                principalTable: "ExpensePayments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LegacyPaymentImportReviews_Companies_CompanyId",
                table: "LegacyPaymentImportReviews");

            migrationBuilder.DropForeignKey(
                name: "FK_LegacyPaymentImportReviews_ExpensePayments_MatchedExpensePaymentId",
                table: "LegacyPaymentImportReviews");

            migrationBuilder.DropIndex(
                name: "IX_LegacyPaymentImportReviews_CompanyId",
                table: "LegacyPaymentImportReviews");

            migrationBuilder.DropIndex(
                name: "IX_LegacyPaymentImportReviews_MatchedExpensePaymentId",
                table: "LegacyPaymentImportReviews");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "LegacyPaymentImportReviews");

            migrationBuilder.DropColumn(
                name: "MatchedExpensePaymentId",
                table: "LegacyPaymentImportReviews");
        }
    }
}
