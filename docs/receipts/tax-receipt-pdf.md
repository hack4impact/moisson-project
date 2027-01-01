# Tax receipt PDF

The end product of the app is the official receipt given to a donor for a gift of food. It has tax value, so this page lists what is printed on it, where each value comes from, and what is still to confirm with Moisson Montréal.

This page is not legal or tax advice. The list of mentions below comes from general knowledge of the Canada Revenue Agency (CRA) requirements and must be checked against the CRA documentation and the Quebec requirements before receipts are issued for real.

## Endpoints

- `GET /api/receipts/{id}/pdf` returns the PDF. It needs the permission to prepare, issue and generate receipts.
  - An issued receipt is printed from what was frozen on it when it was issued. The file is named after its number, such as DEN_000001.pdf.
  - A cancelled receipt that had been issued is printed with its number and a "REÇU ANNULÉ / CANCELLED RECEIPT" banner, for the records.
  - A receipt not issued yet is printed as a preview from the current donor profile and food items, with no number and an "APERÇU / PREVIEW" banner, so it can be checked before it is issued.
  - If a value required on the receipt is missing, the API answers 422 with one message per problem in `problems`, and no PDF is made.
- `POST /api/receipts/{id}/issue` issues the receipt (see [receipt statuses](../database/receipt-statuses.md)). It refuses with 422 when a value is missing, and the receipt keeps its status and gets no number.
- `POST /api/receipts/{id}/replace` with `{ "reason": "..." }` cancels an issued receipt and creates its replacement (see below).

## What is printed

The receipt is in French, with the English translation of each mention under it or next to it.

Mentions to validate with Moisson Montréal and the CRA documentation:

