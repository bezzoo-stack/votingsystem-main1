# Shared Admin header audit

## Source and backup

- Source of truth: the actual implemented `Admin/ManagePositions.aspx` header,
  its rules in `Content/ManagePositions.css`, and `Content/PositionIcons.svg`.
- Pre-change backup: `Backups/AdminHeader-20261126-132919` (Admin, Content,
  Controls, project file, existing tests, and compiled application DLL/PDB).
- No alternative design, icon library, font, or palette was introduced.

## Implementation

- `Controls/AdminHeader.ascx` reuses the original header structure and class names:
  `positions-topbar`, `positions-year`, `position-search`, `positions-tools`,
  `position-tool`, and `position-icon`. SVG search/help symbols still come from
  the unchanged `PositionIcons.svg` asset.
- `Content/AdminHeader.css` owns the extracted header and responsive rules. All
  seven pages load this file. The original desktop height (73px), margins,
  padding, gold label, 289px search field, typography, borders and colors remain.
- The original header inherited its page background. A behind-content background
  pseudo-element and isolated layout preserve that exact color **and the mobile
  sidebar's shadow** without recoloring other pages or changing the sidebar.
  The header is a relative containing block for this pseudo-element; its actual
  position, dimensions, and child rectangles match the original static header.
- Database titles come from the existing `ElectionService.GetVotingElection()`:
  newest active Open election within its voting window, otherwise newest active
  election. No hardcoded titles, inferred school years, or new selection policy.
  Effective status is included in the title tooltip/accessibility label. A closed
  fallback election is never described as active/open. With no election, the
  original `No active election` fallback remains.
- Selection is refreshed during pre-render, after existing postback handlers.
  Historical Results/Archives selections do not replace the system-current gold
  label; their existing content headings still identify the viewed election.
- `Content/AdminHeader.js` filters only rendered data, without submitting forms
  or changing any counts, voting rules, database records, or stored search state.

| Page | Quick search behavior |
| --- | --- |
| Dashboard | Existing statistic cards, voting progress, latest-election details |
| Manage Elections | Featured election and election record rows |
| Manage Positions | Original position-name filtering and inspector/help handlers retained |
| Manage Candidates | Candidate record fields, including election, position, name and program |
| Manage Students | Registry record fields; existing search moved into shared header, not duplicated |
| Election Results | Candidate/party/position rows and summary entries; original totals/shares retained |
| Election Archives | Archive rows, or historical voter/result rows in detail view |

All help buttons work. Search Enter cannot trigger an unrelated Web Forms action.
Clearing restores filtered content. Empty searches/results have honest feedback;
Results advises selecting/viewing an election when no rows are displayed.

## Preservation

Byte comparisons against the backup confirmed the only modified existing
application files are the seven requested Admin ASPX files,
`Content/ManagePositions.css` (header rules extracted), and the project content
registration. All Admin code-behind, sidebar, STI logo, fonts, SVG assets, other
existing styles, and Admin Login remain unchanged. Student/Login files were not
edited. Cards, tables, forms, modals, actions, authorization, and database services
were not redesigned or replaced. No schema/record changes or migrations.

## Verification

Run `Tests/Run-AdminHeaderReadOnlyTests.ps1` for reproducible live Web Forms checks
in a temporary copied site. All seven headers are compared against the untouched
backup at 1300, 1280, 1024, 820, 767, 375 and 320px (49 comparisons).
Screenshot comparisons require exact PNG hashes, with only placeholder text
normalized inside the test browser; there is no pixel-difference tolerance.
Computed styles/rectangles are compared independently. The behind-background
containing-block position is excluded from CSS-value equality, not from geometry
or screenshot equality.

The runner saves screenshots, measurements, assertions and before/after database
fingerprints under `%LOCALAPPDATA%\Temp\opencode`. It verifies all 14 actual
database tables and schema metadata remain unchanged. It neither creates a test
database nor changes records. The temporary session harness is not deployed.

The existing `Run-AdminDashboardReadOnlyTests.ps1` also passed: Debug build,
Web Forms precompilation, 17 SELECT-only application assertions, and unchanged
database table/schema fingerprints.

Verified November 26, 2026: **250 header browser assertions passed**, including
all 49 exact screenshot matches, existing dialog/menu checks, live searches,
Results postback, and archive-detail filtering. Debug build and all Web Forms
precompilation passed. All 14 database table fingerprints and schema metadata
matched before/after. Artifacts:
`C:\Users\Genecy\AppData\Local\Temp\opencode\STIAdminHeaderReadOnly_529d696bca7c4e0ba9a019f3bd5e0389`.
