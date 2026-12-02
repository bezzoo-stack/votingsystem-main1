# Election Archives details — Results design reuse

## Backup and scope

- Backup: `Backups/ArchiveDetails-20261126-202517`.
- Reference: the existing compact `Admin/Results.aspx` and unchanged `Content/Results.css`.
- Application changes: `Admin/ElectionArchives.aspx`, its code-behind, details-only additions to `Content/ElectionArchives.css`, new `Content/ElectionArchiveDetails.js`, and one project content registration.
- The archive page loads the existing Results stylesheet and opts into its `admin-results` scope only after a valid details record is loaded. The list has no Results class.
- All other pages, Results CSS/JS, shared typography/fonts/icons/header/sidebar/logo, services, existing tests, port settings and configuration are byte-identical to backup.

## Design and historical data

- Summary, four statistic cards, numbered position containers, lavender positive leaders, navy candidate bars, gold turnout bar, 40px initials, 12px candidate gaps and 8px bars reuse the Results classes directly.
- Desktop statistics have four equal columns. The existing two-column arrangement is used below 900px so longer archived labels and two-decimal participation remain readable without smaller fonts. Values/labels may wrap safely; no progress-bar overlap is allowed.
- The highlighted Election Information card has eight responsive lavender cells: election ID, separate start/end voting period, original/final colored badges and arrow, release rule, closed timestamp, administrator/reason, archived UTC timestamp, and cutoff.
- Timestamp formatting remains the original `MMM dd, yyyy HH:mm:ss`. UTC archive timestamps are not converted to local time. Server-local schedules, closure/cutoff times, original reasons, administrator values and history notes remain available.
- Statistics retain the exact existing archived-field bindings and two-decimal participation. Unknown eligibility/non-voter/participation values stay **Unavailable**; current student or current-election counts are never substituted. Known zero snapshots remain zero. The decorative gold bar uses the stored percentage (bounded to its track).
- Original participation GridViews and their data sources/availability checks remain unchanged. They show participation only, never individual candidate selections.
- Candidate results still come exclusively from `ElectionArchiveService.GetResults(selectedArchiveId)`. The existing nested GridView and data-binding handler are retained, with one card template per row. Only in-memory presentation columns are added.
- Vote shares are candidate votes divided by that position's archived vote total, not ballot totals. Stored Winner/Tie outcomes are used without a new winner policy. Zero votes produce no winner/highlight. Multiple-selection totals never invent abstentions or seats.
- Historical candidate photos are not stored in archive snapshots. Initials from archived names are used instead of presenting today's photos as historical records. No current student/candidate query was added.
- A details-only Quick Search adapter handles card rows; the shared script still filters the existing student participation tables. Archive-list searching and delete-dialog code are unchanged.

## Verification — November 26, 2026

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-ArchiveDetailsReadOnlyTests.ps1
```

- Application Debug build, live-root build and Web Forms precompilation passed.
- **210 assertions passed** with real Chrome/Web Forms at 1300, 1240, 1024, 820, 767, 375 and 320px.
- Archive-list screenshots are pixel-identical to the original at every width; shared-header screenshots also match. Original list/actions/dialog markup and authorization/delete/archiving handlers were compared with the backup.
- Summary/statistic/candidate role fonts, sizes, weights, line heights, colors, padding, gaps, strokes, corners and shadows match the existing Results reference. No new archive font declarations were introduced. Compact initials/bars and no-overlap/no-overflow checks passed.
- Actual Archive #4: **5 eligible, 3 voted/ballots, 2 did not vote, 60.00% participation**. Every information field, timestamp, student participation record, archived candidate count/share/outcome and gold-bar width matched independent SQL reads.
- Only Archive #4 is currently visible; #1 remains soft-deleted and inaccessible. No records were restored. Switching to unavailable/zero snapshots and back was tested with temporary, in-memory rendering fixtures; this did not create an archive or modify the database. Ties, zero-vote outcomes and multiple-selection denominators were also checked in memory.
- All Archives navigation, shared Help, Quick Search/clear/position search, original delete-confirmation open/cancel and invalid/deleted archive validation passed. No delete confirmation was submitted, and no database fixture/account/election was created.
- Development/automatic-archiving warnings, history notes, original non-voter-unavailable warning and read-only/privacy restrictions were preserved. No JavaScript exceptions occurred.
- **All 14 actual database table fingerprints and schema metadata matched before/after.** Bootstrap/preview endpoints exist only in the temporary copied verification site, not the application.
- Actual browser screenshots were reviewed against Election Results. Narrow-screen archived labels/precision were refined without changing typography or the reference page.

Artifacts: `C:\Users\Genecy\AppData\Local\Temp\opencode\STIArchiveDetailsReadOnly_e1b5794d6b1741c4971c3b3f6000fafb`.
