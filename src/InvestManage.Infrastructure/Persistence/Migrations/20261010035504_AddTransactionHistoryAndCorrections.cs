using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestManage.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTransactionHistoryAndCorrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Quantity_Positive",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_UnitPrice_Positive",
                table: "Transactions");

            migrationBuilder.AddColumn<decimal>(
                name: "Amount",
                table: "Transactions",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CorrectionReason",
                table: "Transactions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CorrectsTransactionId",
                table: "Transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE [Transactions] SET [Amount] = ROUND([Quantity] * [UnitPrice], 4);");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_CorrectsTransactionId",
                table: "Transactions",
                column: "CorrectsTransactionId",
                unique: true,
                filter: "[CorrectsTransactionId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Amount_NotNegative",
                table: "Transactions",
                sql: "[Amount] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Quantity_NotNegative",
                table: "Transactions",
                sql: "[Quantity] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_UnitPrice_NotNegative",
                table: "Transactions",
                sql: "[UnitPrice] >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Transactions_CorrectsTransactionId",
                table: "Transactions",
                column: "CorrectsTransactionId",
                principalTable: "Transactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Transactions_CorrectsTransactionId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_CorrectsTransactionId",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Amount_NotNegative",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Quantity_NotNegative",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_UnitPrice_NotNegative",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "Amount",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "CorrectionReason",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "CorrectsTransactionId",
                table: "Transactions");

        }
    }
}
