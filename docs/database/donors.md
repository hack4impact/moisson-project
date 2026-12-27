# Donor profiles

A donor is a person or an organization that gives food to Moisson Montréal. Donations are grouped by donor, totals are calculated per donor, and each tax receipt is issued to a donor. The profile holds what is needed to identify the donor and to print the tax receipt later.

## Diagram

![Donors diagram](images/donors.png)

The diagram is generated from [donors.dbml](donors.dbml). To update it, paste the content of that file into [dbdiagram.io](https://dbdiagram.io) and export the image.

## Tables

### donors

One row per donor. The table was created with the donations, and these columns complete the profile.

| Column | Meaning |
| --- | --- |
| id | Code that identifies the donor, assigned automatically |
| name | Full name of a person, or name of an organization |
| type | individual or organization. The two are named differently on a tax receipt |
| address | Street address, such as 123 rue Saint-Laurent |
| city | City, such as Montréal |
| province | Province, such as QC |
| postal_code | Postal code, such as H2X 1Y4 |
| contact_person | Person to contact at the donor |
| email | Email of the donor |
| phone | Phone number of the donor |
| notes | Free notes about the donor |
| business_central_code | Code of the donor in Business Central, used by the import. Empty if the donor has none |
| created_at | Date and time the donor was added, stored in UTC |
| updated_at | Date and time of the last change, stored in UTC. Empty until a field of the donor changes. Saving without any change keeps it as is |
| is_active | False when the donor is deactivated. A deactivated donor is hidden from the donor list unless asked for. True for every donor that existed before |
| search_name | The name in lowercase, without accents and with one space between words, such as helene tremblay for Hélène  Tremblay. The app computes it from the name, and the search reads it |

## Address on the receipt

The name, the street address, the city, the province and the postal code are what a tax receipt prints for the donor. **This is still to be confirmed with Nafissa.** There is no country column, since donors are in Canada.

## Required fields

The API refuses a donor without a name, a type, a street address, a city, a province or a postal code. It returns one message per field that has a problem. Every field is trimmed, an empty optional field is stored as empty (null), and an email must be a valid email address.

In the database, only the name and the type are required. The address columns can stay empty, so the donors that existed before this change and the donors brought in later by the Business Central import (#78) are not refused.

## Business Central code

Donors imported from Business Central keep their Business Central code. Two donors cannot share a code, and the comparison is exact, so `C-100` and `c-100` are two different codes. Many donors can have no code.

An email address must have a full domain, with a dot: `marie@exemple.org` is accepted and `marie@exemple` is refused, since it cannot receive mail from outside.

## Two employees editing the same donor

`GET /api/donors/{id}` returns a `version`, which `PUT /api/donors/{id}` must send back. If another employee saved the donor in the meantime, the version no longer matches: the API answers 409 with `code` set to `edited-meanwhile`, and nothing is saved. The app then offers to reload the donor. The version is the PostgreSQL system column xmin, so no column was added.

## Donor list and search

The list shows the donors one page at a time, so the app never loads every donor at once.

- A page holds 25 donors unless asked otherwise, and never more than 100. A larger page size is lowered to 100.
- The list is sorted by name unless asked otherwise. It can also be sorted by name in reverse, or by the date the donor was added. Two donors with the same name or date are always in the same order, so going through the pages never shows a donor twice or skips one.
- A page past the end of the list is empty, and still gives the number of donors and of pages.
- Deactivated donors are left out unless asked for.
- Each donor comes with its address, phone, contact person and email, shown in the list. The notes, the province and the postal code are only in the profile.

The search looks in the name of individuals and organizations. It ignores case, accents and extra spaces, and every word must be in the name, in any order: helene finds Hélène Roy, and tremblay jean finds Jean Tremblay. A word can match any part of the name, so lene also finds Hélène Roy. The characters %, _ and ' only match themselves, so a search never breaks and never returns every donor because of them.

The search reads the search_name column through the trigram index ix_donors_search_name, which keeps it fast as the list grows. This index needs the PostgreSQL extension pg_trgm. The migration creates it, but on Azure Database for PostgreSQL the extension must first be allowed by IT, by adding PG_TRGM to the azure.extensions server parameter.

## Rules enforced by the database

1. A name cannot be empty.
2. The type is individual or organization.
3. A Business Central code can belong to only one donor, and cannot be empty when it is set.
4. A donor is active unless deactivated, and must have a search name.
5. A donor cannot be deleted while they have food items or receipts.

## API

| Action | Request | Who can do it |
| --- | --- | --- |
| List and search donors | GET `api/donors` with `q`, `page`, `pageSize`, `sort` (`name`, `-name`, `createdAt` or `-createdAt`) and `includeInactive` | Any signed-in employee |
| View a donor | GET `api/donors/{id}` | Any signed-in employee |
| Create a donor | POST `api/donors` | ManageDonors: Supply, Supply Director and Admin |
| Edit a donor | PUT `api/donors/{id}` | ManageDonors: Supply, Supply Director and Admin |

- A donor id that does not exist returns 404, and so does a donor deleted while it is being edited.
- A missing or invalid field returns 400, with one message per field.
- A Business Central code that another donor already uses returns 409.
- In the list, a page below 1, a page size below 1 or an unknown sort returns 400, with one message per parameter.

The donor screens of the desktop app are temporary, until they are rebuilt with the component library (#75). The Donors page lists the donors with a search field and pages. Clicking a donor opens its profile, where it can be edited, and New donor opens an empty profile.

## Migrations

### Donor profile

| Item | Location |
| --- | --- |
| Entity Framework migration | [20261128005314_AddDonorProfile](../../src/MoissonMontreal.Api/Data/Migrations/20261128005314_AddDonorProfile.cs) |
| Equivalent SQL script | [0011_add_donor_profile.sql](sql/0011_add_donor_profile.sql) |
| Table settings | [DonorConfiguration.cs](../../src/MoissonMontreal.Api/Data/Configurations/DonorConfiguration.cs) |
| API | [DonorsController.cs](../../src/MoissonMontreal.Api/Controllers/DonorsController.cs) |
| Validation | [DonorValidator.cs](../../src/MoissonMontreal.Api/Donors/DonorValidator.cs) |

Donors that existed before this migration get the type organization, and their new columns stay empty. Check their type and complete their address by hand after the migration. The default of the type column is then removed, so a new donor must state its type. This step is written by hand in the migration. Keep it if the migration is ever regenerated.

Rolling the migration back removes the new columns and keeps the donors with their name, address, postal code and contact person.

The SQL script is generated from the migration with `dotnet ef migrations script AddReceiptNumbers AddDonorProfile --project src/MoissonMontreal.Api --output docs/database/sql/0011_add_donor_profile.sql`. It must be run after the scripts 0001 to 0010. It records itself in the migration history, so Entity Framework will not apply it a second time.

The generated file starts with a UTF-8 byte order mark (BOM). Remove it before committing, for example with `sed -i '1s/^\xEF\xBB\xBF//' docs/database/sql/0011_add_donor_profile.sql`.

### Donor list and search

| Item | Location |
| --- | --- |
| Entity Framework migration | [20261128222105_AddDonorListSearch](../../src/MoissonMontreal.Api/Data/Migrations/20261128222105_AddDonorListSearch.cs) |
| Equivalent SQL script | [0012_add_donor_list_search.sql](sql/0012_add_donor_list_search.sql) |
| Search name | [DonorSearch.cs](../../src/MoissonMontreal.Core/Donors/DonorSearch.cs) |

The migration creates the pg_trgm extension, adds is_active and search_name, and creates the index ix_donors_search_name. Every donor that existed before stays active. Their search name is computed in SQL the same way as the app does it, then the default of the column is removed, so a donor added without a search name is refused. This step is written by hand in the migration. Keep it if the migration is ever regenerated.

Rolling the migration back removes the two columns and the index, and keeps the donors.

The SQL script is generated with `dotnet ef migrations script AddDonorProfile AddDonorListSearch --project src/MoissonMontreal.Api --output docs/database/sql/0012_add_donor_list_search.sql`, and its BOM removed the same way. It must be run after the scripts 0001 to 0011.
