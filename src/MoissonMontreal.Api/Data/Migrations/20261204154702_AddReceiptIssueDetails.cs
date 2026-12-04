using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoissonMontreal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReceiptIssueDetails : Migration
    {
        /// <summary>
        /// Adds what is frozen on a receipt when it is issued, the advantage and the link to the receipt it replaces.
        /// Written by hand, keep them if this migration is regenerated:
        /// the receipts issued before this migration get the donor and the food items as they are now, and the date of their
        /// first issue (or their creation date when their history has none), and two triggers refuse any change to an issued
        /// receipt other than its cancellation.
        /// </summary>
        /// <param name="migrationBuilder">Builder used to describe the operations.</param>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "advantage_amount",
                table: "receipts",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "donor_address",
                table: "receipts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "donor_city",
                table: "receipts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "donor_name",
                table: "receipts",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "donor_postal_code",
                table: "receipts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "donor_province",
                table: "receipts",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "issued_at",
                table: "receipts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "replaces_receipt_id",
                table: "receipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "receipt_items",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "donation_date",
                table: "receipt_items",
                type: "date",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE receipts AS r
                SET issued_at = coalesce(
                        (SELECT min(c.changed_at) FROM receipt_status_changes AS c WHERE c.receipt_id = r.id AND c.to_status = 'Issued'),
                        r.created_at),
                    donor_name = d.name,
                    donor_address = d.address,
                    donor_city = d.city,
                    donor_province = d.province,
                    donor_postal_code = d.postal_code
                FROM donors AS d
                WHERE d.id = r.donor_id AND r.receipt_number IS NOT NULL;
                """);

            migrationBuilder.Sql("""
                UPDATE receipt_items AS i
                SET description = f.name,
                    donation_date = f.donation_date
                FROM food_items AS f, receipts AS r
                WHERE f.id = i.food_item_id AND r.id = i.receipt_id AND r.receipt_number IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_receipts_replaces_receipt_id",
                table: "receipts",
                column: "replaces_receipt_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipts_advantage_amount_range",
                table: "receipts",
                sql: "advantage_amount >= 0 AND (advantage_amount = 0 OR advantage_amount <= total_amount)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipts_issued_details_frozen",
                table: "receipts",
                sql: "receipt_number IS NULL OR (issued_at IS NOT NULL AND donor_name IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_receipts_replaces_another_receipt",
                table: "receipts",
                sql: "replaces_receipt_id <> id");

            migrationBuilder.AddForeignKey(
                name: "fk_receipts_receipts_replaces_receipt_id",
                table: "receipts",
                column: "replaces_receipt_id",
                principalTable: "receipts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(ReadOnlyTriggers);
        }

        /// <summary>
        /// Once a receipt has a number, it is never changed again: only its status can go from Issued to Cancelled, and the
        /// receipt_cancelled flag of its lines can only be turned on. It cannot be deleted, and no line can be added, removed,
        /// or moved to or from it.
        /// to_jsonb compares every column, so a column added later is protected too.
        /// </summary>
        private const string ReadOnlyTriggers = """
            CREATE FUNCTION refuse_change_to_issued_receipt() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF OLD.receipt_number IS NULL THEN
                    RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
                END IF;

                IF TG_OP = 'UPDATE'
                    AND (to_jsonb(NEW) - 'status') = (to_jsonb(OLD) - 'status')
                    AND (NEW.status = OLD.status OR (OLD.status = 'Issued' AND NEW.status = 'Cancelled')) THEN
                    RETURN NEW;
                END IF;

                RAISE EXCEPTION 'Receipt % is issued and cannot be changed. Cancel it and issue a replacement instead.', OLD.receipt_number
                    USING ERRCODE = 'integrity_constraint_violation', CONSTRAINT = 'tr_receipts_issued_read_only';
            END;
            $$;

            CREATE TRIGGER tr_receipts_issued_read_only
            BEFORE UPDATE OR DELETE ON receipts
            FOR EACH ROW EXECUTE FUNCTION refuse_change_to_issued_receipt();

            CREATE FUNCTION refuse_change_to_issued_receipt_item() RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE
                old_number text;
                new_number text;
            BEGIN
                IF TG_OP <> 'INSERT' THEN
                    SELECT receipt_number INTO old_number FROM receipts WHERE id = OLD.receipt_id;
                END IF;

                IF TG_OP <> 'DELETE' THEN
                    SELECT receipt_number INTO new_number FROM receipts WHERE id = NEW.receipt_id;
                END IF;

                IF old_number IS NULL AND new_number IS NULL THEN
                    RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
                END IF;

                IF TG_OP = 'UPDATE'
                    AND (to_jsonb(NEW) - 'receipt_cancelled') = (to_jsonb(OLD) - 'receipt_cancelled')
                    AND (NEW.receipt_cancelled OR NOT OLD.receipt_cancelled) THEN
                    RETURN NEW;
                END IF;

                RAISE EXCEPTION 'Receipt % is issued and its food items cannot be changed. Cancel it and issue a replacement instead.', coalesce(old_number, new_number)
                    USING ERRCODE = 'integrity_constraint_violation', CONSTRAINT = 'tr_receipt_items_issued_read_only';
            END;
            $$;

            CREATE TRIGGER tr_receipt_items_issued_read_only
            BEFORE INSERT OR UPDATE OR DELETE ON receipt_items
            FOR EACH ROW EXECUTE FUNCTION refuse_change_to_issued_receipt_item();
            """;

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_receipt_items_issued_read_only ON receipt_items;
                DROP FUNCTION refuse_change_to_issued_receipt_item();
                DROP TRIGGER tr_receipts_issued_read_only ON receipts;
                DROP FUNCTION refuse_change_to_issued_receipt();
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_receipts_receipts_replaces_receipt_id",
                table: "receipts");

            migrationBuilder.DropIndex(
                name: "ix_receipts_replaces_receipt_id",
                table: "receipts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_receipts_advantage_amount_range",
                table: "receipts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_receipts_issued_details_frozen",
                table: "receipts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_receipts_replaces_another_receipt",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "advantage_amount",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "donor_address",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "donor_city",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "donor_name",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "donor_postal_code",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "donor_province",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "issued_at",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "replaces_receipt_id",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "description",
                table: "receipt_items");

            migrationBuilder.DropColumn(
                name: "donation_date",
                table: "receipt_items");
        }
    }
}
