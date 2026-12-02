# Login and voting regression tests

## Logo-only sidebar branding

```powershell
node .\Tests\Verify-SidebarBranding.cjs
```

Offline Chrome checks use the actual shared sidebar/header markup and styles at
1280, 1024, 820, 767, 375 and 320px. They verify centered logo-only sidebar branding,
visible non-sidebar titles, the mobile Menu toggle, and consistent stylesheet
versions across all seven sidebar pages. Pass a pre-change `Admin.css` path as an
optional argument to also compare original logo dimensions, navigation styles,
icons, active indicators, transitions and non-sidebar typography. No database access.

## Shared Admin / Student motion

```powershell
node .\Tests\Verify-UIMotion.cjs
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -LiveSchema -MotionBrowserTests
```

Runs real Chrome against offline fixtures using the actual shared CSS/JavaScript;
no server, accounts, database access, or npm dependencies. Covers count formatting,
rapid/decreasing updates, progress accuracy, UpdatePanel-style node replacement,
one-time entrances, idempotent initialization, reduced-motion changes, existing
modal types, native candidate selection and Skip/Clear, and responsive overflow.
The second command builds/precompiles all Web Forms pages, runs the existing
transactional voting regressions, and additionally checks real Admin pages/Add
modals/results postbacks, Welcome-hosted Student Login, ballot/review/submission,
the database-confirmed checkmark, and re-login duplicate prevention. It uses only
the runner's disposable database/accounts, never application records.

`Content/shared-theme.css` owns all motion keyframes/transitions;
`Content/UIMotion.js` only animates rendered values and initializes entrances once
per document. `Sys.Application.load` and a filtered `MutationObserver` handle
partial updates without replaying page/card entrances. No automatic tally polling
is introduced; the existing Live Tally navigation remains unchanged. No submission
or navigation is intercepted or delayed. The success checkmark is only in
`Student/Success.aspx`, behind its unchanged database-backed `HasVoted` check.

## Admin typography (Manage Positions visual standard)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-AdminHeaderReadOnlyTests.ps1 -TypographyTests
node .\Tests\Verify-AdminTypographyScope.cjs
```

Includes the existing shared-header checks and compares the seven Admin pages
with the untouched pre-typography backup at seven desktop/tablet/mobile widths.
Checks computed font families, sizes, weights, spacing, line heights, and text
colors by role; retains semantic status/validation colors. Positions is card-based,
so its inherited shared table/message CSS is sampled with temporary browser-only
specimens rather than invented database records. The entire Manage Positions page
must remain screenshot-identical to the backup, not merely its top header.

Also compares existing layout/background/border/card/modal CSS with each page's
backup, captures full-page and open-modal screenshots, verifies original Inter
font loading and page overflow, and inspects populated Results after the existing
read-only View Results postback. All original header/search/dialog checks still
run. No database writes, schema changes, migrations, or business-logic changes.
All database table and schema fingerprints must match before/after.
The static scope guard independently verifies unchanged non-typographic CSS,
page markup/handlers, Student/Login files, header/sidebar, and original assets.

Default typography baseline: `Backups/AdminTypography-20261126-134816`.
See [AdminTypography-UI-Audit.md](AdminTypography-UI-Audit.md).

## Shared Admin header (original Manage Positions implementation)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-AdminHeaderReadOnlyTests.ps1
```

Builds/precompiles a temporary copied site and renders the seven real Admin pages
in Chrome. The untouched pre-change Manage Positions page/CSS from
`Backups/AdminHeader-20261126-132919` is the visual oracle. At 1300, 1280, 1024,
820, 767, 375 and 320px, header geometry, computed typography/borders/SVG styles,
and screenshot hashes must match. Only the placeholder is temporarily normalized
in the test browser for screenshot comparison; deployed placeholders stay page-specific.

