# Price grid

These two tables hold the price grid: the types of food the app knows, and the price of one unit of each type over time. Each price has an effective date, so a past donation can always be valued at the price that applied on the day it was received.

## Diagram

![Price grid diagram](images/prices.png)

The diagram is generated from [prices.dbml](prices.dbml). To update it, paste the content of that file into [dbdiagram.io](https://dbdiagram.io).

The donors and food_items tables come from an earlier step. They are shown in the diagram because each donation links to its catalog item.

## Tables

### catalog_items

One row per type of food, such as bread or apples. A donation of bread and the next donation of bread are two different rows in food_items, but they share one catalog item, and so one price history.

- **id**: code that identifies the catalog item, assigned automatically
- **name**: name of the food. It cannot be empty.
- **category**: group the food belongs to, for example Boulangerie
- **business_central_code**: code of this food in Business Central. Two catalog items cannot share a code
- **unit**: unit used to count the food, such as kg or caisse
- **quality_class**: quality class of this food. It must be a class that exists
- **created_at**: date and time the item was added, stored in UTC
- **updated_at**: date and time of the last change, stored in UTC. Empty until the item is edited

The category, the Business Central code, the unit and the quality class are described in [Food catalog](catalog.md).

### prices

One row per price of a catalog item.

| Column | Meaning |
| --- | --- |
| id | Code that identifies the price, assigned automatically |
| catalog_item_id | The catalog item this price belongs to (see the catalog_items table) |
| unit_price | Price of one unit of the item, in dollars, with up to 4 decimal places. For example, $0.125 per kg. |
| effective_date | First day the price applies |
| created_at | Date and time the price was entered, stored in UTC |
| source | Where the price comes from, such as a price list. Optional. |
| created_by_user_id | The employee who entered the price. Empty for the prices entered before this was kept. |

### food_items

This migration adds one column to food_items, the table of donations:

| Column | Meaning |
| --- | --- |
| catalog_item_id | The catalog item this donation is (see the catalog_items table). It can stay empty until the donation is matched to the catalog. |

This is how a donation finds its price: through its catalog item, at its donation date. Two donations of bread are two rows in food_items that point to the same catalog item, and so to the same price history.

## How a price history works

A price is never replaced. When the price of an item changes, a new row is added with the date the new price starts. The earlier rows stay as they are.

For example, the price history of bread:

| effective_date | unit_price |
| --- | --- |
| 2026-11-01 | $4.00 |
| 2026-12-01 | $4.25 |
| 2027-01-01 | $3.90 |

The price that applies on a given day is the one with the latest effective date on or before that day:

| Donation received on | Price used |
| --- | --- |
| 2026-11-15 | $4.00 |
| 2026-12-01 | $4.25, since a price applies from its effective date itself |
| 2027-03-10 | $3.90 |
| 2026-10-20 | None, since it is before the first price. The app must show a clear error instead of guessing. |

### Looking up a price in the app

The app looks up the price for a date with `PriceService.GetPriceInEffectAsync` ([PriceService.cs](../../src/MoissonMontreal.Api/Pricing/PriceService.cs)). The rule itself is in `PriceHistory.FindPriceInEffect` ([PriceHistory.cs](../../src/MoissonMontreal.Core/Pricing/PriceHistory.cs)), so it is written in one place only.

| Situation | What the app does |
| --- | --- |
| A price applies on that day | Returns that price |
| The day is before the first price | Throws `PriceNotFoundException`, which gives the first effective date of the item |
| The item has no price at all | Throws `PriceNotFoundException`, with no first effective date |
| The catalog item does not exist | Throws `CatalogItemNotFoundException` |

The app never falls back to another price, such as the first or the closest one, so a donation is never valued with a wrong price.

The API exposes the same information:

| Request | Answer |
| --- | --- |
| `GET /api/catalog-items/{id}/prices` | 200 with every price of the item, oldest effective date first. The list is empty when the item has no price yet. 404 when the item does not exist. |
| `GET /api/catalog-items/{id}/prices/in-effect?date=2026-11-15` | 200 with the price in effect on that day. 404 with a clear message when the item does not exist or has no price on that day (the answer then includes `firstEffectiveDate`). 400 when the date is missing or is not a valid `yyyy-MM-dd` date. |

The admin changes the grid with these requests:

| Request | Answer |
| --- | --- |
| `POST /api/catalog-items/{id}/prices` | 201 with the new price. 400 when the price is not greater than 0 or has more than 4 decimals. 409 when the item already has a price that starts on this date. |
| `DELETE /api/catalog-items/{id}/prices/{priceId}` | 204. For a price entered by mistake: donations already valued and receipts keep their own copy. |
| `DELETE /api/catalog-items/{id}` | 204. Removes the item from the grid. Its row and its prices are kept, since past donations point to them. |
| `POST /api/catalog-items/{id}/restore` | 204. Puts a removed item back in the grid. |

Any employee with an active account can read the prices. Changing them requires "Manage the price grid".

## Prices on the grid and prices on receipts

The price is stored in two places on purpose, with two different roles:

- **prices** is the reference grid, maintained by the admin, with its full history.
- **receipt_items.unit_price** is a copy of the price taken when the receipt is calculated, so a receipt never changes after it is made. This is what the PRD calls a price "frozen in the transaction".

Adding a new price to the grid therefore never changes a receipt that already exists.

## Units and precision

- A price is for one unit of the catalog item, for example 1 kg or 1 case. Prices are per kilogram (issue #28): a donation in another unit cannot be valued.
- unit_price keeps 4 decimal places, the same as receipt_items.unit_price, so a price can be copied onto a receipt without losing anything.
- A price with more than 4 decimals is rounded half away from zero by the database. For example, $0.12345 is stored as $0.1235.
- The largest price allowed is $99,999,999.9999. A larger value is refused.

## How the tables are linked

1. Each price belongs to exactly one catalog item. A catalog item can have many prices.
2. Each donation (food_items) can point to one catalog item. A catalog item can be used by many donations.
3. Prices are not linked directly to donations or to receipts. A donation finds its price through its catalog item and its donation date, and a receipt keeps its own copy.

### What is still to come

The link from a donation to its catalog item exists, but nothing fills it in yet:

- Donations imported from Business Central will be matched to the catalog through the Business Central code, and an item that is not recognized will be matched by hand. The PRD describes this as "Import depuis Business Central" and "Correspondance BC ↔ grille". No issue covers it yet.
- Until a donation is matched, its catalog_item_id stays empty and the donation cannot be valued. The value calculation (#30) must show a clear error for an unmatched donation instead of guessing a price.
- Donations that existed before this migration start with an empty catalog_item_id.

## Rules enforced by the database

1. A price must belong to a catalog item that exists.
2. A catalog item cannot be deleted while it has prices or while a donation points to it, so a price history is never lost by accident.
3. A donation can only point to a catalog item that exists.
4. A catalog item can have only one price per effective date. Entering a second price for the same item and the same day is refused, even if the amount is the same.
5. Two different catalog items can each have a price that starts on the same day.
6. A price must be greater than $0.
7. A catalog item name cannot be empty.

## Rules left to the app

- **No overwriting.** The app always adds a new price row and never changes an existing one. The database itself does not block a change to a price row, so the API must not offer one.
- **Correcting a mistake.** A price entered on the wrong date or with the wrong amount can be deleted, since no other table points to it. Receipts keep their own copy, so deleting a price never changes a receipt.

## Dates and time zones

effective_date is a plain calendar date, with no time zone involved. It is compared with the date a donation was received, which is also a plain date, so a price that starts on December 1 applies to a donation received on December 1, whatever the time of day.

created_at is a precise moment, stored in UTC like every other date and time in the database.

## Migration

| Item | Location |
| --- | --- |
| Entity Framework migration | [20261110175320_CreateCatalogItemsAndPrices](../../src/MoissonMontreal.Api/Data/Migrations/20261110175320_CreateCatalogItemsAndPrices.cs) |
| Equivalent SQL script | [0004_create_catalog_items_and_prices.sql](sql/0004_create_catalog_items_and_prices.sql) |
| Table settings | [CatalogItemConfiguration.cs](../../src/MoissonMontreal.Api/Data/Configurations/CatalogItemConfiguration.cs), [PriceConfiguration.cs](../../src/MoissonMontreal.Api/Data/Configurations/PriceConfiguration.cs) and [FoodItemConfiguration.cs](../../src/MoissonMontreal.Api/Data/Configurations/FoodItemConfiguration.cs) |

The SQL script is generated from the migration with `dotnet ef migrations script CreateReceipts CreateCatalogItemsAndPrices --project src/MoissonMontreal.Api --output docs/database/sql/0004_create_catalog_items_and_prices.sql`. It must be run after the scripts 0001 to 0003. It records itself in the migration history, so Entity Framework will not apply it a second time.

The generated file starts with a UTF-8 byte order mark (BOM). Remove it before committing, for example with `sed -i '1s/^\xEF\xBB\xBF//' docs/database/sql/0004_create_catalog_items_and_prices.sql`.
