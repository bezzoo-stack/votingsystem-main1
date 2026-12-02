# Election Results reference display

## Reference, backup and scope

- Reference inspected before implementation: `UI-References/Admin Portal - Election Results.png`.
- Backup: `Backups/Results-20261126-192644` (existing pages, styles/assets, services, controls, configuration, project, tests, and compiled application).
- Application changes are limited to `Admin/Results.aspx`, its code-behind, two project content registrations, and new page-local `Content/Results.css` / `Content/Results.js`.
- All other pages, shared fonts/styles, icon libraries, header, Quick Search implementation, STI logo/sidebar, services, records/schema, and port/configuration settings are unchanged.

## Reference mapping

- White election summary shows the selected election's real title, effective status, configured period, and participation provenance. No academic year, timestamp, live state or verification claim is invented.
- Four equal 146px-minimum white statistic cards stay in one row at desktop/tablet widths, with 16px gaps/insets, top-right existing-library outline icons, aligned numerical values, and the reference's gold turnout bar. Mobile uses two columns.
- Numbered white position containers retain database order and display real total position votes.
- Candidate cards use 54px photo/initial tiles, name/party, large right-aligned vote percentages, actual vote counts, and 12px rounded progress bars. Positive highest-voted candidates use sampled lavender `#f2f3ff` and navy `#0b2642`; trailing bars use pale lavender.
- All font families and type roles remain shared: Positions metric label/value typography, existing Results heading/name typography, and existing metadata typography. Unknown participation uses the existing section/metadata scale rather than a fabricated number.
- Unsupported category filters, precincts, quorum, projected outcomes, auditing/hashes, publishing/export/PDF actions, and constitutional descriptions are omitted.
- The original winners/leading summary and every original ASP.NET server control remain available. The existing dropdown, View Results postback, selected-election Refresh behavior, and result visibility guards remain intact.

## Data and outcome rules

- Result rows still come from the unchanged `ElectionService.GetResults(selectedElectionId)`, which uses sealed archive results when archived. No current-election shortcut, new vote query, or cross-election candidate aggregation is used for the displayed tally.
- Archive participation cards use saved `TotalVoted`, nullable `TotalEligible`, `TotalNotVoted`, and `ParticipationPercentage`, requiring captured eligibility. For non-archived elections, existing participation-service data is displayed only when a captured roster exists and the counted ballots match that cohort.
- Without a reliable captured roster, eligible voters, did-not-vote, and turnout say **Unavailable**. Today's active students are never substituted for a historical denominator. Explicitly captured zero eligibility remains a real zero.
- Candidate percentages preserve `votes / total position votes * 100`, displayed to one decimal. They are not turnout percentages. Multiple selections can make position-vote totals exceed ballots, so no invented abstention counts are shown.
- Candidate badges are taken from the existing `BuildSummary()` determination: unique positive top vote is Winner only after closure; otherwise Leading Candidate. Tied top votes retain Tie / Tied lead. Zero votes never receive a leading/winner highlight. `MaxVotes` is the existing per-ballot selection limit, not a newly invented multi-seat winner policy.
- Live multi-selection limits may be described when available. Historical selection limits were not snapshotted, so today's position configuration is not presented as historical fact.
- Available uploaded candidate photos are presentation-only; names, parties, counts and labels remain snapshot-derived. The archive does not store photo snapshots. Missing/failed photos show HTML-encoded initials. App-relative image paths use the existing supported extensions/path-safety pattern.
- A page-local Quick Search adapter filters cards and position containers while the unchanged shared handler continues filtering original summary entries. Searching never changes vote totals or percentage denominators.

## Verification

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-ResultsReadOnlyTests.ps1
```

- Debug build and real Web Forms precompilation passed.
- **115 automated assertions passed** at 1300, 1240, 1024, 820, 767, 375 and 320px.
- Header screenshots matched the pre-change page exactly at every width. Original logo/sidebar geometry, markup/styles, election-control typography, and shared Positions metric typography were verified.
- All four desktop cards share one row and aligned value baselines. Sampled highlight/bar colors and 12px bar geometry were checked. No horizontal page overflow was found.
- Real selected Election #4: **3 ballots, 60.0% turnout, 5 eligible voters, 2 did not vote**, matching independent SQL/archive reads. Every candidate's name, party, votes, share, bar width and outcome matched; the original summary HTML remained identical.
- View Results, validation, Refresh/selection retention, repeated selection, Quick Search/clear/position search, shared Help, initials fallback, failed-photo fallback and stale-results clearing passed without JavaScript exceptions.
- Only Election #4 is currently visible in the real dropdown; Election #1 is soft-deleted. It was not restored or exposed. Cross-election result-group replacement, stale deleted-election rejection, unavailable eligibility, provisional/closed labels, ties, zero votes and multi-selection denominators were additionally checked with in-memory presentation fixtures, never database fixtures.
- All original handlers/visibility/selection policies were compared with the backup. `BuildSummary()` differs only by recording its already-determined labels for the candidate cards. No winner or vote-counting policy was replaced.
- **All 14 database table fingerprints and schema metadata matched before/after.** No election, vote, student, account, schema or archive was created/modified. Token-gated authentication/bootstrap code exists only in the temporary copied test site and is not deployed.
- Reviewed actual desktop/mobile browser images beside the reference, then refined metric baseline alignment and narrow-screen position headers. Retained workflow, shared fonts, actual counts and unsupported-element omissions intentionally differ from the illustration.

Verification artifacts (screenshots, reference side-by-side, independent SQL data, assertions, build outputs and before/after fingerprints):

`C:\Users\Genecy\AppData\Local\Temp\opencode\STIResultsReadOnly_393c837c91a14098968e0d976a01bb17`
