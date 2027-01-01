# Component library

The desktop app's design tokens and reusable components. Every screen should use them, rather than its own colors, sizes or layout of messages.

> The colors and the font come from the high-fidelity mockups in Figma.

## Files

| File | Content |
| --- | --- |
| `src/MoissonMontreal.Desktop/Styles/Tokens.axaml` | Colors, typography, spacing and corner radii. The only file to edit to change the look of the app |
| `src/MoissonMontreal.Desktop/Styles/FluentOverrides.axaml` | Gives the built-in controls (button, text box, combo box, list, focus outline) the tokens' colors, font and radii |
| `src/MoissonMontreal.Desktop/Styles/Components.axaml` | Button, table and badge variants, typography classes, and the templates of the components below |
| `src/MoissonMontreal.Desktop/Controls/` | `FormField`, `Alert`, `Pagination`, `Modal` and `Spinner` |
| `src/MoissonMontreal.Desktop/Views/ComponentsView.axaml` | Showcase of every component, variant and state |

`App.axaml` loads the three style files for the whole app. In a view, the components need `xmlns:ui="using:MoissonMontreal.Desktop.Controls"`.

## Showcase

`dotnet run --project src/MoissonMontreal.Desktop -- --components` opens the showcase instead of the app, without signing in. The IDE previewer also shows it from `ComponentsView.axaml`.

## Changing the palette

1. Replace the values in `Tokens.axaml`. Keep the keys: the components and the screens use the keys, never the values.
2. Run `dotnet test --filter "FullyQualifiedName~DesignTokenTests"`. It fails for each pair under its WCAG minimum, and for each value or ratio the docs no longer match.
3. Update the token tables below and the ratios of [contrast-report.md](contrast-report.md).
4. If a new color is added, add the pairs it is used in to `DesignTokenTests.Pairs` and to the report.
5. Open the showcase and ask the person who produced the mockups for a visual review.

## Tokens

### Colors

| Token | Value | Used for |
| --- | --- | --- |
| `Color.Primary` | `#237A22` | Primary button, accent of the built-in controls |
| `Color.PrimaryHover` | `#1F5E1F` | Primary button, hovered |
| `Color.PrimaryPressed` | `#174817` | Primary button, pressed |
| `Color.OnPrimary` | `#FFFFFF` | Text on the primary color |
| `Color.Text` | `#1F2A1F` | Text |
| `Color.TextMuted` | `#5E6B5E` | Help text, secondary text, placeholders |
| `Color.Background` | `#FFFFFF` | Page, fields, secondary button |
| `Color.Surface` | `#F3F7EE` | Hovered row or secondary button |
| `Color.SurfaceAlt` | `#EEF4E6` | Table header, pressed row, neutral badge |
| `Color.Border` | `#92A193` | Table and card borders, row separators (decorative) |
| `Color.Separator` | `#E3E8DF` | Lines between table rows (decorative) |
| `Color.BorderStrong` | `#7C8C7D` | Border of fields, selects and secondary buttons |
| `Color.Selection` | `#E6F1DA` | Selected row |
| `Color.Focus` | `#1F5E1F` | Keyboard focus outline, focused field border |
| `Color.PrimaryText` | `#1F5E1F` | Text of secondary buttons, tabs and chips |
| `Color.Page` | `#DCE7CE` | Page behind the card |
| `Color.Panel` | `#DAE8CA` | Donor of the list, panel of the donor form, profile button |
| `Color.PanelField` | `#AED77D` | Fields of the donor form |
| `Color.Tab` | `#AED581` | Tab that is not selected |
| `Color.Danger` | `#B33000` | Danger button, border of a field in error, error alert icon |
| `Color.DangerHover` | `#8F2600` | Danger button, hovered or pressed |
| `Color.OnDanger` | `#FFFFFF` | Text on the danger color |
| `Color.DangerSurface` | `#FFF1EA` | Error alert, danger badge |
| `Color.DangerText` | `#B33000` | Error messages, required star |
| `Color.DangerBadge` | `#FFE3D6` | Danger badge |
| `Color.Success` | `#237A22` | Success alert icon and border |
| `Color.SuccessSurface` | `#D9F0D8` | Success alert, success badge |
| `Color.SuccessText` | `#1E7A1D` | Success messages |
| `Color.Warning` | `#E24A12` | Warning alert icon and border |
| `Color.WarningSurface` | `#FFFFFF` | Warning alert |
| `Color.WarningText` | `#1F2A1F` | Warning messages |
| `Color.Info` | `#237A22` | Information alert icon and border |
| `Color.InfoSurface` | `#F3F7EE` | Information alert |
| `Color.InfoText` | `#1F2A1F` | Information messages |
| `Color.DisabledBackground` | `#E9EDE5` | Disabled button or field |
| `Color.DisabledText` | `#667266` | Text of a disabled button or field |
| `Color.Overlay` | `#801F2A1F` | Dims the page behind a modal |

