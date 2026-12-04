-- Test data for BackupFixture, loaded into a database created from the migrations.
-- 20 employees, 2,000 donors, 2,000 catalog items with their prices, 10,000 receipts with 5 donated food items each,
-- and text that is hard to copy (line breaks, tabs, backslashes, accents).

INSERT INTO users (email, display_name, role_id)
SELECT 'employee' || i || '@example.org', 'Employee ' || i, i % 4 + 1
FROM generate_series(1, 20) AS i;

INSERT INTO donors (id, name, search_name, type, business_central_code, city, notes)
SELECT md5('donor' || i)::uuid,
       'Donor ' || i,
       'donor ' || i,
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
-- The issued ones are inserted as Approved and issued once their lines are added, below, because the database refuses
-- any new line on a receipt that has a number.
INSERT INTO receipts (id, donor_id, total_amount, receipt_date, status)
SELECT md5('receipt' || r)::uuid,
       md5('donor' || ((r - 1) % 2000 + 1))::uuid,
       round((r * 37 % 100000) / 100.0, 2),
       DATE '2026-01-01' + r % 300,
       (ARRAY['Approved', 'Draft', 'PendingFinanceApproval', 'Approved'])[r % 4 + 1]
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

-- Issue one receipt in four: copy the description and date of its food items onto its lines, then give it its number
-- and freeze the donor's name and address on it, as the API does.
UPDATE receipt_items AS i
SET description = f.name, donation_date = f.donation_date
FROM food_items AS f
WHERE f.id = i.food_item_id
  AND i.receipt_id IN (SELECT md5('receipt' || r)::uuid FROM generate_series(4, 10000, 4) AS r);

UPDATE receipts AS rc
SET status = 'Issued',
    receipt_number = 'DEN_' || lpad((n.r / 4)::text, 6, '0'),
    issued_at = TIMESTAMPTZ '2026-11-01 12:00:00+00',
    donor_name = d.name,
    donor_address = d.address,
    donor_city = d.city,
    donor_province = d.province,
    donor_postal_code = d.postal_code
FROM generate_series(4, 10000, 4) AS n(r), donors AS d
WHERE rc.id = md5('receipt' || n.r)::uuid AND d.id = rc.donor_id;
