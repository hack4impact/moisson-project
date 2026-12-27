using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoissonMontreal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReceiptAuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "quality",
                table: "receipt_items",
                type: "character varying(1)",
                maxLength: 1,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_by_user_id",
                table: "prices",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "prices",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "donors",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "receipt_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    food_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    item_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    old_values = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    new_values = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_receipt_events", x => x.id);
                    table.CheckConstraint("ck_receipt_events_kind_valid", "kind IN ('Created', 'LineAdded', 'LineChanged', 'LineRemoved')");
                    table.CheckConstraint("ck_receipt_events_line_has_item", "kind = 'Created' OR item_name IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_receipt_events_receipts_receipt_id",
                        column: x => x.receipt_id,
                        principalTable: "receipts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_receipt_events_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_prices_created_by_user_id",
                table: "prices",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_receipt_events_receipt_id_occurred_at",
                table: "receipt_events",
                columns: new[] { "receipt_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_receipt_events_user_id",
                table: "receipt_events",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_prices_users_created_by_user_id",
                table: "prices",
                column: "created_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(AppendOnlyTriggers);
        }

        /// <summary>
        /// The audit log of a receipt is only added to: the database refuses to change or delete an entry, whoever asks.
        /// </summary>
        private const string AppendOnlyTriggers = """
            CREATE FUNCTION refuse_change_to_audit_log() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'The audit log cannot be changed: rows of % can only be added.', TG_TABLE_NAME
                    USING ERRCODE = 'integrity_constraint_violation', CONSTRAINT = TG_NAME;
            END;
            $$;

            CREATE TRIGGER tr_receipt_status_changes_append_only
            BEFORE UPDATE OR DELETE ON receipt_status_changes
            FOR EACH ROW EXECUTE FUNCTION refuse_change_to_audit_log();

            CREATE TRIGGER tr_receipt_events_append_only
            BEFORE UPDATE OR DELETE ON receipt_events
            FOR EACH ROW EXECUTE FUNCTION refuse_change_to_audit_log();
            """;

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_receipt_events_append_only ON receipt_events;
                DROP TRIGGER tr_receipt_status_changes_append_only ON receipt_status_changes;
                DROP FUNCTION refuse_change_to_audit_log();
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_prices_users_created_by_user_id",
                table: "prices");

            migrationBuilder.DropTable(
                name: "receipt_events");

            migrationBuilder.DropIndex(
                name: "ix_prices_created_by_user_id",
                table: "prices");

            migrationBuilder.DropColumn(
                name: "quality",
                table: "receipt_items");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "prices");

            migrationBuilder.DropColumn(
                name: "source",
                table: "prices");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "donors");
        }
    }
}