Each color also exists as a brush, used in the views: `Brush.Primary` for `Color.Primary`, and so on. Use brushes with `DynamicResource`.

### Typography

| Token | Value | Used for |
| --- | --- | --- |
| `Font.Family` | Nunito Sans, bundled in `Assets/Fonts` (SIL Open Font License) | Every text |
| `Font.SizePageTitle` | 24 | Page title, class `h1` |
| `Font.SizeTitle` | 20 | Section title and modal title, class `h2` |
| `Font.SizeSubtitle` | 16 | Subtitle, such as the title of a form, class `h3` |
| `Font.SizeBody` | 14 | Body text, buttons, fields |
| `Font.SizeCaption` | 12 | Help texts, error messages, badges, class `caption` |
| `Font.SizeValue` | 28 | Figure of a tile, class `value` |
| `Font.WeightRegular` | Medium | Body text, table rows |
| `Font.WeightMedium` | SemiBold | Names in the lists, class `medium` |
| `Font.WeightStrong` | Bold | Titles, labels, buttons, table headers |

`TextBlock` classes: `h1`, `h2`, `h3`, `caption` and `muted` (secondary text color). They can be combined, such as `caption muted`.

### Spacing and radii

| Token | Value | Used for |
| --- | --- | --- |
| `Space.XS` | 4 | Between a label and its field |
| `Space.S` | 8 | Between buttons |
| `Space.M` | 12 | Inside a section |
| `Space.L` | 16 | Between fields, between blocks of a page |
| `Space.XL` | 24 | Between sections |
| `Space.XXL` | 32 | Between large parts of a page |
| `Padding.Control` | 12,8 | Inside fields and selects |
| `Padding.Cell` | 12,10 | Inside table cells and headers |
| `Padding.Card` | 16 | Inside alerts and bordered blocks |
| `Padding.Button` | 18,8 | Inside buttons |
| `Padding.Page` | 28 | Around a page and inside a modal |
| `Radius.S` | 6 | Color swatches, category badges |
| `Radius.M` | 8 | Fields, selects |
| `Radius.L` | 10 | Cards, tiles, alerts, modal |
| `Radius.Button` | 15 | Buttons |
| `Radius.Tab` | 8,8,0,0 | Tabs |
| `Radius.Full` | 999 | Badges |
| `Focus.Thickness` | 2 | Keyboard focus outline |

## Components

Every component below shows a visible outline when it gets the focus from the keyboard, and none when it is clicked.

### Button

| Variant | XAML | Use |
| --- | --- | --- |
| Primary | `<Button Classes="primary" />` | The main action of a page or a form. One per page or form |
| Secondary | `<Button />` | Every other action |
| Danger | `<Button Classes="danger" />` | An action that removes or refuses something, such as Remove access |