- The statement "Reçu officiel aux fins de l'impôt sur le revenu / Official receipt for income tax purposes".
- The name and address of the organization, as on file with the CRA.
- The charity registration number.
- The serial number of the receipt, such as DEN_000001, given by [receipt numbering](../database/receipt-statuses.md#receipt-numbers).
- The place of issue.
- The date the gift was received. When the food was given on several days, the first and last days are printed.
- The date the receipt was issued.
- The full name and address of the donor.
- A short description of the gift: "Denrées alimentaires / Food". Moisson Montréal does not want the detail of the calculation on the receipt, so the weight, price, quality and value of each food item are never printed. They stay in the app, in the detail of the donation and its history.
- The fair market value of the property received, the amount of the advantage (0,00 $ for a plain food donation) and the eligible amount of the gift.
- The name and address of the appraiser, printed only when one is set.
- The signature of an authorized person, with their name and title. A preview has no signature.
- The name of the Canada Revenue Agency and the address of its website, canada.ca/charities-giving.
- On a replacement receipt: "Ce reçu annule et remplace le reçu n° ... / This receipt cancels and replaces receipt No. ...".

Each of these mentions is checked in the text extracted from the PDF by `ReceiptPdfRendererTests`. The wording is copied in the test on purpose, so a mention removed by mistake makes it fail.

Amounts are printed in the Quebec format, such as 1 234,56 $, and dates as 2026-11-30.

## Where the values come from

- The organization: the `ReceiptIssuer` section of the API settings (legal name, address, city, province, postal code, registration number, place of issue, name and title of the signatory, appraiser, CRA website). The values in `appsettings.json` are empty on purpose: until they are filled with the real values of Moisson Montréal, every receipt is refused with a message naming the setting to fill, such as "Set ReceiptIssuer:RegistrationNumber in the API settings."
- The signature: a PNG image in the `receipt_signatures` table, added with `installer/update-database.ps1 -SignatureImage`. It is not in the repository or in the installer, which are public. An issued receipt keeps the signature that was current when it was issued.
- The donor: the [donor profile](../database/donors.md), copied onto the receipt when it is issued.
- The food items and their value: the lines of the receipt, valued from the import with the price grid and the quality percentage (see [how the value is calculated](../database/receipts.md#how-the-value-is-calculated)). The description and the donation date of each food item are copied onto its line when the receipt is issued.

## Refusals

A receipt is not issued, and its PDF is not made, when:

- A setting of the organization is empty.
- There is no signature yet. The preview is still made.
- The donor has no name, street address, city, province or postal code. The message names each missing part and asks to complete the donor profile.
- The receipt has no food item, or a food item has no description or date.
- The total of the receipt does not match the sum of its lines.
- The advantage is negative or larger than the total.

## Issued receipts never change

When a receipt is issued, the name and address of the donor are copied onto it, and the description and date of each food item are copied onto its lines, in the same transaction as its number. The PDF of an issued receipt only uses these copies, so changing the donor profile or a food item afterwards does not change it.

The database refuses any change to a receipt that has a number, apart from its cancellation (see rule 21 in [receipts.md](../database/receipts.md#rules-enforced-by-the-database)). Only the food items of a draft can be corrected.

## Cancellation and replacement

A mistake on an issued receipt is never corrected on the receipt itself. `POST /api/receipts/{id}/replace` does, in one transaction:

1. Cancels the issued receipt, with the reason given. It keeps its number, which is never given again, and its PDF stays available with a cancelled banner.
2. Creates a new receipt in Draft for the same donor, with a copy of the food items and their values, that refers to the cancelled receipt (replaces_receipt_id).

The replacement is corrected if needed, then goes through approval and is issued with a new number like any receipt. Its PDF states which receipt it cancels and replaces. A receipt can be replaced only once, so the replacement cannot be cancelled before it is issued: it can only be refused back to Draft and corrected. Once issued, it can be replaced in turn. The exact behavior (for example whether the replacement keeps the original number or date) is to be confirmed with Moisson Montréal.

## Still to confirm with Moisson Montréal

- The receipt template: the layout follows a generic receipt until the client template is compared with it. The PDF must visually match the template provided by the client.
- The list of mentions above, against the CRA documentation, and whether Revenu Québec requires anything more.
- The values of the `ReceiptIssuer` settings given to the installer. They were copied from an existing receipt of Moisson Montréal, and the exact legal name on file with the CRA is still to confirm.
- The agreement of the signatory to have their signature printed on each issued receipt. The current image comes from an existing receipt of Moisson Montréal: a sharper one can replace it.
- Whether the description "Denrées alimentaires" is precise enough.
- The cancellation and replacement process, and whether Finance should also be able to download the PDF.
- The settings of the organization are read when the PDF is made. If the address of the organization changes, a receipt issued before would be reprinted with the new address. Freezing them on the receipt as well is to be decided.

## For developers

- `ReceiptPdfRenderer` (`src/MoissonMontreal.Api/Receipts/`) draws the PDF with QuestPDF on letter paper. The font is Lato, shipped with QuestPDF and embedded in the PDF, so accents print the same on every computer and the server needs no installed font. Long names wrap.
- `ReceiptMentions` holds the wording of each mention.
- `ReceiptDocumentService` builds the content of the receipt from the database: the frozen copy for an issued receipt, the current data for a preview.
- `ReceiptIssueCheck` (`src/MoissonMontreal.Core/Receipts/`) lists the problems that prevent a receipt from being issued.
- `ReceiptStatusService` freezes the donor and the lines when a receipt is issued, and cancels and replaces a receipt.
- QuestPDF is free under its Community license for charitable organizations, which Moisson Montréal is. This is to be confirmed by Moisson Montréal, since the license would otherwise be paid.
- Tests: `ReceiptPdfRendererTests` (mentions, accents, letter paper, embedded fonts, long text, no detail of the calculation), `ReceiptIssueCheckTests` (refusals), `ReceiptDocumentEndpointTests` (from a real calculation to the PDF, freezing, replacement, and the database refusing changes), `ReceiptIssueDetailsMigrationTests` (receipts issued before the migration).
