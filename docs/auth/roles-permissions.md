# Roles and permissions

Each employee who uses the app has one role, which matches their department. The role decides what the employee can see and do. This page lists the roles and what each one is allowed to do, as defined in the PRD and confirmed by Moisson Montréal.

## Who decides what

| Question | Who answers it |
| --- | --- |
| Who is this person? | Microsoft (Entra ID), when the employee signs in with their work account. See [entra-id.md](entra-id.md). |
| Can this person use the app, and with which role? | The app's admin, who adds the employee and gives them a role. See [users-roles.md](../database/users-roles.md). |
| Is this person allowed to do this action? | The API, on every request, by checking the role stored in the app. |

The check always happens on the server. Hiding a button in the desktop app is only a convenience: even if someone found a way around it, the API would still refuse the action.

## Departments and roles

| Department | Role in the app |
| --- | --- |
| Philanthropy | Philanthropy |
| Supply management | Supply Director |
| Finance | Finance |
| General management | Executive Director |
| Administration of the app | Admin |

The departments and the three approvals follow the PRD and the process confirmed by Moisson Montréal in December 2026. The admin chooses the role that matches the employee's department when they add them to the app. Roles that IT might set in Microsoft 365 are not used.

## What each role can do

| Role | What it can do |
| --- | --- |
| Philanthropy | Enter donations by hand or import them from Business Central, link a donation to a donor, manage donors, prepare a receipt, issue it once approved, generate the PDF to send it to the donor |
| Supply Director | Approve or refuse a receipt (first level) |
| Finance | Approve or refuse a receipt (second level), view the history, export the data |
| Executive Director | Approve or refuse a receipt (third and last level), view the history |
| Admin | Everything above, plus manage accounts, the price grid and the quality percentages |

## Permissions table

| Permission | Philanthropy | Supply Director | Finance | Executive Director | Admin |
| --- | :---: | :---: | :---: | :---: | :---: |
| Enter or import donations and link them to donors | ✓ | | | | ✓ |
| Manage donors | ✓ | | | | ✓ |
| Prepare, issue and generate receipts | ✓ | | | | ✓ |
| Approve or refuse a receipt (first level) | | ✓ | | | ✓ |
| Approve or refuse a receipt (second level) | | | ✓ | | ✓ |
| Approve or refuse a receipt (third level) | | | | ✓ | ✓ |
| View the history | | | ✓ | ✓ | ✓ |
| Export the data | | | ✓ | | ✓ |
| Manage accounts | | | | | ✓ |
| Manage the price grid | | | | | ✓ |
| Manage the quality percentages | | | | | ✓ |

Every role takes part in the life of a receipt (Philanthropy prepares it, three directors approve it, Philanthropy issues it and corrects it), so every employee with an active account can read the list and the detail of the receipts. "View the history" and "Export the data" are what the PRD gives to Finance: in the API, the export is the only one that needs its own permission.

## Navigation of each role

| Screen | Philanthropy | Supply Director | Finance | Executive Director | Admin |
| --- | :---: | :---: | :---: | :---: | :---: |
| Accueil, Donateurs, Historique, Demandes en cours, Grilles de prix | ✓ | ✓ | ✓ | ✓ | ✓ |
| + Nouveau don (import, matching, manual entry) | ✓ | | | | ✓ |
| Add or change a donor | ✓ | | | | ✓ |
| Correct a draft, submit, issue, cancel, replace, PDF | ✓ | | | | ✓ |
| Approve or refuse, first level | | ✓ | | | ✓ |
| Approve or refuse, second level | | | ✓ | | ✓ |
| Approve or refuse, third level | | | | ✓ | ✓ |
| Export to CSV | | | ✓ | | ✓ |
| Change the price grid and the percentages | | | | | ✓ |
| Comptes | | | | | ✓ |

```mermaid
flowchart LR
    Login[Connexion] --> Home[Accueil]
    Home --> Donors[Donateurs]
    Home --> History[Historique]
    Home --> Requests[Demandes en cours]
    Home --> Prices[Grilles de prix]
    Home -->|Philanthropy, Admin| NewDonation[Nouveau don]
    Home -->|Admin| Accounts[Comptes]
    NewDonation --> Receipt[Détail du don]
    Requests --> Receipt
    History --> Receipt
    Donors --> Receipt
```

## When access is refused

| Situation | What the API answers |
| --- | --- |
| The employee is not signed in, or their session expired | 401: the app asks them to sign in |
| The employee's role does not allow the action | 403: access refused |
| The employee signed in with Microsoft but was never added to the app | 403 for every action |
| The admin removed the employee's access | 403 for every action, even for a former Admin |
| The employee's account is already linked to another Microsoft account | 403 for every action |

The first time the employee uses the app after signing in, their Microsoft account is linked to the account the admin created with their email. After that, the app recognizes them by their Microsoft account, even if their email changes. An account whose access was removed can still be linked, but the API keeps refusing its actions.

If the employee's Microsoft account is recreated (for example, IT deleted and recreated it), the app no longer recognizes them and refuses all their actions. The app cannot reset this link yet (see Open points).

## For developers

### Protect an endpoint

Add the permission the action needs:

```csharp
[Authorize(Policy = Permissions.ApproveReceiptsLevel1)]
```

Use the constants in `Permissions`, never a role name. The roles allowed for each permission are decided in one place.

### Change who can do what

1. Update the table in `src/MoissonMontreal.Core/Authorization/Permissions.cs` (`AllowedRoles`).
2. Update the PRD table written in `tests/MoissonMontreal.Tests/Api/PermissionTests.cs` (`PrdPermissionsByRole`). It is kept separate on purpose, so a mistake in one of the two makes the tests fail.
3. Update the tables on this page.

### How it works

| Piece | Location | Role |
| --- | --- | --- |
| `RoleCodes` | `src/MoissonMontreal.Core/Authorization/` | The five role codes, the same as the `code` column of the `roles` table |
| `Permissions` | `src/MoissonMontreal.Core/Authorization/` | The permissions and the roles allowed for each one |
| `PermissionPolicies` | `src/MoissonMontreal.Api/Authorization/` | Creates one authorization policy per permission |
| `PermissionHandler` | `src/MoissonMontreal.Api/Authorization/` | Allows the request when the employee's role is in the list, otherwise the API answers 403 |
| `UserLookupService` | `src/MoissonMontreal.Api/Authorization/` | Finds the employee's active account in the `users` table and links it at the first permission check |

The default policy, set in `src/MoissonMontreal.Api/Program.cs`, also requires an active account with any role (`RoleCodes.All`). So an endpoint without a permission still refuses a deactivated or never-added employee.

Every endpoint reads the employee's account and role from the database, except `/health`. `api/me` returns the role, so the desktop app can show only what the employee is allowed to use.

The Microsoft account is linked by `UserLookupService`, called from `PermissionHandler`, the first time the employee calls any endpoint, usually `/api/me` right after signing in.

### Tests

`PermissionTests` checks every role against every permission, the 403 and 401 answers and the account link at the first permission check. These tests need Docker, since they use a PostgreSQL container.

## Open points

- With "Admin can do everything", the same Admin can approve a receipt at every level, as long as they did not prepare, correct or submit it (see [receipt-statuses.md](../database/receipt-statuses.md)).
- The app cannot reset the Microsoft link of an account yet (empty `entra_object_id`), for example when IT recreates an employee's Microsoft account. To discuss with the team: an action for this in the account management screen.
