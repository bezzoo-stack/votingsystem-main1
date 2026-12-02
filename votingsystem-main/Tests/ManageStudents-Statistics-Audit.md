# Manage Students statistics cards

## Scope and backup

- Reference inspected before implementation: `UI-References/Admin Portal - Manage Students.png`.
- Pre-implementation backup: `Backups/ManageStudents-20261126-190506`.
- Application changes: statistics markup in `Admin/ManageStudents.aspx`, presentation totals in its code-behind, page-scoped `Content/ManageStudents.css`, and its project content registration.
- Existing page markup/scripts are identical after removing the added section/link. Original handlers, authorization, validation, database calls, and rebind paths remain identical.
- Other admin pages, shared fonts/styles/header/Quick Search/sidebar, original STI logo, services and configuration are byte-identical to backup.

## Reference adaptation

- White cards, subtle shadow, 3px corners, 16px insets/gaps, upper-right 18px outline icons (1.8-unit strokes), large numerical row, right-aligned percentages, and 6px rounded progress bars.
- Reference colors sampled directly: white `#ffffff`, navy `#000f22`, green `#009e6d`, neutral `#74777e`, lavender track `#e2e7ff`.
- Three supported metrics replace four reference metrics: Registered Students, Active Students, Inactive Students. Equal columns fill the existing workspace; cards stack on narrow screens. No unsupported SIS clearance, census, quorum, auditing claims, reference actions, or fake values are added.
- Label/value typography uses the existing shared Manage Positions `position-metric` rules. The existing font family is not overridden. Mobile sizes also match Positions.
- Percentages are the actual share of registered students, rounded to one decimal; an empty registry yields zero rather than division by zero.
- Inactive uses the reference neutral clock/progress treatment, not an invented clearance/rejection status.

## Database integration

`BindGrid()` counts the exact `StudentService.GetAll()` result already used by the registry. Active follows the existing `Student.IsActive` flag; inactive is total minus active. No additional production SQL query, service/schema change, election eligibility interpretation, or business rule is introduced.

The existing successful registration, edit/activation change, import, and deletion handlers already call `BindGrid()`, so those same calls refresh the cards. Presentation totals persist through ViewState on edit/validation postbacks, matching the retained grid. Quick Search remains a table filter and does not change full-registry statistics.

## Verification — November 26, 2026

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-ManageStudentsReadOnlyTests.ps1
```

- Application build and real Web Forms precompilation passed.
- **73 automated assertions passed**, including browser checks at 1300, 1280, 1024, 820, 767, 375, and 320px.
- All seven shared-header screenshots matched the pre-change page exactly. Original sidebar/logo, table, forms, buttons and title markup/styles were preserved. Metric labels/values matched Positions typography at every width.
- Independent SQL queries matched all displayed totals: **5 registered, 5 active, 0 inactive** at verification time. Repeated execution of the real `BindGrid()` refreshed rather than accumulated totals. Empty/mixed percentage calculations were checked using in-memory presentation state only.
- Quick Search/clear, shared Help, registration/import open/cancel, client validation, server validation postback, and existing read-only Edit/cancel passed without JavaScript exceptions.
- Valid saves/imports/deletes were deliberately not executed against existing records. Their unchanged handlers and existing successful-operation refresh calls were verified against the backup instead.
- **All 14 database table fingerprints and schema metadata matched before/after.** No records, accounts, schema, or database fixtures were created or modified. Authentication bootstrap exists only in the temporary copied test site, not the application.
- Actual card screenshots were reviewed alongside the reference. Different counts and three supported metrics are intentional; reference numbers were not copied.

Artifacts (screenshots, reference comparison, assertions, SQL totals, preservation comparisons, build outputs, and database fingerprints):

`C:\Users\Genecy\AppData\Local\Temp\opencode\STIStudentsReadOnly_34f2ebe38a27474f877f686596f75ce3`