- **States:** hovered, pressed, focused and disabled for each variant.
- **Loading:** the button is disabled, with a `ui:Spinner` and a verb in the content, such as "Saving...". The command's `CanExecute` disables it while the action runs.
- **Keyboard:** Tab to reach it, Enter or Space to press it.

### Field

`ui:FormField` wraps one text box with its label, an optional help text and its error message:

`<ui:FormField Label="Postal code" IsRequired="True" HelpText="Such as H2X 1Y4." ErrorText="{Binding PostalCodeError}"><TextBox Text="{Binding PostalCode}" /></ui:FormField>`

- **States:** focused, error (red border and the message under the field), disabled (set `IsEnabled` on the text box).
- **Required:** a star after the label.
- **Help text:** hidden while an error is shown.
- **Accessibility:** screen readers read the label as the name of the text box, with "(required)", and the error or the help text as its description. Clicking the label focuses the text box. Never use a placeholder instead of a label: it disappears as soon as the user types.
- **Keyboard:** Tab to reach it.

### Select

A `ComboBox` inside a `ui:FormField`, with `HorizontalAlignment="Stretch"`. It has the same label, required star, help text, error and disabled states as a field.

- **Keyboard:** Tab to reach it. The arrows change the choice. Alt+Down, Enter or Space opens the list, and Escape closes it.

### Table

Two variants, both inside a `Border Classes="table"` with a header `Border Classes="table-header"`:

| Variant | XAML | Use | Keyboard |
| --- | --- | --- | --- |
| Rows that open something | An `ItemsControl` whose rows are `Button Classes="table-row"` | Lists where a row opens a page, such as the donor list | Tab goes from row to row, Enter or Space opens |
| Rows that are selected | `ListBox Classes="table"` | Lists with a detail panel next to them, such as the accounts | Tab enters the list, the arrows change the selection |

- **States:** row hovered, pressed, focused and selected.
- **Loading:** a `ui:Spinner` with "Loading...".
- **Empty:** a bordered block with a muted sentence that says why the list is empty and what to do, such as "No donors yet. Use New donor to add the first one."
- **Columns:** the header and the rows use the same `Grid` columns, such as `3*,2*,2*,2*`.
- **Accessibility:** set `AutomationProperties.Name` on each row button, such as the donor's name, and on the list box.

### Pagination

`ui:Pagination` shows Précédent, "Page 2 sur 7", Suivant and an optional summary, such as "152 donateurs":

`<ui:Pagination Page="{Binding Page}" TotalPages="{Binding TotalPages}" Summary="{Binding CountText}" PreviousCommand="{Binding PreviousPageCommand}" NextCommand="{Binding NextPageCommand}" />`

- **States:** Previous is disabled on the first page and Next on the last, through the commands' `CanExecute`.
- **Keyboard:** Tab to reach the buttons, Enter or Space to change the page.
- **Accessibility:** screen readers announce the new page, and the buttons are named "Page précédente" and "Page suivante".

### Alert

`ui:Alert` shows a message in the page, with an icon and colors for its severity: `Info`, `Success`, `Warning` or `Error`. An action, such as a Retry button, can be given as its content:

`<ui:Alert Severity="Error" Message="{Binding ErrorMessage}"><Button Content="Retry" Command="{Binding LoadCommand}" /></ui:Alert>`

- **Use:**
  - Success for the result of an action.
  - Error for a failure, with what to do next.
  - Warning for something to check.
  - Info for a rule to know.
- **Visibility:** hide it while there is no message, such as with `IsVisible="{Binding ErrorMessage, Converter={x:Static StringConverters.IsNotNullOrEmpty}}"`.
- **Accessibility:**
  - Screen readers read the severity, then the message, as soon as it appears.
  - An error interrupts what they are reading; the other severities wait.

### Badge

A short status in a list, such as "Deactivated":

`<Border Classes="badge danger"><TextBlock Text="Deactivated" /></Border>`

