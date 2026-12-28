# Handover

Where everything is, how the application works, and what is left to decide.

## What the application does

Moisson Montréal receives food donations and issues official tax receipts. The application imports a donation from Business Central or records it by hand, calculates its value from the price grid and the quality of the food, has it approved twice, then issues the receipt as a PDF. Every step is recorded.

## Structure

| Folder | Content |
| --- | --- |
| `src/MoissonMontreal.Core` | Rules shared by the API and the app: calculation, receipt states, permissions, exchanged data |
| `src/MoissonMontreal.Api` | Central API (ASP.NET Core) and database (EF Core, PostgreSQL) |
| `src/MoissonMontreal.Desktop` | Windows app (Avalonia) |
| `tests` | Unit and integration tests |
| `infra` | Hosting, API image, backups |
| `installer` | Windows installer |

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
4. Merging to `main` deploys the API. A change of the app also needs a new [installer](deployment/installer.md).

The API and the app share exchanged data, so deploy the API first and keep it compatible with the installed version until every computer is updated.

## Before issuing real receipts

| What | Who |
| --- | --- |
| Google Cloud and Supabase accounts, card for Google Cloud, first deployment | Moisson Montréal and the team |
| Code-signing certificate | Moisson Montréal IT |
| Sign-in test with real accounts of each role | Moisson Montréal and the team |
| Official details of the organization, signatory and place of issue | Moisson Montréal |
| Mentions and layout of the receipt, checked against the CRA and Revenu Québec requirements | Moisson Montréal |
| First restore test | The team |
| Validation of the screens | Moisson Montréal |

## Decisions to confirm

The application works with these choices. Each one can be changed.

| Question | Current choice |
| --- | --- |
| Percentage of class B | 50 % by default, from 50 % to 75 %. The Admin can change it |
| Receipt number | `DEN_000001`, one sequence that never restarts |
| Donation worth $0 | Allowed, if it has at least one food item |
| Food received in two different years on one receipt | Allowed. The first and last days are printed |
| Two approvals by the same Admin | Allowed, if the Admin did not prepare, correct or submit the donation |
| How long data and backups are kept | Data without limit, backups 30 days |
