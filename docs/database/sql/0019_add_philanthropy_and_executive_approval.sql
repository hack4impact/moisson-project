START TRANSACTION;
ALTER TABLE receipts DROP CONSTRAINT ck_receipts_status_valid;

ALTER TABLE receipt_status_changes DROP CONSTRAINT ck_receipt_status_changes_from_status_valid;

ALTER TABLE receipt_status_changes DROP CONSTRAINT ck_receipt_status_changes_to_status_valid;

UPDATE roles SET code = 'Philanthropy', name = 'Philanthropy'
WHERE id = 1;

INSERT INTO roles (id, code, name)
VALUES (5, 'ExecutiveDirector', 'Executive Director');

ALTER TABLE receipts ADD CONSTRAINT ck_receipts_status_valid CHECK (status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'PendingExecutiveApproval', 'Approved', 'Issued', 'Cancelled'));

ALTER TABLE receipt_status_changes ADD CONSTRAINT ck_receipt_status_changes_from_status_valid CHECK (from_status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'PendingExecutiveApproval', 'Approved', 'Issued', 'Cancelled'));

ALTER TABLE receipt_status_changes ADD CONSTRAINT ck_receipt_status_changes_to_status_valid CHECK (to_status IN ('Draft', 'PendingSupplyApproval', 'PendingFinanceApproval', 'PendingExecutiveApproval', 'Approved', 'Issued', 'Cancelled'));

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20270101232448_AddPhilanthropyAndExecutiveApproval', '10.0.13');

COMMIT;


