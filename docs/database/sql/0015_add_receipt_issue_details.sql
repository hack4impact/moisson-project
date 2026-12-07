START TRANSACTION;
ALTER TABLE receipts ADD advantage_amount numeric(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE receipts ADD donor_address text;

ALTER TABLE receipts ADD donor_city character varying(100);

ALTER TABLE receipts ADD donor_name character varying(255);

ALTER TABLE receipts ADD donor_postal_code character varying(20);

ALTER TABLE receipts ADD donor_province character varying(50);

ALTER TABLE receipts ADD issued_at timestamp with time zone;

ALTER TABLE receipts ADD replaces_receipt_id uuid;

ALTER TABLE receipt_items ADD description character varying(255);

ALTER TABLE receipt_items ADD donation_date date;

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

UPDATE receipt_items AS i
SET description = f.name,
    donation_date = f.donation_date
FROM food_items AS f, receipts AS r
WHERE f.id = i.food_item_id AND r.id = i.receipt_id AND r.receipt_number IS NOT NULL;

CREATE UNIQUE INDEX ix_receipts_replaces_receipt_id ON receipts (replaces_receipt_id);

ALTER TABLE receipts ADD CONSTRAINT ck_receipts_advantage_amount_range CHECK (advantage_amount >= 0 AND (advantage_amount = 0 OR advantage_amount <= total_amount));

ALTER TABLE receipts ADD CONSTRAINT ck_receipts_issued_details_frozen CHECK (receipt_number IS NULL OR (issued_at IS NOT NULL AND donor_name IS NOT NULL));

ALTER TABLE receipts ADD CONSTRAINT ck_receipts_replaces_another_receipt CHECK (replaces_receipt_id <> id);

ALTER TABLE receipts ADD CONSTRAINT fk_receipts_receipts_replaces_receipt_id FOREIGN KEY (replaces_receipt_id) REFERENCES receipts (id) ON DELETE RESTRICT;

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

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20261204154702_AddReceiptIssueDetails', '10.0.13');

COMMIT;

