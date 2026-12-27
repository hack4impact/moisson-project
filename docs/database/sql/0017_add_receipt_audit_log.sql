START TRANSACTION;
ALTER TABLE receipt_items ADD quality character varying(1);

ALTER TABLE prices ADD created_by_user_id integer;

ALTER TABLE prices ADD source character varying(500);

CREATE TABLE receipt_events (
    id uuid NOT NULL DEFAULT (gen_random_uuid()),
    receipt_id uuid NOT NULL,
    kind character varying(20) NOT NULL,
    food_item_id uuid,
    item_name character varying(255),
    old_values character varying(100),
    new_values character varying(100),
    user_id integer NOT NULL,
    occurred_at timestamp with time zone NOT NULL DEFAULT (now()),
    CONSTRAINT pk_receipt_events PRIMARY KEY (id),
    CONSTRAINT ck_receipt_events_kind_valid CHECK (kind IN ('Created', 'LineAdded', 'LineChanged', 'LineRemoved')),
    CONSTRAINT ck_receipt_events_line_has_item CHECK (kind = 'Created' OR item_name IS NOT NULL),
    CONSTRAINT fk_receipt_events_receipts_receipt_id FOREIGN KEY (receipt_id) REFERENCES receipts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_receipt_events_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE INDEX ix_prices_created_by_user_id ON prices (created_by_user_id);

CREATE INDEX ix_receipt_events_receipt_id_occurred_at ON receipt_events (receipt_id, occurred_at);

CREATE INDEX ix_receipt_events_user_id ON receipt_events (user_id);

ALTER TABLE prices ADD CONSTRAINT fk_prices_users_created_by_user_id FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT;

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

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20261227012616_AddReceiptAuditLog', '10.0.13');

COMMIT;

