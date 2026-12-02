-- Test data for BackupFixture, loaded into a database created from the migrations.
-- 20 employees, 2,000 donors, 2,000 catalog items with their prices, 10,000 receipts with 5 donated food items each,
-- and text that is hard to copy (line breaks, tabs, backslashes, accents).

INSERT INTO users (email, display_name, role_id)
SELECT 'employee' || i || '@example.org', 'Employee ' || i, i % 4 + 1
FROM generate_series(1, 20) AS i;

INSERT INTO donors (id, name, type, business_central_code, city, notes)
SELECT md5('donor' || i)::uuid,
       'Donor ' || i,
       CASE WHEN i % 3 = 0 THEN 'individual' ELSE 'organization' END,
       'D' || lpad(i::text, 6, '0'),
       'Montréal',
       CASE i % 4 WHEN 0 THEN E'Line one\nLine two' WHEN 1 THEN E'Tab\there' WHEN 2 THEN E'Back\\slash' ELSE E'\\.' END
FROM generate_series(1, 2000) AS i;

INSERT INTO catalog_items (id, name, business_central_code, category, unit, quality_class)
SELECT md5('catalog' || i)::uuid, 'Article ' || i, 'BC' || lpad(i::text, 7, '0'), 'Category ' || i % 20, 'kg',
       (ARRAY['A', 'B', 'C', NULL])[i % 4 + 1]
FROM generate_series(1, 2000) AS i;

INSERT INTO prices (catalog_item_id, unit_price, effective_date)
SELECT md5('catalog' || i)::uuid, round((i % 500 + 1) / 100.0 + 0.99, 2), DATE '2026-01-01'
FROM generate_series(1, 2000) AS i;

INSERT INTO bc_item_mappings (business_central_code, catalog_item_id, confirmed_by_user_id, confirmed_at)
SELECT 'BCX' || i, md5('catalog' || i)::uuid, (SELECT min(id) FROM users), TIMESTAMPTZ '2026-01-01 12:00:00+00'
FROM generate_series(1, 500) AS i;

INSERT INTO bc_item_mapping_changes (business_central_code, action, new_catalog_item_id, changed_by_user_id)
SELECT 'BCX' || i, 'Created', md5('catalog' || i)::uuid, (SELECT min(id) FROM users)
FROM generate_series(1, 500) AS i;

-- One receipt in four is issued and gets a receipt number; the others are at an earlier status.
INSERT INTO receipts (id, donor_id, total_amount, receipt_date, status, receipt_number)
SELECT md5('receipt' || r)::uuid,
       md5('donor' || ((r - 1) % 2000 + 1))::uuid,
       round((r * 37 % 100000) / 100.0, 2),
       DATE '2026-01-01' + r % 300,
       (ARRAY['Issued', 'Draft', 'PendingFinanceApproval', 'Approved'])[r % 4 + 1],
       CASE WHEN r % 4 = 0 THEN 'DEN_' || lpad((r / 4)::text, 6, '0') END
FROM generate_series(1, 10000) AS r;

UPDATE receipt_number_counters SET last_number = 2500 WHERE series = 'DEN';

INSERT INTO receipt_status_changes (receipt_id, from_status, to_status, changed_by_user_id)
SELECT md5('receipt' || r)::uuid, 'Approved', 'Issued', (SELECT min(id) FROM users)
FROM generate_series(4, 10000, 4) AS r;

-- Food item f belongs to receipt (f - 1) / 5 + 1, so it has the same donor as its receipt.
INSERT INTO food_items (id, donor_id, name, quantity, unit, donation_date, quality, catalog_item_id)
SELECT md5('food' || f)::uuid,
       md5('donor' || ((f - 1) / 5 % 2000 + 1))::uuid,
       'Food ' || f,
       f % 50 + 0.5,
       'kg',
       DATE '2026-01-01' + f % 300,
       (ARRAY['A', 'B', 'C'])[f % 3 + 1],
       md5('catalog' || (f % 2000 + 1))::uuid
FROM generate_series(1, 50000) AS f;

INSERT INTO receipt_items (receipt_id, food_item_id, donor_id, quantity, unit, unit_price, quality_percent)
SELECT md5('receipt' || ((f - 1) / 5 + 1))::uuid,
       md5('food' || f)::uuid,
       md5('donor' || ((f - 1) / 5 % 2000 + 1))::uuid,
       f % 50 + 0.5,
       'kg',
       round((f % 500 + 1) / 100.0 + 0.99, 2),
       (ARRAY[100, 50, 0])[f % 3 + 1]
FROM generate_series(1, 50000) AS f;
