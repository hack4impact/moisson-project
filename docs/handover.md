# Handover

Where everything is, how the application works, and what is left to decide.

## What the application does

Moisson Montréal receives food donations and issues official tax receipts. The application imports a donation from Business Central or records it by hand, calculates its value from the price grid and the quality of the food, has it approved twice, then issues the receipt as a PDF. Every step is recorded.

## Structure

| Folder | Content |
| --- | --- |
| `src/MoissonMontreal.Core` | Rules shared by the API and the app: calculation, receipt states, permissions, exchanged data |
| `src/MoissonMontreal.Api` | API (ASP.NET Core), installed on each computer as a Windows service, and database (EF Core, PostgreSQL) |
| `src/MoissonMontreal.Desktop` | Windows app (Avalonia) |
| `tests` | Unit and integration tests |
| `infra` | Database backups |
| `installer` | Windows installer and database update |

The app never reads the database and calculates nothing: the API decides everything and checks every permission.

## Documentation

| Subject | Page |
| --- | --- |
| Employees: how to use the app (French) | [guide-utilisation.md](guides/guide-utilisation.md) |
| Admin: accounts, prices, percentages (French) | [guide-administration.md](guides/guide-administration.md) |
| Sign-in, roles and permissions | [entra-id.md](auth/entra-id.md), [roles-permissions.md](auth/roles-permissions.md) |
| Database | [schema.md](database/schema.md) |
| Imports, value and receipts | [donation-imports.md](database/donation-imports.md), [receipts.md](database/receipts.md), [receipt-statuses.md](database/receipt-statuses.md) |
| Receipt PDF | [tax-receipt-pdf.md](receipts/tax-receipt-pdf.md) |
| Hosting and backups | [deployment.md](hosting/deployment.md), [backup-restore.md](hosting/backup-restore.md) |
| Installer and signature | [installer.md](deployment/installer.md) |
| Personal information | [law-25.md](privacy/law-25.md) |
| Screens | [components.md](design/components.md) |

## Changing the application

1. Change the code and its tests, then run `dotnet test`.
2. For a change of the database, add a migration with its numbered SQL script in `docs/database/sql`, and update the schema pages. The tests compare them with the real database.
3. Open a pull request. The CI builds and tests it.
4. [Update the database, then install the new version](hosting/deployment.md#new-version) on every computer. The app and the API are always installed together, so they always match.

## Before issuing real receipts

| What | Who |
| --- | --- |
| Supabase account, private backup repository, first installation | Moisson Montréal and the team |
| Code-signing certificate | Moisson Montréal IT |
| Sign-in test with real accounts of each role | Moisson Montréal and the team |
| Confirmation of the official details printed on the receipts: exact legal name on file with the CRA, address, registration number, signatory and their agreement to have their signature printed | Moisson Montréal |
| Mentions and layout of the receipt, checked against the CRA and Revenu Québec requirements | Moisson Montréal |
| First restore test | The team |
| Acceptance of the [security of the installation](hosting/deployment.md#security-of-this-choice) | Moisson Montréal |
| Validation of the screens | Moisson Montréal |

## Decisions to confirm

The application works with these choices. Each one can be changed.

| Question | Current choice |
| --- | --- |
| Percentage of class B | 50 % by default, from 50 % to 75 %. The Admin can change it |
| Receipt number | `DEN_000001`, one sequence that never restarts |
| Donation worth $0 | Allowed, if it has at least one food item |
| Food received in two different years on one receipt | Allowed. The first and last days are printed |
| Several approvals by the same Admin | Allowed, if the Admin did not prepare, correct or submit the donation |
| Weight of a Business Central line in cases | The `Poids de la ligne` column, read as the total weight in kg |
| Business Central line without a quality | Refused, unless the employee chooses Bon or Moyen for these lines |
| Description printed on the receipt | « Denrées alimentaires », with no weight, price or quality |
| How long data and backups are kept | Data without limit, backups 30 days |
