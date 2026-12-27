# Personal information (Quebec Law 25)

What personal information the application holds, where it is and how it is protected. This page helps the person in charge of the protection of personal information at Moisson Montréal. It is not legal advice.

## What is kept

| Information | About | Where | Why |
| --- | --- | --- | --- |
| Name, address, phone, email, contact person, notes | Donors, some of whom are individuals | `donors` | Identify the donor and issue the receipt |
| Name and address at the time of issue | Donors | `receipts` | A tax receipt must stay as it was issued |
| Name, work email, role, Microsoft account identifier | Employees | `users` | Sign-in and permissions |
| Who prepared, corrected, approved, issued or cancelled, and when | Employees | `receipt_events`, `receipt_status_changes`, `donation_imports`, `prices` | Audit of the receipts |

No password is kept: Microsoft handles the sign-in. The app does not collect health information, a date of birth or a social insurance number. The notes of a donor are free text, so employees should not write sensitive information there.

## Where it is

The database is hosted by Supabase in Canada (Central). The API and the encrypted backups are hosted by Google Cloud in Montréal. Both are American companies, and the logs of Google Cloud can be kept outside Quebec, which the privacy impact assessment should consider. The sign-in goes through the existing Microsoft 365 of Moisson Montréal.

On the computers, the app keeps the Microsoft sign-in, encrypted by Windows for the current user. A PDF opened from the app goes to a temporary folder, emptied when the app starts and closes. A file saved by an employee is under their responsibility.

## How it is protected

- Every request requires a Microsoft account of the organization and an active account in the app. The API checks the role on each action.
- Connections are encrypted (HTTPS and TLS). Supabase and Google encrypt what they store.
- Backups are encrypted with a key that neither company has.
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
2. Keep the logs (30 days in Google Cloud) and note what happened, when, and whose information is concerned.
3. The person in charge evaluates the risk of serious injury. If there is one, they notify the Commission d'accès à l'information and the persons concerned.
4. Record the incident in the register of the organization.

## To decide by Moisson Montréal

- The person in charge of the protection of personal information, and how to reach them.
- How long receipts, donors without receipts, logs and backups are kept. Backups are kept 30 days for now.
- Whether a privacy impact assessment is needed before production.
