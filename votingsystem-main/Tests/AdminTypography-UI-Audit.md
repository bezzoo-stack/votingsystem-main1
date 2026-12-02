# Admin typography unification

## Source and scope

- Reference: the actual Manage Positions page and its existing CSS cascade,
  including `AdminTheme.css`, `ManagePositions.css`, `Admin.css`, and shared styles.
- Backup before this change: `Backups/AdminTypography-20261126-134816`.
- The earlier shared top header remains the same component and styling.
- Only the seven requested authenticated Admin pages load the updated theme.
  Student Portal and Login files, shared entry/student CSS, fonts, icons, logo,
  sidebar markup, Admin code-behind, and all database/business logic are untouched.

## Shared typography

`Content/AdminTheme.css` now owns the actual Positions typography and equivalent
roles across the Admin Portal. No new font or icon library was introduced.
`ManagePositions.css` retains its existing geometry, backgrounds, borders,
shadows, icons, interactions, and print layout; its typography was extracted.
Conflicting election-page type declarations were removed. The seven pages use
the same cache-busted theme URL.

| Role | Existing Positions standard |
| --- | --- |
| Primary family | Inter Elections, with the existing Inter/Segoe UI/Arial fallbacks |
| Metadata family | Existing Consolas/monospace, only for metadata/captions/compact values |
| Page title | 32px, 700, 1.25 line height, zero tracking; 28px on mobile |
| Subtitle | 14px, 400, 21px line height, `#484c55` |
| Section heading | 14px, 600, 20px line height, -.025em tracking |
| Card title | 20px, 700, 28px line height, zero tracking; 18px/25px on mobile |
| Inspector/content title | 20px, 700, 28px line height, zero tracking |
| Metric label | 11px, 500, 1.4 line height, .04em tracking, uppercase; 10px on mobile |
| Metric value | 32px, 700, 1.15 line height, -.035em tracking; 28px on mobile |
| Metric caption | 11px/1.5 Consolas, preserving semantic gold/green accents |
| Main button | 14px, 500, 1.4 line height, -.01em tracking |
| Page action on mobile | 12px, 500, 1.4 line height |
| Row action | Positions action-label typography: 12px/16px regular, 11px on mobile |
| Record status | 11px, 600, 16px line height, .03em tracking |
| Modal heading | Existing Positions modal: 19px, 600, 1.3 (24.7px) line height, -.025em tracking |
| Form label/input | Existing Positions shared forms: 12px/18px, weights 500/400 |
| Table header/content | Positions inherited shared table rules (10px/14px headers, 12px/18.6px contents) |
| Validation/information | Positions shared 12px/18px; existing error/info/success colors retained |

Sidebar and top-header typography already matched Positions and were preserved.
Semantic status colors, highlighted identity cells, required marks, and validation
colors remain distinct rather than being flattened into one generic text color.
The change does not alter padding, margin, dimensions, grid/flex arrangements,
backgrounds, card/table/modal styling, actions, or database contents. Larger type
may naturally wrap differently; no page layout is redesigned.

## Reproducible verification

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-AdminHeaderReadOnlyTests.ps1 -TypographyTests
node .\Tests\Verify-AdminTypographyScope.cjs
```

The runner creates a temporary copied site and a separate baseline asset/page
folder from the untouched backup. The baseline is not deployed. Chrome compares
all seven pages at 1300, 1280, 1024, 820, 767, 375, and 320px. Header screenshot
hashes must match the original header; the full Positions page and open Add
dialog screenshots must match their pre-typography backup at every width.
The Edit Position dialog is also compared with the same real record loaded
read-only from the baseline. Its existing Cancel handler is exercised; Save
is never called. Computed typography is compared independently by role, along
with each page's non-typographic CSS properties. Add/import/confirmation dialogs
are inspected. Populated Results and archive details are checked at 1300, 820,
375 and 320px without saving records.

Screenshots wait for existing focus transitions to finish and suppress the
blinking input caret only in the test browser. No production effects are removed
and no pixel-difference tolerance is allowed. Header placeholder text is normalized
only for the header screenshot comparison; real page-specific placeholders remain.

Tables are not present in the Positions workspace. Its real inherited shared
table styles are measured through a temporary browser-only specimen, not a
fabricated database-backed Positions table. The same approach measures empty
validation/information states without writing test records. Native dropdowns are
measured separately through the same inherited shared form styles: Chrome uses
its native `normal` select line height, rather than the text input's 18px. Native
appearance is preserved rather than restyled to force a fake matching box.

No test database, account, vote, election, archive, or schema is created or
modified. Automatic archiving must remain paused. All actual database tables
and schema metadata are fingerprinted before/after. Test session bootstrap code
exists only in the temporary copied site, not the application.

The static scope guard also compares the modified styles against their backup:
all non-typographic CSS declarations and their rule order must be unchanged.
Page markup/scripts/control IDs/event handlers must be unchanged apart from
stylesheet cache versions. Student/Login, header/sidebar, logo, fonts, icons,
other existing assets, project registration and configuration are byte-compared.

## Verified result — November 26, 2026

- **1,104 browser assertions passed; zero typography mismatches.**
- All 49 header screenshot comparisons matched the original header exactly
  (only the search placeholder normalized in the test browser).
- Full Positions page and open Add modal matched the backup at all seven widths;
  the real-record Edit Position dialog also matched exactly.
- Original Add, Edit/Cancel, import, confirmation, search/help, mobile navigation,
  read-only Results postback, and responsive populated Results/Archives checks passed.
- Debug build and Web Forms precompilation passed.
- Static preservation guard passed, including every non-typographic CSS rule,
  original markup/handlers, protected Student/Login files, header/sidebar and assets.
- All **14 database table fingerprints and schema metadata** matched before/after.
- Artifacts (screenshots, computed measurements, assertions and DB fingerprints):
  `C:\Users\Genecy\AppData\Local\Temp\opencode\STIAdminHeaderReadOnly_7172efbd563446d2ad5e200d5afc3ee2`.
