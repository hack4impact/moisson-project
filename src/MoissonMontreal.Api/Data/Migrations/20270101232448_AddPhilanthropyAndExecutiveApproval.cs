using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoissonMontreal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPhilanthropyAndExecutiveApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_receipts_status_valid",
                table: "receipts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_receipt_status_changes_from_status_valid",
                table: "receipt_status_changes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_receipt_status_changes_to_status_valid",
                table: "receipt_status_changes");

            migrationBuilder.UpdateData(
                table: "roles",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "code", "name" },
                values: new object[] { "Philanthropy", "Philanthropy" });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "code", "name" },
                values: new object[] { 5, "ExecutiveDirector", "Executive Director" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipts_status_valid",
                table: "receipts",
                sql: "status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'PendingExecutiveApproval', 'Approved', 'Issued', 'Cancelled')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipt_status_changes_from_status_valid",
                table: "receipt_status_changes",
                sql: "from_status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'PendingExecutiveApproval', 'Approved', 'Issued', 'Cancelled')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipt_status_changes_to_status_valid",
                table: "receipt_status_changes",
                sql: "to_status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'PendingExecutiveApproval', 'Approved', 'Issued', 'Cancelled')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_receipts_status_valid",
                table: "receipts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_receipt_status_changes_from_status_valid",
                table: "receipt_status_changes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_receipt_status_changes_to_status_valid",
                table: "receipt_status_changes");

            migrationBuilder.DeleteData(
                table: "roles",
                keyColumn: "id",
                keyValue: 5);

            migrationBuilder.UpdateData(
                table: "roles",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "code", "name" },
                values: new object[] { "Supply", "Supply" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipts_status_valid",
                table: "receipts",
                sql: "status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'Approved', 'Issued', 'Cancelled')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipt_status_changes_from_status_valid",
                table: "receipt_status_changes",
                sql: "from_status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'Approved', 'Issued', 'Cancelled')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipt_status_changes_to_status_valid",
                table: "receipt_status_changes",
                sql: "to_status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'Approved', 'Issued', 'Cancelled')");
        }
    }
}
