START TRANSACTION;
ALTER TABLE donation_import_errors ADD description character varying(255);

ALTER TABLE donation_import_errors ADD unit character varying(20);

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20261204164838_AddImportErrorItemDetails', '10.0.13');

COMMIT;

