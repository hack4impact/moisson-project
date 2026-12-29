# Personal information (Quebec Law 25)

What personal information the application holds, where it is and how it is protected. This page helps the person in charge of the protection of personal information at Moisson Montréal. It is not legal advice.

## What is kept

| Information | About | Where | Why |
| --- | --- | --- | --- |
| Name, address, phone, email, contact person, notes | Donors, some of whom are individuals | `donors` | Identify the donor and issue the receipt |
| Name and address at the time of issue | Donors | `receipts` | A tax receipt must stay as it was issued |
| Name, work email, role, Microsoft account identifier | Employees | `users` | Sign-in and permissions |
| Signature | The person who signs the receipts | `receipt_signatures` | Printed on each issued receipt |
| Who prepared, corrected, approved, issued or cancelled, and when | Employees | `receipt_events`, `receipt_status_changes`, `donation_imports`, `prices` | Audit of the receipts |

No password is kept: Microsoft handles the sign-in. The app does not collect health information, a date of birth or a social insurance number. The notes of a donor are free text, so employees should not write sensitive information there.

## Where it is

The database is hosted by Supabase in Canada (Central), outside Quebec. The encrypted backups are kept in a private GitHub repository, outside Canada. Both are American companies, which the privacy impact assessment should consider. The sign-in goes through the existing Microsoft 365 of Moisson Montréal.

On the computers, the app keeps the Microsoft sign-in, encrypted by Windows for the current user, and the password of the database, encrypted by Windows and readable only by the service and the Windows administrators. A PDF opened from the app goes to a temporary folder, emptied when the app starts and closes. A file saved by an employee is under their responsibility.

## How it is protected

- Every request requires a Microsoft account of the organization and an active account in the app. The API checks the role on each action.
- Connections to the database are encrypted (TLS). Supabase encrypts what it stores.
- Backups are encrypted with a key that neither company has.
- The computers use a database account that cannot delete a receipt, a donor or an account. A Windows administrator, or an employee with an active account and technical knowledge, could still recover its password and read the data without going through the roles (see [deployment.md](../hosting/deployment.md#security-of-this-choice)).
- The history of a receipt cannot be changed or deleted, even by the API.
- The logs do not record the values sent to the database.

## Requests from a person

| Request | How |
| --- | --- |
| See their information | Open their profile in Donateurs, and their receipts |
| Correct it | Change the profile. An issued receipt is cancelled and replaced |
| Delete it | Not possible in the app. A donor with receipts must be kept as long as the law requires the receipts. Otherwise, a developer deletes the donor in the database |

## Incident

1. Remove the access of the account concerned in Comptes, and ask IT to block it in Microsoft 365.
2. If a computer is lost or stolen, [change the password of the computers](../hosting/deployment.md#changing-the-password-of-the-computers).
3. Keep the logs (Event Viewer of the computers, dashboard of Supabase) and note what happened, when, and whose information is concerned.
4. The person in charge evaluates the risk of serious injury. If there is one, they notify the Commission d'accès à l'information and the persons concerned.
5. Record the incident in the register of the organization.

## To decide by Moisson Montréal

- The person in charge of the protection of personal information, and how to reach them.
- How long receipts, donors without receipts, logs and backups are kept. Backups are kept 30 days for now.
- Whether the password of the database on each computer and the encrypted backups outside Canada are accepted.
- Whether a privacy impact assessment is needed before production.