Also checks real database-backed current election title/status, functional searches,
help, clearing, Enter prevention, existing dialog opening/closing, mobile navigation,
the existing read-only Results postback, and archive detail filtering. A token-gated
session-only harness exists **only in the temporary copy**; it creates no accounts,
records or credentials and does not change deployed authentication. No database is
created, migrated, seeded, or modified. Automatic archiving must stay paused, and
all database table/schema fingerprints must match before/after. Screenshots and
JSON measurements are saved under the reported `%LOCALAPPDATA%\Temp\opencode` path.

See [AdminHeader-UI-Audit.md](AdminHeader-UI-Audit.md) for implementation and scope.

## Manage Positions reference layout

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -PositionBrowserTests
```

Runs the existing integration suite plus live Chrome checks for SQL-backed position
cards, inspector selection, search, add/edit validation, display-order editing,
enable/disable, three live metrics, help/navigation, and print layout. Screenshots at 1300, 1280,
820, 375 and 320px are saved in the reported temporary artifacts directory.
Long reference titles are used only in the disposable test database, never in
the application's actual data. The existing STI logo/sidebar remain shared.

The page displays actual election filings and eligible-roster counts. Eligibility
remains election-wide; the reference's position-specific restrictions and ballot
locking are not invented. Validate checks visible configuration without locking
or publishing anything; Disable retains the existing reversible behavior.

See [ManagePositions-UI-Audit.md](ManagePositions-UI-Audit.md) for the cleanup audit,
backup location, retained functionality, metric definitions and verification results.

## Admin Dashboard election participation (SELECT-only)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-AdminDashboardReadOnlyTests.ps1 -BrowserTests
```

Use this dedicated runner when database writes/test ballots are forbidden. Unlike
the integration runner below, it creates no database, records, elections, votes or
temporary SQL tables and runs no migrations. It builds/precompiles a copied site,
executes read-only service checks against the configured database, and uses
SELECT-only CTE fixtures for hypothetical cases. All 13 table fingerprints and
schema metadata are compared before/after. The automatic-archiving setting must
remain false. No live-site request is made, so Global.asax reconciliation cannot
be triggered by these checks.

The dashboard resolves `ElectionService.GetVotingElection()` once per request:
the newest active Open election within its voting window, otherwise the newest
active election. Both participation cards and Voting Progress share one
`AdminService.GetElectionParticipation(ElectionID)` result. A non-null
`EligibilityCapturedAt` selects that election's frozen eligible roster, even if
the roster is empty. Without a captured roster, currently active students are
used consistently with current voting eligibility; a note explicitly says this
is not historical turnout. Snapshot roster members are not filtered by today's
account activation state.

Voted means distinct eligible students with a `Votes` header for exactly that
ElectionID, not candidate-detail rows or votes from another election. Not yet
voted = eligible - voted; progress = voted / eligible * 100, or 0% for zero
eligible students. Registered Students retains its separate all-account count;
other dashboard statistic definitions remain unchanged.

Checks cover snapshot/fallback eligibility, captured empty rosters, later account
deactivation, no current/missing election, duplicate vote rows, out-of-roster
records, previous-election exclusion, hypothetical future zero-vote elections,
fractional progress, both card/progress bindings, and preserved other totals.
Chrome checks the static preview generated from actual ASPX/bound labels at 1280,
820, 375 and 320px. This verifies layout, not an authenticated live HTTP request;
it does not fabricate login credentials or bypass the deployed admin gate.

Verified November 20, 2026: **17 read-only application assertions**, **12 offline
Chrome assertions**, Debug build and Web Forms precompilation passed. Election #4
was current with **5 eligible, 1 voted, 4 not yet voted and 20% progress**. All
database data/schema fingerprints matched, including Elections #1/#4 and archives.

## Partial voting / undervoting

Every position is optional. At least one valid candidate is required across the
whole ballot; a single-choice position still allows only one candidate and a
multi-seat position still enforces its configured `MaxVotes`. Omitted, empty and
null per-position lists mean **skipped**. A null entire ballot is invalid.
The obsolete `Voting.RequireAllPositions` setting has been removed so a setting
cannot accidentally reinstate mandatory positions.

