# Contrast report

Contrast of every color pair used by the components of the desktop app, against WCAG 2.1 level AA. The colors come from `src/MoissonMontreal.Desktop/Styles/Tokens.axaml`.

> The colors come from the high-fidelity mockups. `DesignTokenTests` fails when a ratio below no longer matches the tokens, or when a pair falls under its minimum. The mockups draw the border of the fields in `#92A193` (2.71:1): `Color.BorderStrong` is slightly darker to reach 3:1.

## Minimums

- **4.5:1** for text and for the icons that carry meaning (WCAG 1.4.3). Every text of the app is under 18 points, so no pair uses the 3:1 minimum for large text.
- **3.0:1** for field borders, focus outlines and the other graphics needed to use a component (WCAG 1.4.11).
- Disabled controls have no minimum (WCAG 1.4.3 exception). They still use `Color.DisabledText` on `Color.DisabledBackground` (4.25:1), so they stay readable.

## Results

All 38 pairs pass. The lowest text ratio is 4.51:1 (success alert, success badge) and the lowest graphic ratio is 3.43:1 (hint of an empty select on the donor form).

| Foreground | Background | Ratio | Minimum | Result | Used for |
| --- | --- | --- | --- | --- | --- |
| `Color.Text` | `Color.Background` | 14.90:1 | 4.5:1 | Pass | Body text on the page |
| `Color.Text` | `Color.Surface` | 13.73:1 | 4.5:1 | Pass | Text of a hovered row or button |
| `Color.Text` | `Color.SurfaceAlt` | 13.28:1 | 4.5:1 | Pass | Table header, neutral badge |
| `Color.Text` | `Color.Selection` | 12.74:1 | 4.5:1 | Pass | Selected row |
| `Color.TextMuted` | `Color.Background` | 5.61:1 | 4.5:1 | Pass | Help text, secondary text |
| `Color.TextMuted` | `Color.Surface` | 5.17:1 | 4.5:1 | Pass | Secondary text in a hovered row |
| `Color.TextMuted` | `Color.SurfaceAlt` | 5.00:1 | 4.5:1 | Pass | Secondary text in a table header |
| `Color.OnPrimary` | `Color.Primary` | 5.41:1 | 4.5:1 | Pass | Primary button |
| `Color.OnPrimary` | `Color.PrimaryHover` | 7.84:1 | 4.5:1 | Pass | Primary button, hovered |
| `Color.OnPrimary` | `Color.PrimaryPressed` | 10.63:1 | 4.5:1 | Pass | Primary button, pressed |
| `Color.OnDanger` | `Color.Danger` | 6.29:1 | 4.5:1 | Pass | Danger button |
| `Color.OnDanger` | `Color.DangerHover` | 8.59:1 | 4.5:1 | Pass | Danger button, hovered or pressed |
| `Color.DangerText` | `Color.Background` | 6.29:1 | 4.5:1 | Pass | Field error message, required star |
| `Color.DangerText` | `Color.DangerSurface` | 5.70:1 | 4.5:1 | Pass | Error alert, danger badge |
| `Color.SuccessText` | `Color.SuccessSurface` | 4.51:1 | 4.5:1 | Pass | Success alert, success badge |
| `Color.WarningText` | `Color.WarningSurface` | 14.90:1 | 4.5:1 | Pass | Warning alert |
| `Color.InfoText` | `Color.InfoSurface` | 13.73:1 | 4.5:1 | Pass | Information alert |
| `Color.BorderStrong` | `Color.Background` | 3.56:1 | 3.0:1 | Pass | Border of fields, selects and secondary buttons |
| `Color.Primary` | `Color.Background` | 5.41:1 | 3.0:1 | Pass | Edge of the primary button |
| `Color.Danger` | `Color.Background` | 6.29:1 | 3.0:1 | Pass | Border of a field in error, edge of the danger button |
| `Color.Focus` | `Color.Background` | 7.84:1 | 3.0:1 | Pass | Keyboard focus outline |
| `Color.Focus` | `Color.Surface` | 7.22:1 | 3.0:1 | Pass | Keyboard focus outline on a hovered row |
| `Color.Focus` | `Color.Selection` | 6.70:1 | 3.0:1 | Pass | Keyboard focus outline on a selected row |
| `Color.Danger` | `Color.DangerSurface` | 5.70:1 | 3.0:1 | Pass | Error alert icon and border |
| `Color.Success` | `Color.SuccessSurface` | 4.49:1 | 3.0:1 | Pass | Success alert icon and border |
| `Color.Warning` | `Color.WarningSurface` | 4.02:1 | 3.0:1 | Pass | Warning alert icon and border |
| `Color.Info` | `Color.InfoSurface` | 4.99:1 | 3.0:1 | Pass | Information alert icon and border |
| `Color.PrimaryText` | `Color.Background` | 7.84:1 | 4.5:1 | Pass | Secondary button, step text |
| `Color.PrimaryText` | `Color.Surface` | 7.22:1 | 4.5:1 | Pass | Secondary button, hovered |
| `Color.PrimaryText` | `Color.SurfaceAlt` | 6.99:1 | 4.5:1 | Pass | Filter chip, category badge, pressed secondary button |
| `Color.PrimaryText` | `Color.Tab` | 4.72:1 | 4.5:1 | Pass | Tab that is not selected |
| `Color.PrimaryText` | `Color.Panel` | 6.11:1 | 4.5:1 | Pass | Hovered tab, initials of the profile button |
| `Color.Primary` | `Color.Surface` | 4.99:1 | 4.5:1 | Pass | Percentage of a quality class |
| `Color.Text` | `Color.Panel` | 11.62:1 | 4.5:1 | Pass | Donor of the list, donor form |
| `Color.Text` | `Color.PanelField` | 9.09:1 | 4.5:1 | Pass | Field of the donor form |
| `Color.TextMuted` | `Color.PanelField` | 3.43:1 | 3.0:1 | Pass | Hint of an empty select on the donor form |
| `Color.DangerText` | `Color.Panel` | 4.90:1 | 4.5:1 | Pass | Field error on the donor form |
| `Color.DangerText` | `Color.DangerBadge` | 5.15:1 | 4.5:1 | Pass | Danger badge |

## Color is never the only signal

- **Field in error:** the border turns red and the error message is written under the field.
- **Alerts:** each severity has its own icon, and screen readers read the severity before the message.
- **Required fields:** the star is also read as "required" by screen readers.
- **Badges:** they hold a word, such as "Deactivated".

## How the ratios are computed

They use the WCAG relative luminance formula, as `DesignTokenTests` does. Online checkers, such as the WebAIM contrast checker, give the same values.
