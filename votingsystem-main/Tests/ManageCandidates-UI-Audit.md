# Manage Candidates reference redesign

## Reference and backup

- Inspected `UI-References/Admin Portal - Manage Candidates.png` before implementation.
- Backup: `Backups/ManageCandidates-20261126-141854` (candidate page/code-behind,
  project, compiled application, and protected pages/styles/assets/services/config).
- Modified application files: `Admin/ManageCandidates.aspx`, its code-behind, and
  three project content registrations. Added candidate-only CSS, JS, and SVG assets.
  No other page, shared stylesheet, header/sidebar component, font, icon asset,
  Student/Login file, database service, configuration, or port setting was changed.

## Reference mapping

| Reference element | Implemented adaptation |
| --- | --- |
| Heading/subtitle and primary register action | Existing shared typography; Register opens the existing form in a shared-style native dialog |
| Four metric cards | Actual visible candidate records, distinct represented PositionIDs, recorded party/groups, and enabled records |
| Photo-led candidate rows | Original `gvCandidates` GridView with reference-style flat white rows and pale lavender header/dividers |
| Candidate name and ID | Real name, linked student ID (or honest missing-data text), candidate ID, and election title |
| Running-position symbol | Reference-style star/medal for explicitly named President/Vice President; ballot symbol for other actual position names |
| Party/slate labels | Actual recorded party/group names; navy/gold distinguish real affiliations, neutral for missing data or literal Independent |
| Academic profile | Actual Program and YearLevel only; no invented GPA, honor, year descriptions, or verified state |
| Accreditation badge | Actual existing Active/Inactive record status instead; never claims accreditation |
| Book/details symbol | Native disclosure of the existing full platform and candidate ID, not an unsupported credential/audit feature |
| Edit and activation actions | Original ASP.NET buttons/commands, labels, arguments, and archive visibility rules retained |
| Footer | Actual visible/total row count, updated after shared Quick Search; no checksum/auditing claims |

Omitted unsupported GPA, accreditation/verification/auditing, slates certification,
filing deadlines/status, Export Masterlist, duplicate secondary search, filters,
list/grid toggles, notifications, account placeholders and fake candidate data.
The existing page has election/position **form selections**, not registry filters;
those exact server controls and selection logic remain, without inventing filters.

## Integration and preservation

- `Controls/AdminHeader.ascx`, `Content/AdminHeader.css`, `Content/AdminHeader.js`,
  `Controls/AdminSidebar.ascx`, original STI logo and shared font files are unchanged.
  The candidate page retains its original header attributes/help/search configuration.
- `Content/ManageCandidates.css` contains geometry/colors only: no font-family,
  font-size, font-weight, line-height or tracking overrides. Existing shared
  `page-title`, `page-description`, `section-title`, `position-metric`, `badge`,
  form and button typography supplies the reference hierarchy from Manage Positions.
- The Add/Edit dialog uses the existing `student-modal` head/body/footer styling,
  Positions/Elections 580px maximum width, native backdrop/focus behavior, and a
  scrolling body for the longer candidate form. No new modal theme was created.
- Every original server control ID, GridView command, argument, save/cancel handler,
  validation, dropdown binding, duplicate check, photo upload/retention rule,
  archive guard and persistence call remains. Existing business-handler bodies are
  verified identical apart from presentation-only modal-open flags.
- Original candidate query/order/list scope is retained through
  `CandidateService.GetAdminGrid()`. Additional image/platform/PositionID display
  data comes from the existing `CandidateService.GetById()`; no schema/service
  modification. A request-local presentation cache avoids duplicate enrichment.
- Metrics describe **all listed election records**, not only the gold header's
  system-current election. Enabled is the existing candidate activation flag,
  not an accreditation or open-election claim. Archived rows stay read-only.
- Photos use existing local stored paths and the existing supported file types.
  Missing/broken photos show a neutral silhouette, never stock/fake portraits.
- Quick Search still uses the unchanged shared table filter. Page-only JavaScript
  reads its hidden-row state to update the footer count; it adds no filter policy,
  network request or database mutation. Clear restores all rows.
- Because the registry now precedes the form, implicit submission from an open
  dialog is routed to the original Save control rather than the first row action.
  The regression check cancels submission before any request; explicit registry
  commands outside the dialog keep their original behavior.
- Native Details exposes the complete HTML-encoded platform, preserving line breaks.
  Database text is not rendered as raw HTML.

## Verification

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-ManageCandidatesReadOnlyTests.ps1
node .\Tests\Verify-ManageCandidatesScope.cjs
```

The runner builds/precompiles a temporary copied site, compares header screenshots
and sidebar geometry/styles with the pre-change page, checks original fonts and
shared Positions typography, and captures the actual redesigned page at 1300,
1280, 1024, 820, 767, 375 and 320px. It produces
`candidates-reference-side-by-side.png` using the actual database-backed screenshot
and original reference; differing names/counts/portraits are not fabricated to match.

Each displayed candidate field and every metric is compared with actual service
data. Tests cover Quick Search by all original fields, clearing/counts, details,
shared Help, Add/Cancel/Escape/focus, native modal scrolling, existing required-field
validation, and the existing Edit/Cancel handler. A token-gated **temporary-only**
preview exercises read-only Edit when all actual visible candidates are archived;
production buttons remain hidden by the unchanged archive policy. An archived
save is tested only where its existing early guard rejects it before upload/write.

No valid candidate Save, Enable or Deactivate is submitted against actual records,
because the task forbids changing them. Their original command/persistence logic
is independently byte-compared with the backup instead. No test database, record,
election, account, schema, or archive is created or modified. All actual table and
schema fingerprints must match before/after. Test bootstrap/preview pages exist
only in the temporary site and are not deployed.

## Verified result — November 26, 2026

- **156 browser assertions passed** across seven desktop/tablet/mobile widths.
- **96 static scope/preservation assertions passed**: all other pages, shared
  fonts/header/sidebar/assets, services, validation/persistence handler bodies,
  server control IDs, and project/port settings are preserved.
- All seven candidate header screenshots matched the pre-redesign header exactly.
  Sidebar geometry/styles, shared typography, 40px reference portrait tiles,
  all displayed database fields and derived metrics passed independent checks.
- Quick Search/counts, details, Help, Add/Cancel/Escape/focus, implicit-submit
  safety, responsive scrolling forms, required-field validation, read-only Edit,
  archive Save rejection and Edit Cancel passed without modifying records.
- Application Debug build, live-root build, and Web Forms precompilation passed.
- All **14 actual database table fingerprints and schema metadata** matched.
- Reviewed actual screenshot beside the reference. Unsupported reference features
  and fake data were intentionally omitted rather than reproduced as decoration.
- Screenshots, side-by-side comparison, typography/data comparisons, assertions,
  build outputs and before/after DB fingerprints:
  `C:\Users\Genecy\AppData\Local\Temp\opencode\STICandidatesReadOnly_31da19c68fc144dfa6c3db7a45509cab`.