- Dashboard shows optional hints and **Skip / Clear Selection** controls, including
  for radio buttons. JavaScript checks empty ballots and position maximums; server
  parsing and `ValidateBallot` independently enforce these rules, candidate
  ownership/activity and known election positions. Back/Edit restores selections.
- Review lists only positions with selected candidates; no skipped-position section is displayed. For a
  partial ballot, **Confirm Vote** first displays this server-side question:
  “You have skipped some positions. Your selected votes will still be counted.
  Do you want to continue?” **Yes** submits; **No** returns to review without
  saving. This also works without JavaScript. A protected ViewState signature
  ties confirmation to the displayed election, limits, selections and skips;
  changing the session ballot in another tab requires fresh review.
- `CastVote` retains eligibility/window checks, locking, transaction rollback,
  unique duplicate-vote protection, post-commit events and private stream logging.
  It stores one `Votes` header and only selected unique `VoteDetails`. No skipped
  position rows are created. The header marks a partial voter VOTED and prevents
  another ballot in that election.
- No application schema, archive service or archive triggers were changed.
  Archive participation uses `Votes` headers; results aggregate selected details.
  The tests verify these counting semantics without closing/archiving an election
  or generating archive snapshots. New archive snapshots are deliberately not
  exercised by the partial-voting suite.

Run without archive switches to avoid executing any migration:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -LiveSchema -BrowserTests
```

Both commands create only a fresh disposable base-schema fixture and use copied
site configuration with automatic archiving **false**. `-LiveSchema` selects the
current base-schema definition; it does not connect to the real application data
or install archives. Existing archive switches below intentionally run migrations
in disposable databases and are **not** part of this partial-voting verification.

Additional tests cover partial single/multi-seat ballots, null/omitted/empty skips,
all-skipped rejection, overvotes, duplicate IDs, unknown positions, invalid
candidates, selected-only review/storage/counting, partial-voter status,
concurrent duplicates, real HTTP Yes/No confirmation, forged confirmation posts,
stale tabs, Back/Edit restoration and re-login blocking. `Verify-PartialVoting.cjs`
adds real Chrome client-validation, radio clearing and confirmation-layout checks
at 1280, 375 and 320px. Test submissions use disposable accounts only.

Verified on November 20, 2026: first base-schema run passed **201 integration
assertions**; the current-schema/Chrome run passed **203 integration assertions**
and **335 browser assertions** (including the existing UI/login regressions).
Application build and all Web Forms precompilation passed. Production database
preservation is checked separately with read-only before/after fingerprints;
these commands never submit real ballots.

## Election Archive tests

See [ElectionArchives.md](../Database_Scripts/ElectionArchives.md) for activation,
schema, cutoff/legacy handling, scheduling limitations, integrity and privacy.
Production migration is an explicit administrator action, never a test-run side effect.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveTests -LiveSchema
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveTests
```

Both commands use disposable databases, build outside the running site's bin/obj,
apply the additive migration twice, and precompile/exercise actual Web Forms pages.
Run without `-ArchiveTests` for the original suite and pre-migration compatibility.

### Development-only automatic-archiving pause

