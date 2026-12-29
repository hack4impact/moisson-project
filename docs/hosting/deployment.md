# Hosting and deployment

There is no application server. Each computer runs its own copy of the API, in the background, and all of them share one PostgreSQL database hosted by Supabase in Canada (Central).

```mermaid
flowchart LR
    subgraph Computer[Each computer]
        App[Desktop app] -->|localhost| Api[API<br/>Windows service]
    end
    App -->|sign-in| Entra[Microsoft Entra ID]
    Api -->|TLS| Db[(PostgreSQL<br/>Supabase)]
    Api -->|first sign-in| Function[Function computer-password<br/>Supabase]
    Function --> Db
    Backup[Daily backup<br/>private GitHub repository] --> Db
```

The [installer](../deployment/installer.md) adds the app and the service. The service answers only to its own computer and starts with Windows.

Nobody types the password of the database. When an employee signs in on a new computer, the service sends their Microsoft token to the function `computer-password` of Supabase. The function checks that the token comes from Moisson Montréal and that the employee has an active account, then returns the password, which the service saves. The service asks again by itself after the password was changed.

## Security of this choice

The password of the database is on every computer. This was accepted because the application is used by employees of Moisson Montréal, on their computers. What limits the risk:

- The password is encrypted by Windows, in a file that only the service and the Windows administrators can read. It is never in the installer or in GitHub.
- The computers use the account `moisson_app`. It cannot change the structure of the database, delete a receipt, a donor or an account, or rewrite the history. The account that can, `postgres`, is only used to update the database.
- The API still checks the Microsoft account and the role on each action.

- The function gives the password only to an active account of the application.

An administrator of a computer, or an employee with an active account and technical knowledge, can recover the password and then read the donors or change data without going through the roles. If a computer is lost or stolen, or if such a person leaves, [change the password](#changing-the-password-of-the-computers).

## Cost and limits

The expected cost is 0 $, and no card is needed.

| Limit of the Supabase free plan | What it means |
| --- | --- |
| Paused after 7 days with little activity | The daily backup reads the database, which should prevent it. Supabase sends an email before a pause, and the project is restored from its dashboard |
| 500 MB | About 40 MB for 10,000 receipts. The size is in the dashboard |
| No backups | The [daily backup](backup-restore.md) is the only one |

If one of these limits becomes a problem, the Pro plan removes the pause, without any change to the application. The database can also move to another PostgreSQL server.

## First installation

Needs a Windows computer with the [.NET 10 SDK](https://dotnet.microsoft.com/download) and this repository. Create the accounts with a shared email of Moisson Montréal, never with the account of one person, and keep the passwords in the Vaultwarden of the project.

1. **Supabase**: create a project in **Canada (Central)**. Turn off **Data API**: the app does not use it, and it would open the tables to the Internet. The script of step 3 also removes its access to the tables.
2. **Settings**: copy `installer/settings.example.json` to `installer/settings.json` and fill it. This file is not in Git.
   - `DatabaseHost` and `ProjectReference`: in Supabase, **Connect**, **Session pooler**. The reference is the part of the user after `postgres.`.
   - `ReceiptIssuer`: official details printed on the receipts. Until they are complete, the API refuses to issue a receipt and names what is missing.
3. **Database**: create the tables, the account of the computers and the first Admin:
   ```powershell
   ./installer/update-database.ps1 -FirstAdminEmail <work email> -NewApplicationPassword -SignatureImage <signature.png>
   ```
   The script asks for the password of the `postgres` account. The new password of `moisson_app` is then in the clipboard: save it in Vaultwarden.
4. **Function**: publish the function that connects the computers. The first command opens the browser to sign in to Supabase.
   ```powershell
   npx supabase login
   npx supabase functions deploy computer-password --workdir infra --use-api --project-ref <ProjectReference>
   ```
5. **Installer**: [build it](../deployment/installer.md), then install it on each computer. The computer is connected at the first sign-in.
6. **Backup**: [set up the daily backup](backup-restore.md#in-production).

The first Admin signs in, then adds the others in Comptes.

## New version

1. Update the database: `./installer/update-database.ps1`. Without a change of the database, it does nothing.
2. Build the installer with a higher version and install it on every computer. The password is kept.

A computer whose version does not match the database refuses to work and tells the employee, so nobody saves data with old rules. Plan the update outside working hours when the database changes. Migrations only go forward: to return to an earlier version after a change of the database, restore a backup.

When the signatory changes, run `./installer/update-database.ps1 -SignatureImage <signature.png>`, and change their name and title in `ReceiptIssuer`. The receipts already issued keep their signature image.

A change of `ReceiptIssuer` also needs a new installer on every computer. Otherwise two computers could print different details.

## Changing the password of the computers

1. Run `./installer/update-database.ps1 -NewApplicationPassword`. The old password stops working for new connections, and each computer gets the new one at its next use.
2. Change the secret `DATABASE_PASSWORD` of the backup.

The password of `postgres` is changed in Supabase, under **Database**, **Settings**. No computer uses it.

## When something does not work

| Message or place | Meaning |
| --- | --- |
| « Le service de l'application ne répond pas » | The Windows service `MoissonMontreal` is stopped |
| « Ce poste n'a pas pu se connecter… » | The computer has no Internet, or the function `computer-password` does not answer. Its logs are in Supabase, **Edge Functions** |
| « Une nouvelle version de l'application est requise » | The database was updated and this computer was not |
| « La base de données n'est pas à jour… » | This computer was updated and the database was not |
| « La base de données ne répond pas » | No Internet, or a paused Supabase project |
| <http://127.0.0.1:5297/health> on the computer | `Healthy` when the service reaches the database |
| Event Viewer, **Windows Logs**, **Application**, source `MoissonMontreal.Api` | Errors of the service |

## Tested and not tested

The tests run the API with the limited account, and the CI installs the application, connects it to a PostgreSQL and removes it. On the real Supabase project, the tables were created on 2026-12-28, and the API and one encrypted backup worked with the limited account. An installed computer on this database, a real Microsoft sign-in and a restore remain to be tested.
