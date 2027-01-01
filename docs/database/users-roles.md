# Users and roles

These two tables control who can open the app and what each person is allowed to do. Every employee who uses the app has one account in the app, linked to their Microsoft work account, and one role that matches their department.

## Diagram

![Users and roles diagram](images/users-roles.png)

The diagram is generated from [users-roles.dbml](users-roles.dbml). To update it, paste the content of that file into [dbdiagram.io](https://dbdiagram.io).

## Tables

### roles

The list of roles available in the app. The five roles below are created automatically when the database is set up, so there is nothing to enter by hand.

| Role | What it can do |
| --- | --- |
| Philanthropy | Enter donations by hand or import them from Business Central, link a donation to a donor, manage donors, prepare a receipt, issue it once approved, generate the PDF |
| Supply Director | Approve or refuse a receipt (first level) |
| Finance | Approve or refuse a receipt (second level), view the history, export the data |
| Executive Director | Approve or refuse a receipt (third and last level), view the history |
| Admin | Everything above, plus manage accounts, the price grid and the quality percentages |

| Column | Meaning |
| --- | --- |
| id | Number that identifies the role (1 to 5) |
| code | Short name used by the app to check permissions. It never changes. |
| name | Name shown on screen |

### users

One row per employee who has been given access to the app.

| Column | Meaning |
| --- | --- |
| id | Number that identifies the user, assigned automatically |
| email | Microsoft work email of the employee. Two users cannot share the same email. |
| entra_object_id | Identifier of the employee's Microsoft account. It stays empty until the employee signs in for the first time. |
| display_name | Name shown in the app |
| role_id | The role of the employee (see the roles table) |
| is_active | Yes while the employee has access. Set to no when the admin removes access. |
| created_at | Date and time the access was given |
| updated_at | Date and time of the last change, empty if never changed |

The table also uses PostgreSQL's hidden `xmin` column as a version number: it changes on every update, so if two administrators edit the same account at the same time, the second save is refused instead of silently overwriting the first one. No column is added for this.

### user_account_changes

One row per change an administrator made to an account. Only the values the change touched are filled: for example, removing access only fills the two active columns.

| Column | Meaning |
| --- | --- |
| id | Identifier of the change, assigned automatically |
| user_id | The account that was changed |
| action | Created, Updated (name or email), RoleChanged, Deactivated or Reactivated |
| old_email / new_email | Email before and after the change |
| old_display_name / new_display_name | Name before and after the change |
| old_role_id / new_role_id | Role before and after the change (see the roles table) |
| old_is_active / new_is_active | Access before and after the change |
| changed_by_user_id | The administrator who made the change |
| changed_at | Date and time of the change |

The history keeps old emails and names, including those of employees who left, so it is always known who did what.

## How the tables are linked

Each user has exactly one role. A role can be given to many users. For example, several people in Finance all share the Finance role.

Passwords are not stored in the app. Employees sign in with their Microsoft work account, which stays managed by the IT team in Microsoft 365.

## Rules enforced by the database

1. A user must have a role, and that role must exist.
2. A role cannot be deleted while a user still has it.
3. Two users cannot have the same email or the same Microsoft account.
4. Emails are always stored in lowercase, so the same address cannot be entered twice with different capital letters.

## Life of an account

1. The admin adds the employee with their work email, name and role, from the Accounts screen.
2. The first time the employee signs in, the app links their Microsoft account to that row.
3. The admin can edit the name and email, and change the role at any time. A role change takes effect on the employee's next action.
4. When the admin removes access, the account is deactivated rather than deleted, so the history of who did what is kept. The employee is refused from their next action and sees the same message as someone who was never added. The admin can give the access back later.

Every change is written to user_account_changes with the admin who made it.

Two rules protect the app from being left without an administrator:
- An admin cannot change their own role or remove their own access.
- The last active admin cannot lose the role or be deactivated. An admin who has never signed in still counts as active.

The very first Admin account cannot be added from the app, since no admin exists yet. The [deployment](../hosting/deployment.md) creates it once, while the application has no account.

### Handing over the administrator role

When an administrator leaves, for example at the end of the project:
1. The leaving admin gives the Admin role to the person who takes over.
2. The new admin signs in once, so their account shows as linked. This confirms the email is right before the old admin loses access.
3. The new admin removes the access of the old admin.

The app cannot prevent the only admin from becoming unreachable, for example if they leave Moisson Montréal and IT closes their Microsoft account before they hand over. Their account still counts as an admin in the app, but nobody can sign in with it. The role then has to be given to someone else directly in the database, as for the very first admin. Keeping at least two active admins avoids this.

## Migration

| Item | Location |
| --- | --- |
| Entity Framework migration | [20261103000127_CreateUsersAndRoles](../../src/MoissonMontreal.Api/Data/Migrations/20261103000127_CreateUsersAndRoles.cs) |
| Equivalent SQL script | [0001_create_users_and_roles.sql](sql/0001_create_users_and_roles.sql) |
| Table settings | [UserConfiguration.cs](../../src/MoissonMontreal.Api/Data/Configurations/UserConfiguration.cs) and [RoleConfiguration.cs](../../src/MoissonMontreal.Api/Data/Configurations/RoleConfiguration.cs) |

The SQL script is generated from the migration with `dotnet ef migrations script 0 CreateUsersAndRoles --project src/MoissonMontreal.Api --output docs/database/sql/0001_create_users_and_roles.sql`. It can be run on an empty PostgreSQL database and records itself in the migration history, so Entity Framework will not apply it a second time.

### Account history

| Item | Location |
| --- | --- |
| Entity Framework migration | [20261204061822_AddUserAccountChanges](../../src/MoissonMontreal.Api/Data/Migrations/20261204061822_AddUserAccountChanges.cs) |
| Equivalent SQL script | [0013_add_user_account_changes.sql](sql/0013_add_user_account_changes.sql) |
| Table settings | [UserAccountChangeConfiguration.cs](../../src/MoissonMontreal.Api/Data/Configurations/UserAccountChangeConfiguration.cs) |

This migration adds the user_account_changes table. The version of users uses the system column `xmin`, so the SQL script adds no column to users.

The SQL script is generated from the migration with `dotnet ef migrations script AddDonorListSearch AddUserAccountChanges --project src/MoissonMontreal.Api --output docs/database/sql/0013_add_user_account_changes.sql`, and the byte order mark (BOM) at the start of the generated file is removed. It must be run after [0012_add_donor_list_search.sql](sql/0012_add_donor_list_search.sql).
