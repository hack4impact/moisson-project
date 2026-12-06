# Contrast report

Contrast of every color pair used by the components of the desktop app, against WCAG 2.1 level AA. The colors come from `src/MoissonMontreal.Desktop/Styles/Tokens.axaml`.

> **Placeholder colors.** The colors are placeholders until the color palette is chosen. This report must be updated with the real colors: `DesignTokenTests` fails when a ratio below no longer matches the tokens, or when a pair falls under its minimum.

## Minimums

- **4.5:1** for text and for the icons that carry meaning (WCAG 1.4.3). Every text of the app is under 18 points, so no pair uses the 3:1 minimum for large text.
- **3.0:1** for field borders, focus outlines and the other graphics needed to use a component (WCAG 1.4.11).
- Disabled controls have no minimum (WCAG 1.4.3 exception). They still use `Color.DisabledText` on `Color.DisabledBackground` (4.27:1), so they stay readable.

## Results

All 27 pairs pass. The lowest text ratio is 5.88:1 (muted text in a table header) and the lowest graphic ratio is 3.89:1 (warning alert icon).

| Foreground | Background | Ratio | Minimum | Result | Used for |
| --- | --- | --- | --- | --- | --- |
| `Color.Text` | `Color.Background` | 17.40:1 | 4.5:1 | Pass | Body text on the page |
| `Color.Text` | `Color.Surface` | 15.96:1 | 4.5:1 | Pass | Text of a hovered row or button |
| `Color.Text` | `Color.SurfaceAlt` | 14.60:1 | 4.5:1 | Pass | Table header, neutral badge |
| `Color.Text` | `Color.Selection` | 15.16:1 | 4.5:1 | Pass | Selected row |
| `Color.TextMuted` | `Color.Background` | 7.00:1 | 4.5:1 | Pass | Help text, secondary text |
| `Color.TextMuted` | `Color.Surface` | 6.42:1 | 4.5:1 | Pass | Secondary text in a hovered row |
| `Color.TextMuted` | `Color.SurfaceAlt` | 5.88:1 | 4.5:1 | Pass | Secondary text in a table header |
| `Color.OnPrimary` | `Color.Primary` | 6.37:1 | 4.5:1 | Pass | Primary button |
| `Color.OnPrimary` | `Color.PrimaryHover` | 8.31:1 | 4.5:1 | Pass | Primary button, hovered |
| `Color.OnPrimary` | `Color.PrimaryPressed` | 10.56:1 | 4.5:1 | Pass | Primary button, pressed |
| `Color.OnDanger` | `Color.Danger` | 6.54:1 | 4.5:1 | Pass | Danger button |
| `Color.OnDanger` | `Color.DangerHover` | 9.11:1 | 4.5:1 | Pass | Danger button, hovered or pressed |
| `Color.DangerText` | `Color.Background` | 9.11:1 | 4.5:1 | Pass | Field error message, required star |
| `Color.DangerText` | `Color.DangerSurface` | 7.97:1 | 4.5:1 | Pass | Error alert, danger badge |
| `Color.SuccessText` | `Color.SuccessSurface` | 8.11:1 | 4.5:1 | Pass | Success alert, success badge |
| `Color.WarningText` | `Color.WarningSurface` | 6.86:1 | 4.5:1 | Pass | Warning alert |
| `Color.InfoText` | `Color.InfoSurface` | 7.73:1 | 4.5:1 | Pass | Information alert |
| `Color.BorderStrong` | `Color.Background` | 4.54:1 | 3.0:1 | Pass | Border of fields, selects and secondary buttons |
| `Color.Primary` | `Color.Background` | 6.37:1 | 3.0:1 | Pass | Edge of the primary button |
| `Color.Danger` | `Color.Background` | 6.54:1 | 3.0:1 | Pass | Border of a field in error, edge of the danger button |
| `Color.Focus` | `Color.Background` | 6.37:1 | 3.0:1 | Pass | Keyboard focus outline |
| `Color.Focus` | `Color.Surface` | 5.84:1 | 3.0:1 | Pass | Keyboard focus outline on a hovered row |
| `Color.Focus` | `Color.Selection` | 5.54:1 | 3.0:1 | Pass | Keyboard focus outline on a selected row |
| `Color.Danger` | `Color.DangerSurface` | 5.72:1 | 3.0:1 | Pass | Error alert icon and border |
| `Color.Success` | `Color.SuccessSurface` | 4.75:1 | 3.0:1 | Pass | Success alert icon and border |
| `Color.Warning` | `Color.WarningSurface` | 3.89:1 | 3.0:1 | Pass | Warning alert icon and border |
| `Color.Info` | `Color.InfoSurface` | 5.54:1 | 3.0:1 | Pass | Information alert icon and border |

## Color is never the only signal

- **Field in error:** the border turns red and the error message is written under the field.
- **Alerts:** each severity has its own icon, and screen readers read the severity before the message.
- **Required fields:** the star is also read as "required" by screen readers.
- **Badges:** they hold a word, such as "Deactivated".

## How the ratios are computed

They use the WCAG relative luminance formula, as `DesignTokenTests` does. Online checkers, such as the WebAIM contrast checker, give the same values.
