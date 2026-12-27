using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoissonMontreal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDonationImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "business_central_code",
                table: "food_items",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "donation_import_id",
                table: "food_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "price_effective_date",
                table: "food_items",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "quality_percent",
                table: "food_items",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_key",
                table: "food_items",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "unit_price",
                table: "food_items",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "value",
                table: "food_items",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "donation_imports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    file_sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    document_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    donor_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    donor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    donation_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    rows_read = table.Column<int>(type: "integer", nullable: false),
                    rows_imported = table.Column<int>(type: "integer", nullable: false),
                    rows_rejected = table.Column<int>(type: "integer", nullable: false),
                    rows_already_imported = table.Column<int>(type: "integer", nullable: false),
                    total_value = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    imported_by_user_id = table.Column<int>(type: "integer", nullable: false),
                    imported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_donation_imports", x => x.id);
                    table.CheckConstraint("ck_donation_imports_counts_add_up", "rows_imported >= 0 AND rows_rejected >= 0 AND rows_already_imported >= 0 AND rows_read = rows_imported + rows_rejected + rows_already_imported");
                    table.CheckConstraint("ck_donation_imports_document_number_not_empty", "length(document_number) > 0");
                    table.CheckConstraint("ck_donation_imports_donor_code_not_empty", "length(donor_code) > 0");
                    table.CheckConstraint("ck_donation_imports_file_name_not_empty", "length(file_name) > 0");
                    table.CheckConstraint("ck_donation_imports_file_sha256_format", "file_sha256 ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_donation_imports_status_valid", "status IN ('Imported', 'ImportedWithErrors', 'NothingImported')");
                    table.CheckConstraint("ck_donation_imports_total_value_not_negative", "total_value >= 0");
                    table.ForeignKey(
                        name: "fk_donation_imports_donors_donor_id",
                        column: x => x.donor_id,
                        principalTable: "donors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_donation_imports_users_imported_by_user_id",
                        column: x => x.imported_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "donation_import_errors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    donation_import_id = table.Column<Guid>(type: "uuid", nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    business_central_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_donation_import_errors", x => x.id);
                    table.CheckConstraint("ck_donation_import_errors_code_valid", "code IN ('ExcelError', 'NotAnItemLine', 'MissingItemCode', 'MissingQuantity', 'InvalidQuantity', 'NegativeQuantity', 'MissingUnit', 'MissingQuality', 'UnknownQuality', 'UnknownDonor', 'UnmappedItem', 'InactiveCatalogItem', 'UnitMismatch', 'NoPriceOnDate')");
                    table.CheckConstraint("ck_donation_import_errors_message_not_empty", "length(message) > 0");
                    table.CheckConstraint("ck_donation_import_errors_row_number_positive", "row_number >= 1");
                    table.ForeignKey(
                        name: "fk_donation_import_errors_donation_imports_donation_import_id",
                        column: x => x.donation_import_id,
                        principalTable: "donation_imports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_food_items_donation_import_id",
                table: "food_items",
                column: "donation_import_id");

            migrationBuilder.CreateIndex(
                name: "ix_food_items_source_key",
                table: "food_items",
                column: "source_key",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_food_items_frozen_value_complete",
                table: "food_items",
                sql: "(unit_price IS NULL) = (price_effective_date IS NULL) AND (unit_price IS NULL) = (quality_percent IS NULL) AND (unit_price IS NULL) = (value IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_food_items_imported_has_source_key",
                table: "food_items",
                sql: "(donation_import_id IS NULL) = (source_key IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_food_items_quality_percent_range",
                table: "food_items",
                sql: "quality_percent BETWEEN 0 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_food_items_unit_price_positive",
                table: "food_items",
                sql: "unit_price > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_food_items_value_not_negative",
                table: "food_items",
                sql: "value >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_donation_import_errors_donation_import_id_row_number",
                table: "donation_import_errors",
                columns: new[] { "donation_import_id", "row_number" });

            migrationBuilder.CreateIndex(
                name: "ix_donation_imports_donor_id",
                table: "donation_imports",
                column: "donor_id");

            migrationBuilder.CreateIndex(
                name: "ix_donation_imports_file_sha256",
                table: "donation_imports",
                column: "file_sha256");

            migrationBuilder.CreateIndex(
                name: "ix_donation_imports_imported_at",
                table: "donation_imports",
                column: "imported_at");

            migrationBuilder.CreateIndex(
                name: "ix_donation_imports_imported_by_user_id",
                table: "donation_imports",
                column: "imported_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_food_items_donation_imports_donation_import_id",
                table: "food_items",
                column: "donation_import_id",
                principalTable: "donation_imports",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_food_items_donation_imports_donation_import_id",
                table: "food_items");

            migrationBuilder.DropTable(
                name: "donation_import_errors");

            migrationBuilder.DropTable(
                name: "donation_imports");

            migrationBuilder.DropIndex(
                name: "ix_food_items_donation_import_id",
                table: "food_items");

            migrationBuilder.DropIndex(
                name: "ix_food_items_source_key",
                table: "food_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_food_items_frozen_value_complete",
                table: "food_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_food_items_imported_has_source_key",
                table: "food_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_food_items_quality_percent_range",
                table: "food_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_food_items_unit_price_positive",
                table: "food_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_food_items_value_not_negative",
                table: "food_items");

            migrationBuilder.DropColumn(
                name: "business_central_code",
                table: "food_items");

            migrationBuilder.DropColumn(
                name: "donation_import_id",
                table: "food_items");

            migrationBuilder.DropColumn(
                name: "price_effective_date",
                table: "food_items");

            migrationBuilder.DropColumn(
                name: "quality_percent",
                table: "food_items");

            migrationBuilder.DropColumn(
                name: "source_key",
                table: "food_items");

            migrationBuilder.DropColumn(
                name: "unit_price",
                table: "food_items");

            migrationBuilder.DropColumn(
                name: "value",
                table: "food_items");
        }
    }
}
