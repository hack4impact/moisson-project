# Database overview

This page explains what the receipt app stores and how the information fits together. It is written for everyone on the project, including people who do not write code.

The database has four parts:

| Part | Tables | What it holds |
| --- | --- | --- |
| Accounts | roles, users, user_account_changes | Who can use the app, what each person is allowed to do, and every change made to their access |
| Donations | donors, food_items, quality_classes, donation_imports, donation_import_errors | Who gave food, what they gave, when, in what condition, and which Business Central import brought it in |
| Tax receipts | receipts, receipt_items, receipt_status_changes, receipt_events, receipt_number_counters, receipt_signatures | The receipts given to donors, the value of each food item on them, every change of their status and of their content, their numbers and the signature printed on them |
| Price grid | catalog_items, prices, bc_item_mappings, bc_item_mapping_changes | The types of food the app knows, the price of each one over time, and which Business Central item each one values |

## Diagram

![Database diagram](images/schema.png)

How to read it:

- Each box is a table, which works like a spreadsheet: one row per record, one column per piece of information.
- A line between two boxes is a link. For example, the line between donors and receipts means that every receipt points to the donor who receives it.
- The boxes are grouped by part: Accounts, Donations, Tax receipts and Price grid.

The diagram is generated from [schema.dbml](schema.dbml). To update it, paste the content of that file into [dbdiagram.io](https://dbdiagram.io) and export the image.

## Tables

### roles

The five roles of the app: Philanthropy, Supply Director, Finance, Executive Director and Admin. A role decides what a person can see and do. For example, Finance gives the second approval on a receipt. The roles are created automatically and do not need to be entered by hand.

### users

One row per employee who has access to the app: their work email, their name, their role, and whether their access is still active. Employees sign in with their Microsoft work account, so no password is stored in the app. When someone leaves, the admin deactivates their access instead of deleting them, so the history of who did what is kept.

More detail: [Users and roles](users-roles.md).

### user_account_changes

The history of every change an administrator made to an account: added, name or email edited, role changed, access removed or given back. Each row keeps who made the change, when, and the values before and after it.

More detail: [Users and roles](users-roles.md).

### donors

The organizations and people who give food: name, type (individual or organization), street address, city, province, postal code, contact person, email, phone, notes and Business Central code. The name and the address are printed on the tax receipt. Two donors can have the same name, for example two branches of the same grocery chain, but two donors cannot share a Business Central code. A donor can be deactivated, which hides it from the donor list. Each donor also keeps its name without accents and in lowercase, which the search by name reads.

More detail: [Donor profiles](donors.md).

### food_items

The food given by a donor. Each row holds what the food is, the quantity and its unit (for example 12.50 kg), the date it was received, and its quality class (see quality_classes).

Every food item belongs to one donor and has one quality class. It can also point to its catalog item (see catalog_items), which gives its price. That link stays empty until the donation is matched to the catalog.

A donation imported from Business Central also keeps the price of one unit, the percentage and the value used when it was imported, so its value never changes if the price grid changes later, and the Business Central line it comes from, so the same line is never imported twice.

More detail: [Donation imports from Business Central](donation-imports.md).

### donation_imports

One row per import of a Business Central export: the file name and its checksum, the purchase order number, the donor, the date of the donation, who imported it and when, and the counts of the report (rows read, imported, rejected and already imported) with the total value imported.

More detail: [Donation imports from Business Central](donation-imports.md).

### donation_import_errors

The rows of an import that were rejected, each with its row number in the Excel file, an error code and a message that says what to fix. When the row could be read, the item code, description and unit are kept too, so the items that still need a mapping can be listed with their label.

More detail: [Donation imports from Business Central](donation-imports.md).

### quality_classes

The quality classes of donated food, and the share of the price kept for each one when a donation is valued. The class is set on each donation, not on the type of food, because the same food can be given in different conditions.

| Class | Name | Share of the price kept |
| --- | --- | --- |
| A | Grocery quality: comparable to what a grocery store sells | 100 % |
| B | Imperfect: has imperfections | Between 50 % and 75 %, a range set by the warehouse director. 50 % is applied by default. |
| C | Near expiry: close to its expiry date | 0 %, no value |

These initial values follow the PRD and are still to be confirmed with Nafissa.

More detail: [Quality classes](quality-classes.md).

### receipts

One row per tax receipt. It holds the donor who receives it, the total value in dollars and cents, the date of the receipt, its status (draft, waiting for the supply director, waiting for Finance, waiting for the executive director, approved, issued or cancelled) and, once issued, its number, such as DEN_000001.

More detail: [Receipts and their prices](receipts.md) and [Receipt statuses](receipt-statuses.md).

### receipt_items

The lines of a receipt, one per food item. Each line keeps a copy of everything used to value the item at the time: the quantity, the unit, the price of one unit and the quality percentage. If a food item or a price is changed later, receipts that already exist do not change.

More detail: [Receipts and their prices](receipts.md).

### receipt_status_changes

The history of each receipt: one row every time its status changes, for example when Finance approves it. Each row keeps the status before and after, the employee who made the change, the date and time, and the reason when the receipt is refused or cancelled. Rows are only added, never changed, so the history shows who did what.

More detail: [Receipt statuses](receipt-statuses.md).

### receipt_events

The other half of the history of a receipt: who prepared it, and every food item added, corrected or taken off before it was issued. Each row keeps the employee, the date and time, and the quantity, class and percentage before and after. Like the status changes, rows are only added: the database refuses to change or delete them.

More detail: [Receipts and their prices](receipts.md).

### receipt_number_counters

The last receipt number given, one row per series. There is a single series for now: DEN, for food donations. When a receipt is issued, this row is locked and increased by one, so two receipts issued at the same time never get the same number, and a number is never skipped.

More detail: [Receipt statuses](receipt-statuses.md#receipt-numbers).

### receipt_signatures

The signature printed on the issued receipts. A row is added when the signatory changes, and a receipt keeps the signature that was current when it was issued. The app can only read this table.

More detail: [Tax receipt PDF](../receipts/tax-receipt-pdf.md).

### catalog_items

The types of food the app knows, such as bread or apples. A donation of bread and the next donation of bread are two different food items, but they share the same catalog item, and so the same price. Each catalog item has a name, a category, a unique Business Central code, a unit and a quality class.

More detail: [Food catalog](catalog.md) and [Price grid](prices.md).

### bc_item_mappings

The remembered match between an item code from the Business Central donation export and the catalog item whose price values it. A person confirms each mapping once, and the next imports reuse it without asking again. A code can only have one mapping. When the catalog item is no longer active, the mapping must be reviewed.

More detail: [Food catalog](catalog.md).

### bc_item_mapping_changes

The history of every mapping created, changed or deleted, with who did it and when. It keeps a copy of the code instead of a link, so the history stays after a mapping is deleted.

More detail: [Food catalog](catalog.md).

### prices

The price of one unit of each catalog item, and the date from which it applies. Prices are never replaced: when a price changes, a new row is added with a new effective date, and the earlier prices stay. That way, a past donation can always be valued at the price that applied on the day it was received.

More detail: [Price grid](prices.md).

## How a receipt is valued

The value of each line is:

quantity × price of one unit × quality percentage

The total of the receipt is the sum of its lines. For example, a bakery gives 12.50 kg of bread in grade B and 3 cases of apples in grade A:

| Item | Quantity | Price of one unit | Quality | Value |
| --- | --- | --- | --- | --- |
| Bread | 12.50 kg | $4.00 | 75 % | $37.50 |
| Apples | 3 cases | $2.49 | 100 % | $7.47 |
| Total | | | | $44.97 |

Each line is rounded to the cent, and an amount exactly halfway, such as $0.225, is rounded up to $0.23. The total is the sum of the rounded lines, so it always matches the detail shown on screen.

## How the information is protected

The database itself refuses anything that would break these rules, even if there were a mistake in the app.

**No duplicate receipts**
- A food item can be on only one receipt that is not cancelled, so the same donation cannot get two valid tax receipts. Once a receipt is cancelled, its food items can go on a new receipt, and the cancelled receipt keeps its lines.
- The same food item cannot appear twice on one receipt.

**One price per day**
- A catalog item can have many prices over time, but only one price can start on a given day.

**The right donor**
- A receipt can only list food given by its own donor.
- A receipt and a food item always belong to a donor that exists.

**Nothing in use can be deleted**
- A donor cannot be deleted while they have food items or receipts.
- A food item cannot be deleted while it is on a receipt.
- A role cannot be deleted while someone has it.
- A catalog item cannot be deleted while it has prices or while a donation points to it.
- A quality class cannot be deleted while a food item or a catalog item uses it.

**Exact amounts**
- All amounts are stored as exact decimal numbers, so no cent is lost along the way.
- Quality percentages are exact decimal numbers with 2 decimal places, such as 62.50 %, never approximate numbers.
- Prices keep up to 4 decimal places, so a price such as $0.125 per kg is stored exactly.
- Totals and line values are in dollars and cents.

**Valid values**
- A quantity and a price must be greater than zero.
- A quality percentage must be between 0 and 100.
- A food item and a catalog item must have a quality class that exists.
- A quality class keeps a default percentage within its own range, and the range stays between 0 % and 100 %.
- Two quality classes cannot have the same code or the same name, and a code is one capital letter from A to Z.
- A receipt total cannot be negative.
- Donor names, food names, catalog item names, categories, Business Central codes and units cannot be empty.
- Two catalog items cannot have the same Business Central code.
- A donor is an individual or an organization.
- Two donors cannot have the same Business Central code, and a donor's code cannot be empty when it is set.

**Donation imports**
- A line of a Business Central export can become only one donation, even if the file is imported twice or two files overlap.
- An imported donation keeps its price, percentage and value together: all of them or none.
- The counts of an import always add up: rows read = imported + rejected + already imported.

**Receipt numbers**
- Two receipts cannot have the same number.
- An issued receipt always has a number, and a receipt that was never issued has none.
- A number is DEN_ followed by 6 digits, such as DEN_000001.

**Receipt statuses**
- A receipt and each change in its history can only have one of the six known statuses.
- A change in the history must go from one status to a different one.
- Refusing or cancelling a receipt requires a reason, and a reason cannot be empty.
- A receipt cannot be deleted once its status has changed, and an employee cannot be deleted once they changed a status, so the history is never lost.

**Accounts**
- Two employees cannot have the same email or the same Microsoft account.
- Emails are stored in lowercase, so the same address cannot be entered twice with different capital letters.

## Dates and times

- **Dates without a time** are stored as plain calendar dates, with no time zone involved. This covers the date a donation was received, the date of a receipt and the date a price starts to apply.
- **The date of a receipt** is set automatically to the current date in Montreal. It decides the tax year. A receipt made on December 31 at 8 p.m. is dated December 31, even though it is already January 1 in universal time.
- **Moments with a time**, such as when an account or a receipt was created, are stored in universal time (UTC) and shown in Montreal time.

## Not built yet

These parts of the project are planned in their own issues and will add tables later:

| Feature | Issue |
| --- | --- |
| Price lookup by date | #25 |
| Calculation of a donation's value | #30 |
| Replacement receipts, linked to the receipt they cancel | To plan |
| PDF receipt | #40 |


## Words used on this page

| Word | Meaning |
| --- | --- |
| Table | A list of records of the same kind, like a spreadsheet tab |
| Column | One piece of information kept for every record, like a spreadsheet column |
| Link | A column that points to a record in another table, such as the donor of a receipt |
| UTC | Universal time, the same everywhere in the world. Montreal is 4 or 5 hours behind it. |

## For developers

Each table comes from one of these migrations:

| Tables | Migration | SQL script | Detailed page |
| --- | --- | --- | --- |
| roles, users | [20261103000127_CreateUsersAndRoles](../../src/MoissonMontreal.Api/Data/Migrations/20261103000127_CreateUsersAndRoles.cs) | [0001_create_users_and_roles.sql](sql/0001_create_users_and_roles.sql) | [users-roles.md](users-roles.md) |
| donors, food_items | [20261105163138_CreateDonorsAndFoodItems](../../src/MoissonMontreal.Api/Data/Migrations/20261105163138_CreateDonorsAndFoodItems.cs) | [0002_create_donors_and_food_items.sql](sql/0002_create_donors_and_food_items.sql) | This page |
| receipts, receipt_items | [20261107041912_CreateReceipts](../../src/MoissonMontreal.Api/Data/Migrations/20261107041912_CreateReceipts.cs) | [0003_create_receipts.sql](sql/0003_create_receipts.sql) | [receipts.md](receipts.md) |
| catalog_items, prices | [20261110175320_CreateCatalogItemsAndPrices](../../src/MoissonMontreal.Api/Data/Migrations/20261110175320_CreateCatalogItemsAndPrices.cs) | [0004_create_catalog_items_and_prices.sql](sql/0004_create_catalog_items_and_prices.sql) | [prices.md](prices.md) |
| quality_classes | [20261112060008_CreateQualityClasses](../../src/MoissonMontreal.Api/Data/Migrations/20261112060008_CreateQualityClasses.cs) | [0005_create_quality_classes.sql](sql/0005_create_quality_classes.sql) | [quality-classes.md](quality-classes.md) |
| catalog item details | [20261117040905_AddCatalogItemDetails](../../src/MoissonMontreal.Api/Data/Migrations/20261117040905_AddCatalogItemDetails.cs) | [0006_add_catalog_item_details.sql](sql/0006_add_catalog_item_details.sql) | [catalog.md](catalog.md) |
| receipt status, receipt_status_changes | [20261127052039_AddReceiptStatus](../../src/MoissonMontreal.Api/Data/Migrations/20261127052039_AddReceiptStatus.cs) | [0009_add_receipt_status.sql](sql/0009_add_receipt_status.sql) | [receipts.md](receipts.md) |
| receipt number, receipt_number_counters | [20261127053347_AddReceiptNumbers](../../src/MoissonMontreal.Api/Data/Migrations/20261127053347_AddReceiptNumbers.cs) | [0010_add_receipt_numbers.sql](sql/0010_add_receipt_numbers.sql) | [receipts.md](receipts.md) |
| donor profile | [20261128005314_AddDonorProfile](../../src/MoissonMontreal.Api/Data/Migrations/20261128005314_AddDonorProfile.cs) | [0011_add_donor_profile.sql](sql/0011_add_donor_profile.sql) | [donors.md](donors.md) |
| donor list and search | [20261128222105_AddDonorListSearch](../../src/MoissonMontreal.Api/Data/Migrations/20261128222105_AddDonorListSearch.cs) | [0012_add_donor_list_search.sql](sql/0012_add_donor_list_search.sql) | [donors.md](donors.md) |
| user_account_changes | [20261204061822_AddUserAccountChanges](../../src/MoissonMontreal.Api/Data/Migrations/20261204061822_AddUserAccountChanges.cs) | [0013_add_user_account_changes.sql](sql/0013_add_user_account_changes.sql) | [users-roles.md](users-roles.md) |
| donation_imports, donation_import_errors, frozen value of food_items | [20261204063259_AddDonationImports](../../src/MoissonMontreal.Api/Data/Migrations/20261204063259_AddDonationImports.cs) | [0014_add_donation_imports.sql](sql/0014_add_donation_imports.sql) | [donation-imports.md](donation-imports.md) |
| receipt details frozen at issue, replacement of a receipt | [20261204154702_AddReceiptIssueDetails](../../src/MoissonMontreal.Api/Data/Migrations/20261204154702_AddReceiptIssueDetails.cs) | [0015_add_receipt_issue_details.sql](sql/0015_add_receipt_issue_details.sql) | [receipts.md](receipts.md) |
| Item description and unit of donation_import_errors | [20261204164838_AddImportErrorItemDetails](../../src/MoissonMontreal.Api/Data/Migrations/20261204164838_AddImportErrorItemDetails.cs) | [0016_add_import_error_item_details.sql](sql/0016_add_import_error_item_details.sql) | [donation-imports.md](donation-imports.md) |
| receipt_events, append-only history, source of a price | [20261227012616_AddReceiptAuditLog](../../src/MoissonMontreal.Api/Data/Migrations/20261227012616_AddReceiptAuditLog.cs) | [0017_add_receipt_audit_log.sql](sql/0017_add_receipt_audit_log.sql) | [receipts.md](receipts.md) |
| receipt_signatures | [20261229205111_AddReceiptSignatures](../../src/MoissonMontreal.Api/Data/Migrations/20261229205111_AddReceiptSignatures.cs) | [0018_add_receipt_signatures.sql](sql/0018_add_receipt_signatures.sql) | [tax-receipt-pdf.md](../receipts/tax-receipt-pdf.md) |
| roles, receipts and receipt_status_changes (philanthropy and third approval) | [20270101232448_AddPhilanthropyAndExecutiveApproval](../../src/MoissonMontreal.Api/Data/Migrations/20270101232448_AddPhilanthropyAndExecutiveApproval.cs) | [0019_add_philanthropy_and_executive_approval.sql](sql/0019_add_philanthropy_and_executive_approval.sql) | [receipt-statuses.md](receipt-statuses.md) |

The SQL scripts must be run in order on an empty database.

Every date and time is converted to UTC before it is written, by [UtcDateTimeOffsetConverter.cs](../../src/MoissonMontreal.Api/Data/UtcDateTimeOffsetConverter.cs), which [MoissonDbContext.cs](../../src/MoissonMontreal.Api/Data/MoissonDbContext.cs) applies to every DateTimeOffset column.

The tests in [SchemaDiagramTests.cs](../../tests/MoissonMontreal.Tests/Docs/SchemaDiagramTests.cs) build an empty database from the migrations and check that every .dbml file in this folder matches it exactly: tables, columns, types, defaults, keys, indexes, checks, links and the roles data. Defaults and checks are compared by their full expression, after PostgreSQL rewrites the diagram's version in its own spelling. dbdiagram.io cannot draw a partial index (an index with a WHERE condition), so its condition goes at the start of the index note, as Partial index where `condition`, which the tests read and compare with the database. An index on an expression cannot be described yet, so the tests fail if a migration adds one. Run them with `dotnet test --filter "FullyQualifiedName~MoissonMontreal.Tests.Docs"`. When a migration changes the schema, update [schema.dbml](schema.dbml), the .dbml of that part, and the images.
