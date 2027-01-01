# Receipt statuses

A tax receipt goes through several steps before it reaches the donor: Philanthropy prepares it, the supply director approves it, Finance approves it, the executive director approves it, then Philanthropy issues it and sends it to the donor. This page lists the statuses of a receipt, the changes allowed between them, and who can make each change.

The API refuses any change that is not on this page. Hiding a button in the desktop app is only a convenience: the check always happens on the server.

## Diagram

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> PendingSupplyApproval: Submit
    PendingSupplyApproval --> PendingFinanceApproval: ApproveLevel1
    PendingSupplyApproval --> Draft: RefuseLevel1 (reason required)
    PendingFinanceApproval --> PendingExecutiveApproval: ApproveLevel2
    PendingFinanceApproval --> Draft: RefuseLevel2 (reason required)
    PendingExecutiveApproval --> Approved: ApproveLevel3
    PendingExecutiveApproval --> Draft: RefuseLevel3 (reason required)
    Approved --> Issued: Issue
    Draft --> Cancelled: Cancel (reason required)
    PendingSupplyApproval --> Cancelled: Cancel (reason required)
    PendingFinanceApproval --> Cancelled: Cancel (reason required)
    PendingExecutiveApproval --> Cancelled: Cancel (reason required)
    Approved --> Cancelled: Cancel (reason required)
    Issued --> Cancelled: Cancel (reason required)
    Cancelled --> [*]