| Variant | Class | Use |
| --- | --- | --- |
| Neutral | `badge` | A plain status, such as "Not signed in yet" |
| Success | `badge success` | A good status, such as "Active" |
| Done | `badge solid` | A finished status, such as "Terminé" |
| Category | `badge category` | Category of an article |
| Danger | `badge danger` | A blocked status, such as "Deactivated" |

### Modal

`ui:Modal` shows a dialog over the page, with a title, a text and its buttons. Place it last in a `Grid` that holds the whole page, so it covers the page:

`<ui:Modal Title="Confirm the change" IsOpen="{Binding IsConfirmationVisible}" CloseCommand="{Binding CancelConfirmationCommand}">...</ui:Modal>`

- **Behavior:**
  - While it is open, the page behind it is dimmed and cannot be clicked.
  - When it opens, it focuses its first button.
  - When it closes, the focus goes back to where it was, usually the button that opened it.
- **Keyboard:** Tab and Shift+Tab stay inside the dialog, and Escape runs `CloseCommand`.
- **Buttons:**
  - Put Cancel first, then the action, so Enter never confirms an action by accident.
  - The action is primary, or danger when it removes something.
- **Accessibility:** screen readers read the title as the name of the dialog.

### Spinner

`ui:Spinner` is a small turning circle that shows that something is loading. It takes the color of the text around it. Always put a word next to it, such as "Loading..." or "Saving...". Screen readers read it as "Chargement".

### Form

A form puts the parts above together:

- **Layout:** a `StackPanel Classes="form"` (16 between fields), with the fields one under the other and their labels above.
- **Required fields:** marked with a star.
- **When the API refuses the form:**
  - An error alert at the top, such as "Some fields need to be fixed."
  - Each message under its field, through `ErrorText`.
- **Actions:**
  - At the bottom, in a `StackPanel Classes="form-actions"`.
  - The primary action comes first, such as Save, then Cancel.
  - Save shows its loading state while the request runs.

### Card and tile

- `<Border Classes="card">` is a bordered block inside a page, such as "Activité récente".
- `<Border Classes="tile">` is a tinted block that shows one figure: a `TextBlock Classes="label"` above a `TextBlock Classes="value"`. Add `danger` for a figure that needs attention.

### Tab, link and chip

- `<Button Classes="tab" Classes.active="..." />` is a tab of the main window.
- `<Button Classes="link" />` is an underlined text action, such as "Tout voir". `<Button Classes="back" />` goes back to the page before: a soft pill whose arrow is drawn by the style, so its content is only the text.
- `<Button Classes="chip" />` is a filter in use, which removes itself when pressed.

### Empty state

`ui:EmptyState` takes the place of an empty list: a title, an explanation and an optional button given as content.

`<ui:EmptyState Title="Aucun donateur" Text="{Binding EmptyMessage}" />`

### Field with its label on the left

`<ui:FormField Classes="inline" />` puts the label on the left, as on the donor form. Inside a `Border Classes="form-panel"`, the fields are green.

## Screens using the library

Every screen of the app uses the library. `dotnet run --project src/MoissonMontreal.Desktop -- --demo` opens the app with made-up data, without the API and without a password.

Every screen gets its data from the API through `IApiClient`. In the demonstration, `FakeApiClient` takes its place and keeps everything in memory. It uses the same state machine and the same calculation as the API, so a receipt can be followed from the draft to its replacement. Only the PDF needs the real server.

| Tab or button | Views |
| --- | --- |
| Accueil | `HomeView` |
| Donateurs | `DonorListView`, `DonorsView` |
| Historique | `HistoryView` |
| Demande en cours | `RequestsView` |
| Grilles de prix | `PriceGridView`, `PriceHistoryView` |
| + Nouveau don | `NewDonationView`, with `DonationImportView`, `ManualDonationView` and `ReconciliationView` |
| Comptes (Admin) | `AccountsView` |
| A donation, opened from any list | `CalculationView`, then `ReceiptView` for the preview |