See [ElectionArchivesDevelopment.md](../Database_Scripts/ElectionArchivesDevelopment.md)
before activating tables while preserving an expired test election.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveDevelopmentTests -LiveSchema
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveDevelopmentTests -LiveSchema -ReleaseBuild
```

Actual results: **59 Debug policy/integration assertions**, **23 Release assertions**,
plus the existing **88 archive assertions per schema** and **151 regression assertions**
all passed. The new suite checks real localhost IIS Express, all automatic service
entry points, unchanged expired election data, manual Close, deadline/cutoff/duplicate
protection, re-enabling and Release/debug=false safeguards. Its temporary probe exists
only in the disposable copied site, not in the real project/deployment. Enabled-mode
suites set the flag true only in their copied config; the actual project's flag stays false.

Run from Windows PowerShell with .NET Framework 4.8, SQL Server (Windows authentication with permission to create a database), and IIS Express installed:

```powershell
powershell -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1
```

Use `-SqlServer '.\SQLEXPRESS'` or `-IisExpress 'path\iisexpress.exe'` if needed.

For live Home/login modal tests in Chrome, install Node.js 22+ and Chrome, then run:

```powershell
powershell -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -BrowserTests
```

No npm packages are required. Set `STI_CHROME_PATH` if Chrome is installed in a different location. The browser tests use the runner's disposable accounts/database and an isolated browser profile, and cover student/admin forms at desktop/mobile widths, real postbacks, invalid credentials, lost session cookies, blue/navy buttons, backdrop styling, X/Escape, focus trapping/restoration, standalone login URLs, and full-window success redirects.

`Verify-UILayout.cjs` runs through the same browser-test entry point. It checks Home, both standalone logins, both dashboards, Student Information/Review/Success, all four management pages, populated results/summary, registry/import modals, and the error page at 1280, 820, 375 and 320px widths. It exercises actual empty-form validation, stresses normal flow with long multiline/unbroken warnings, checks label/control and action-button geometry, hidden messages, page overflow, and modal body scrolling. Desktop/mobile screenshots are saved in the disposable test artifacts. Logout behavior remains covered by the HTTP integration tests because those pages redirect immediately.

## Shared UI conventions

- `Content/shared-theme.css` owns typography, spacing/radius/color tokens and common cards, buttons, fields, tables and validation. `Style.css` and `Admin.css` own entry/student layouts and Admin/sidebar/modal layouts respectively.
- Use `.message` with `.message-error`, `.message-warning`, `.message-info` or `.message-success` for page/form feedback below its heading. ASP.NET Label renders a span; these classes deliberately use normal **block flow**, automatic height and wrapping.
- `.validation-message` is the matching field-level error block, placed after its control. `.field-error` / `aria-invalid="true"` highlight a control; `.field-hint` is secondary help text. Existing validation rules and handlers are unchanged.
- `.form-actions` groups wrapping buttons; `.section-gap` replaces one-off inline top margins. Keep management fields inside `.field` and `.admin-form-grid`. Tables belong inside `.table-wrap` so horizontal scrolling stays local, not on the whole page.
- Respect `hidden` for inactive messages and modal content. Do not position feedback absolutely, use negative message margins, or constrain a message to a fixed height. Registry/import modal bodies scroll independently while their heading/actions remain accessible.
- Every entry page uses the same stylesheet version so the browser does not combine cached pre-update rules with the current theme. Login form ownership, Web Forms control IDs/events, navigation, sessions and redirects must remain unchanged.

The runner builds the application and precompiles every ASPX/ASCX page. It copies the site to a unique temporary directory and creates a separate `STIVotingTests_<guid>` database. It never runs the destructive provisioning scripts against `STIVotingSystem`, changes its connection string, or touches its records. The test database is dropped afterward; test artifacts and IIS logs remain under `%LOCALAPPDATA%\Temp\opencode`.

Tests cover password hashing/reset, valid/invalid/inactive student login, Information-first navigation, hidden dashboard navigation, direct GET/POST restrictions, Continue authorization, repeated navigation, election changes and stale forms, protected pages, session binding and logout, election windows/status/activation, invalid ballots, atomic submission, concurrent duplicate requests, refresh/re-login, confirmation, administrator login/password reset, and operation with/without the legacy verification table.

## IT1811: Delegates and Events

`Classes/VotingService.cs` centralizes reusable ballot validation and transactional persistence. The student voting/review pages and their button handlers continue to call that same service. Partial voting changes validation and review presentation, not the existing delegate/event contract, authentication, database schema or shared CSS.

- **Delegate:** `VoteSubmittedEventHandler(object sender, EventArgs e)` defines the signature of a notification handler.
- **Event:** `VotingService.VoteSubmitted` allows subscribing/unsubscribing with `+=` / `-=`. Only the service can raise it.
- **Subscription:** the service's static constructor registers `VoteSubmitted += RecordVotingActivity` once per application domain. It is not registered in `Page_Load`, so postbacks cannot accumulate page handlers.
- **Invocation:** `CastVote` validates and saves the ballot in the existing transaction. Only after `tx.Commit()` succeeds and the connection is closed does it call `OnVoteSubmitted()`. Rejected/rolled-back attempts return without raising the event.
- **Meaningful subscriber:** `RecordVotingActivity` appends one generic activity entry to `App_Data/VotingActivity.log`. The event uses a null sender and `EventArgs.Empty`, so it exposes no voter or ballot information. Each log entry contains only the UTC date and `VoteSubmitted | A ballot was saved successfully.` No precise time, student/election/vote IDs, IP/session information, candidates or selections are included.
- **Failure isolation:** each subscriber runs independently. A logging/subscriber exception cannot undo an already committed ballot, change `Success` to an error, or stop later subscribers. Logging is best-effort, not a durable audit queue; a failed write produces a generic trace warning without sensitive exception details. The web application identity needs write permission to its protected `App_Data` folder for the file log to be recorded.

Additional integration checks verify that a subscriber can read the committed vote and all details using a separate SQL connection, one notification/entry is produced per successful save, invalid/duplicate/concurrent duplicate attempts cannot produce extra events, event/log contents remain private, and subscriber exceptions or an exclusively locked log file do not alter voting results. Temporary test subscribers are always removed in `finally` blocks. The HTTP confirmation test also checks the actual web application's log, including after refresh and re-login.

## Student navigation

Login always redirects to `Student/Information.aspx`. Only Student Information and Log out appear initially. Continue to Voting checks the active student, election status/window, and existing votes on the server before granting session-bound access for the selected election. The application retains its existing automatic election-selection policy; no database schema or administrator-page changes are needed.

Dashboard and Review check this permission on every request, including postbacks. Information shows the dashboard tab only while permission remains valid. Permission and pending ballots are cleared when the selected election changes or eligibility is lost, and on logout/new login/session expiration. A stale Information form cannot grant access to a replacement election without review and a fresh Continue click. Final vote submission retains its transactional eligibility and duplicate-vote checks.

## Home login modals

The Home selection modal hosts the existing `Student/Login.aspx` or `Admin/Login.aspx` in a same-origin iframe with `?modal=1`. Each login page retains its own ASP.NET form, controls, event handlers and credential validation; authentication is not duplicated in Home or JavaScript. `Content/LoginModal.js` manages presentation, resizing, focus and closing only. Once the server redirects the frame to Student Information or Admin Dashboard, the Home controller navigates the full window to that same destination.

Direct login URLs still show standalone, centered modal-style forms. Invalid postbacks keep errors inside the current modal. Same-origin/source checks restrict frame messages, and closing discards the frame's input values. The obsolete Admin login client-side reload-to-Home script was replaced by the shared modal controller; server-side redirects and authentication code are unchanged.

## Deployment

- Deploy the rebuilt DLL, updated pages/configuration, and CSS. Remove the obsolete `Student/OTP.aspx`, `Student/OTP.aspx.cs`, and `Classes/OtpService.cs` from any existing deployment as well.
- No database migration or reseeding is needed. Keep existing students, password hashes, elections, votes, and unique voting indexes unchanged.
- `OTPRecords` is retained for compatibility; login and voting never access it. Its only runtime reference is cleanup during an explicit administrator-requested student deletion, to satisfy the legacy foreign key. Historical database provisioning scripts are not upgrade scripts and must not be run against existing data.
- Restart the application on deployment to invalidate old sessions. Student authentication now requires a fresh per-login HttpOnly, SameSite cookie bound to the server session.
- Use HTTPS in production. Set `<httpCookies httpOnlyCookies="true" sameSite="Lax" requireSSL="true" />` on the HTTPS deployment. The extra student binding cookie is automatically Secure on HTTPS; localhost HTTP remains available for development. Never transmit passwords over public HTTP.
- Administrators issue/reset passwords through **Manage Students**. Enter a new password while editing; leave it blank to retain the existing hash. Existing passwords cannot be retrieved or displayed.