```

GitHub draws this diagram directly. To edit it elsewhere, paste the block into [mermaid.live](https://mermaid.live).

## Statuses

| Status | Meaning |
| --- | --- |
| Draft | Philanthropy is preparing the receipt. Every new receipt starts here, and a refused receipt comes back here to be corrected. |
| PendingSupplyApproval | Submitted, waiting for the supply director (first level) |
| PendingFinanceApproval | Approved at the first level, waiting for Finance (second level) |
| PendingExecutiveApproval | Approved at the second level, waiting for the executive director (third level) |
| Approved | Approved at the three levels, ready to be issued |
| Issued | Sent to the donor. It does not change anymore, except to be cancelled. |
| Cancelled | Cancelled, with a reason. No change is possible after this. |

## Allowed changes

| Action | From | To | Who can do it | Reason |
| --- | --- | --- | --- | --- |
| Submit | Draft | PendingSupplyApproval | Philanthropy, Admin | |
| ApproveLevel1 | PendingSupplyApproval | PendingFinanceApproval | Supply Director, Admin | |
| RefuseLevel1 | PendingSupplyApproval | Draft | Supply Director, Admin | Required |
| ApproveLevel2 | PendingFinanceApproval | PendingExecutiveApproval | Finance, Admin | |
| RefuseLevel2 | PendingFinanceApproval | Draft | Finance, Admin | Required |
| ApproveLevel3 | PendingExecutiveApproval | Approved | Executive Director, Admin | |
| RefuseLevel3 | PendingExecutiveApproval | Draft | Executive Director, Admin | Required |
| Issue | Approved | Issued | Philanthropy, Admin | |
| Cancel | Any status except Cancelled (a replacement: only once issued, see rule 7) | Cancelled | Philanthropy, Admin | Required |

The roles come from the permissions in [roles-permissions.md](../auth/roles-permissions.md): preparing, issuing and cancelling need "Prepare, issue and generate receipts", and each approval level needs its own permission.

## Rules

1. Only the changes listed above are allowed. For example, a draft cannot be issued, and an issued receipt cannot go back to draft.
2. An employee who prepared, corrected or submitted a receipt cannot approve it, at any level. If the receipt is refused and submitted again by someone else, that person cannot approve it either.
3. Refusing or cancelling a receipt requires a reason of at most 1000 characters. Spaces around it are removed, and a reason made only of spaces is refused.
4. Every change is saved in the receipt_status_changes table with the status before and after, the employee, the date and time, and the reason. The status and its history are saved together, so one is never saved without the other.
5. If two employees act on the same receipt at the same time, the receipt is locked until the first change is saved. The second action waits, then is checked against the new status and the new submitter: if it is no longer allowed, it gets an error and the employee must reload the receipt.
6. Cancelling a receipt keeps its lines, so the original stays readable, but its food items are free again and can go on a new receipt.
7. A receipt that replaces a cancelled receipt cannot be cancelled before it is issued. The receipt it replaces is already cancelled and cannot be replaced again, so cancelling the replacement would leave the donor with no valid receipt. It can still be refused back to Draft and corrected. Once issued, it can be cancelled or replaced like any other receipt.

The database also refuses an unknown status, a change without a reason when a receipt is refused or cancelled, and the deletion of a receipt or an employee that appears in the history. See [receipts.md](receipts.md).

## Receipt numbers

A receipt gets its number when it is issued, never before. The number is DEN_ followed by 6 digits: DEN_000001, DEN_000002, and so on. The series continues from one year to the next.

1. DEN stands for food donations (denrées). It differs from the other receipt series of Moisson Montréal, such as WEB_ for money donations, so two receipts of the organization never share a number. This format is still to be confirmed with Nafissa.
2. Numbers follow each other with no gap. A number is only used when the receipt is really issued: if the issue fails, the next receipt gets that number.
3. Two receipts issued at the same time never get the same number. The last number given is kept in the receipt_number_counters table, and its row is locked while a receipt is issued, so issues are numbered one after the other.
4. A cancelled receipt keeps its number, and that number is never given again.

The database refuses two receipts with the same number, an issued receipt without a number, a number on a receipt that was never issued, and a number in another format. See [receipts.md](receipts.md).

To change the format, update `ReceiptNumber.cs` in `src/MoissonMontreal.Core/Receipts/`, then add a migration, since the database checks the format.

## What the API answers

Each action has its own endpoint:

| Action | Endpoint | Body |
| --- | --- | --- |
| Submit | `POST /api/receipts/{id}/submit` | None |
| ApproveLevel1 | `POST /api/receipts/{id}/approve-level-1` | None |
| RefuseLevel1 | `POST /api/receipts/{id}/refuse-level-1` | `{ "reason": "..." }` |
| ApproveLevel2 | `POST /api/receipts/{id}/approve-level-2` | None |
| RefuseLevel2 | `POST /api/receipts/{id}/refuse-level-2` | `{ "reason": "..." }` |
| ApproveLevel3 | `POST /api/receipts/{id}/approve-level-3` | None |
| RefuseLevel3 | `POST /api/receipts/{id}/refuse-level-3` | `{ "reason": "..." }` |
| Issue | `POST /api/receipts/{id}/issue` | None |
| Cancel | `POST /api/receipts/{id}/cancel` | `{ "reason": "..." }` |

| Situation | Answer |
| --- | --- |
| The change is allowed | 200, with the status before and after, the employee, the date, the reason, the actions now possible and the receipt number once the receipt is issued |
| The change is not allowed from the current status | 409, with a message such as "Issue is not allowed on a receipt in status Draft. Allowed actions: Submit, Cancel.", the current status and the actions possible |
| Someone else changed the status in the meantime, and the action is no longer allowed from the new status | 409 |
| The reason is missing, empty or too long | 400 |
| The employee's role does not allow the action | 403 |
| The employee tries to approve a receipt they prepared, corrected or submitted | 403 |
| The receipt is submitted without any food item | 422 |
| The receipt does not exist | 404 |
| The employee is not signed in | 401 |

Issuing a receipt also checks that everything a tax receipt needs is there: the settings of the organization, the full name and address of the donor, at least one food item, and a total that matches its lines. If something is missing, the API answers 422 with one message per problem in `problems`, such as "The donor profile is incomplete: the postal code is missing.", and the receipt stays Approved without a number. When the receipt is issued, the name and address of the donor and the description and date of each food item are frozen on it. See [the tax receipt PDF](../receipts/tax-receipt-pdf.md).

To correct an issued receipt, call `POST /api/receipts/{id}/replace` with `{ "reason": "..." }`. It cancels the receipt and creates its replacement in Draft in one transaction. The replacement goes through approval again and gets a new number when it is issued.

## Preparing and correcting a receipt

A donation and its receipt are followed together: the receipt starts as a draft as soon as the donation is ready.

| Request | What it does |
| --- | --- |
| `POST /api/receipts/from-import` with `{ "donationImportId": "..." }` | Puts every food item of the Business Central document that is not on a receipt yet on a draft. If the document already has a draft, the new food items are added to it, except those someone took off. 409 when nothing is left. |
| `POST /api/receipts/manual` | Saves a donation typed by hand, with one or more lines, and prepares its receipt. Each line uses the price in effect on the donation date. |
| `PUT /api/receipts/{id}/lines/{foodItemId}` | Corrects the quantity, the quality class and the percentage of a line. The price stays the one frozen when the food was valued. |
| `DELETE /api/receipts/{id}/lines/{foodItemId}` | Takes a food item off the draft. The food item is kept and can go on another receipt. |

Only a draft can be corrected: the last two answer 409 in any other status. A refused receipt comes back to Draft, and so does the replacement of a cancelled receipt, so both can be corrected this way. The total is calculated again after each correction, and each one is written to receipt_events.

## Reading the receipts

| Request | What it returns |
| --- | --- |
| `GET /api/receipts` | One page of receipts, most recent first. Filters: `q` (donor, receipt number or Business Central document), `donorId`, `from`, `to`, `status` (can be repeated) and `toApprove`. |
| `GET /api/receipts/{id}` | The receipt, its lines, its full history and the actions the employee can do now |
| `GET /api/receipts/export` | The same filters, as a CSV file with one row per food item. Finance and Admin only. |
| `GET /api/dashboard` | The donations of the month, and whether the price grid is older than 6 months |
| `GET /api/donors/{id}/activity` | Donations, receipts issued and their total value for a donor |

The dates of the filters are the day of issue, or the day the receipt was prepared when it is not issued yet, in Montreal time.

## For developers

| Piece | Location | Role |
| --- | --- | --- |
| `ReceiptStateMachine` | `src/MoissonMontreal.Core/Receipts/` | The list of allowed changes, with the permission, the reason and the submitter rule of each one |
| `ReceiptStatusService` | `src/MoissonMontreal.Api/Receipts/` | Applies a change: checks it, then saves the status and the history in one transaction. When the receipt is issued, it takes the next number in that same transaction |
| `ReceiptNumber` | `src/MoissonMontreal.Core/Receipts/` | The format of the receipt number |
| `ReceiptStatusController` | `src/MoissonMontreal.Api/Controllers/` | One endpoint per action, protected by the permission of its change |

To change what is allowed:

1. Update `Transitions` in `ReceiptStateMachine.cs`.
2. Update `AgreedTransitions` in `tests/MoissonMontreal.Tests/Receipts/ReceiptStateMachineTests.cs`. It is kept separate on purpose, so a mistake in one of the two makes the tests fail.
3. Update the diagram and the tables on this page. `ReceiptStatusDiagramTests` fails if the diagram does not match `ReceiptStateMachine`.
4. If a status is added, add a migration: the database only accepts the statuses it knows.
