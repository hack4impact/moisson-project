# Replacement plan for the temporary screens

The donor list and account management now use the [component library](components.md). This plan lists the other temporary screens of the desktop app, in the order to move them to the library, with an estimate, so the work can be scheduled in the next sprint.

## Order and estimate

Estimates are in hours of work for one developer, including the check with the keyboard and in the showcase. They assume the library as it is now, without new components.

| Order | Screen | File | Work | Estimate |
| --- | --- | --- | --- | --- |
| 1 | Donor profile | `DonorsView.axaml` | See [1. Donor profile](#1-donor-profile) | 4 h |
| 2 | Navigation bar | `MainWindow.axaml` | See [2. Navigation bar](#2-navigation-bar) | 3 h |
| 3 | Sign-in | `LoginView.axaml` | See [3. Sign-in](#3-sign-in) | 2 h |
| 4 | Home | `HomeView.axaml` | See [4. Home](#4-home) | 2 h |
| 5 | Donations | `DonationsView.axaml` | Only a title for now. Build it with the library when the donation screen is built, with no separate work | 0 h |
| | **Total** | | | **11 h** |

The real color palette and fonts are a separate task: replace the values of `Tokens.axaml`, update the docs, and run the visual review. That takes about 2 h, whenever the palette is ready, before or after this plan.

## 1. Donor profile

- Its 12 fields become `ui:FormField`, with their messages in `ErrorText`.
- Save becomes a primary button with its loading state.
- The status message becomes an alert.
- Back and New become secondary buttons.

It goes first because it is used every time a donor is opened from the list, which already uses the library, and because it is the largest form of the app. It needs no change in its ViewModel.

## 2. Navigation bar

Today it is a row of plain buttons. It needs:

- the page that is open, marked so it can be seen and read by screen readers;
- Sign out set apart from the pages.

This may need one new component, a navigation item with a selected state, since a button has no selected state. Every page shows the navigation bar.

## 3. Sign-in

The first screen every employee sees:

- the title;
- a primary Sign in button with its loading state while the browser is open;
- the error message as an error alert.

## 4. Home

- The API status and the user's status become alerts.
- Retry becomes a secondary button.

The content of the page may change before then, which is why it comes last.

## Risks

- **The real palette may fail WCAG AA.** If so, `DesignTokenTests` will flag the failing pairs, and the designer chooses the nearest color that passes.
- **The mockup may hold components the library does not have yet**, such as a date picker for the donations. Add them to the library first, with their states, their documentation and their place in the showcase, then use them in the screen.
