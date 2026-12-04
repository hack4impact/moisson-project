START TRANSACTION;
ALTER TABLE food_items ADD business_central_code character varying(50);

ALTER TABLE food_items ADD donation_import_id uuid;

ALTER TABLE food_items ADD price_effective_date date;

ALTER TABLE food_items ADD quality_percent numeric(5,2);

ALTER TABLE food_items ADD source_key character varying(120);

ALTER TABLE food_items ADD unit_price numeric(12,4);

ALTER TABLE food_items ADD value numeric(12,2);

CREATE TABLE donation_imports (
    id uuid NOT NULL DEFAULT (gen_random_uuid()),
    file_name character varying(255) NOT NULL,
    file_sha256 character(64) NOT NULL,
    document_number character varying(50) NOT NULL,
    donor_code character varying(50) NOT NULL,
    donor_id uuid,
    donation_date date NOT NULL,
    status character varying(30) NOT NULL,
    rows_read integer NOT NULL,
    rows_imported integer NOT NULL,
    rows_rejected integer NOT NULL,
    rows_already_imported integer NOT NULL,
    total_value numeric(14,2) NOT NULL,
    imported_by_user_id integer NOT NULL,
    imported_at timestamp with time zone NOT NULL DEFAULT (now()),
    CONSTRAINT pk_donation_imports PRIMARY KEY (id),
    CONSTRAINT ck_donation_imports_counts_add_up CHECK (rows_imported >= 0 AND rows_rejected >= 0 AND rows_already_imported >= 0 AND rows_read = rows_imported + rows_rejected + rows_already_imported),
    CONSTRAINT ck_donation_imports_document_number_not_empty CHECK (length(document_number) > 0),
    CONSTRAINT ck_donation_imports_donor_code_not_empty CHECK (length(donor_code) > 0),
    CONSTRAINT ck_donation_imports_file_name_not_empty CHECK (length(file_name) > 0),
    CONSTRAINT ck_donation_imports_file_sha256_format CHECK (file_sha256 ~ '^[0-9a-f]{64}$'),
    CONSTRAINT ck_donation_imports_status_valid CHECK (status IN ('Imported', 'ImportedWithErrors', 'NothingImported')),
    CONSTRAINT ck_donation_imports_total_value_not_negative CHECK (total_value >= 0),
    CONSTRAINT fk_donation_imports_donors_donor_id FOREIGN KEY (donor_id) REFERENCES donors (id) ON DELETE RESTRICT,
    CONSTRAINT fk_donation_imports_users_imported_by_user_id FOREIGN KEY (imported_by_user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE TABLE donation_import_errors (
    id uuid NOT NULL DEFAULT (gen_random_uuid()),
    donation_import_id uuid NOT NULL,
    row_number integer NOT NULL,
    code character varying(30) NOT NULL,
    message character varying(500) NOT NULL,
    business_central_code character varying(50),
    CONSTRAINT pk_donation_import_errors PRIMARY KEY (id),
    CONSTRAINT ck_donation_import_errors_code_valid CHECK (code IN ('ExcelError', 'NotAnItemLine', 'MissingItemCode', 'MissingQuantity', 'InvalidQuantity', 'NegativeQuantity', 'MissingUnit', 'MissingQuality', 'UnknownQuality', 'UnknownDonor', 'UnmappedItem', 'InactiveCatalogItem', 'UnitMismatch', 'NoPriceOnDate')),
    CONSTRAINT ck_donation_import_errors_message_not_empty CHECK (length(message) > 0),
    CONSTRAINT ck_donation_import_errors_row_number_positive CHECK (row_number >= 1),
    CONSTRAINT fk_donation_import_errors_donation_imports_donation_import_id FOREIGN KEY (donation_import_id) REFERENCES donation_imports (id) ON DELETE CASCADE
);

CREATE INDEX ix_food_items_donation_import_id ON food_items (donation_import_id);

CREATE UNIQUE INDEX ix_food_items_source_key ON food_items (source_key);

ALTER TABLE food_items ADD CONSTRAINT ck_food_items_frozen_value_complete CHECK ((unit_price IS NULL) = (price_effective_date IS NULL) AND (unit_price IS NULL) = (quality_percent IS NULL) AND (unit_price IS NULL) = (value IS NULL));

ALTER TABLE food_items ADD CONSTRAINT ck_food_items_imported_has_source_key CHECK ((donation_import_id IS NULL) = (source_key IS NULL));

ALTER TABLE food_items ADD CONSTRAINT ck_food_items_quality_percent_range CHECK (quality_percent BETWEEN 0 AND 100);

ALTER TABLE food_items ADD CONSTRAINT ck_food_items_unit_price_positive CHECK (unit_price > 0);

ALTER TABLE food_items ADD CONSTRAINT ck_food_items_value_not_negative CHECK (value >= 0);

CREATE INDEX ix_donation_import_errors_donation_import_id_row_number ON donation_import_errors (donation_import_id, row_number);

CREATE INDEX ix_donation_imports_donor_id ON donation_imports (donor_id);

CREATE INDEX ix_donation_imports_file_sha256 ON donation_imports (file_sha256);

CREATE INDEX ix_donation_imports_imported_at ON donation_imports (imported_at);

CREATE INDEX ix_donation_imports_imported_by_user_id ON donation_imports (imported_by_user_id);

ALTER TABLE food_items ADD CONSTRAINT fk_food_items_donation_imports_donation_import_id FOREIGN KEY (donation_import_id) REFERENCES donation_imports (id) ON DELETE RESTRICT;

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20261204063259_AddDonationImports', '10.0.13');

COMMIT;

