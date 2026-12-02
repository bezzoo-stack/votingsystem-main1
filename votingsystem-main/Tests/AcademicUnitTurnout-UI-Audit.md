# Dashboard — Turnout by Academic Unit

## Backup and scope

- Reference inspected: academic-unit section of `UI-References/Admin Portal - Dashboard.png`.
- Backup: `Backups/AcademicUnitTurnout-20261126-215951`.
- Added a full-width section after the existing Voting Progress / Latest Election row in `Admin/Dashboard.aspx`.
- Added `Classes/AcademicUnitTurnoutService.cs`, its project registration, one bind call using the already-resolved election/participation instance, and section-only rules appended to `Content/Dashboard.css`.
- Existing Dashboard participation and metric calculations, all other services/pages, shared fonts/typography, icons, header/Quick Search, logo/sidebar, configuration/ports and original tests are unchanged.
- No Refresh control or new JavaScript was added. The existing shared search filters the new card through its existing panel selector. Normal page loads/reloads bind the section.

## Data provenance and limitations

- SQL schema inspection confirmed successful submitted ballots are stored in **`dbo.Votes`**. Individual selections are in `VoteDetails`, which this feature never queries. Distinct student IDs are filtered to the same election before joining to its eligible cohort.
- Captured eligibility uses **`ElectionEligibleStudents.Program`**, frozen at first Open. This is the same cohort used by existing Voting Progress, including captured-empty rosters. Today's program/account changes cannot replace historical programs.
- There is one Program/Course string field, not a program-name/catalog table. Current stored values are abbreviations. The UI displays those actual codes without invented expanded names. If the recorded field contains a full program name, it is displayed as recorded.
- Null/empty/whitespace programs are included in an explicit **Program not recorded** group. Trimming and case-equivalent labels are grouped consistently; missing records never disappear from the denominator. The source note explains the limitation.
- Closed/archived elections without a captured roster, or without captured program-column support, report historical turnout **unavailable**. Current student data is not used to reconstruct history.
- For non-historical elections without a snapshot, the feature may use the same currently active-student fallback as existing Voting Progress, explicitly labeled as current eligibility rather than historical turnout.
- Each group's eligible/voted totals must reconcile with the exact `ElectionParticipation` instance already used on this page. A mismatch (including concurrent ballot/capture changes) hides the breakdown with a reload explanation instead of displaying inconsistent statistics. The existing overall calculations are not changed.
- Participation is unique eligible voters / eligible students × 100, displayed to one decimal. Zero denominators are safe. No individual student IDs, names or ballot choices are rendered in the new section.

## Visual implementation

- White full-width card, 8px corners/subtle existing shadow, compact code/name rows, right-aligned voted/eligible ratios and percentages, and 10px rounded lavender tracks match the applicable reference layout.
- Navy `#000f22` is used at actual participation **70% or higher**; gold `#feb320` is used below 70%. These are display indicators only, not quorum rules.
- Existing section-title, program-text and metadata typography roles are reused. No font family, font size, weight, line-height, tracking, font-face or import declarations were added.
- No fabricated program names, certified enrollment claims, quorum messages, push/notification actions, or unnecessary buttons were copied.

## Verification — November 26, 2026

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-AdminDashboardReadOnlyTests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-AcademicUnitTurnoutReadOnlyTests.ps1
```

- Application Debug/live-root builds and Web Forms precompilation passed.
- **17 existing Dashboard read-only calculation assertions passed.** Original same-election participation, captured eligibility, zero/missing elections and current fallback rules remain intact.
- **15 academic-unit data assertions passed**, using SELECT-only CTE/in-memory edge cases: duplicate/out-of-election/outside-cohort ballots, changed current programs/inactive accounts, missing programs, zero eligibility, missing historical data, 70% threshold, full recorded names, trimming/case grouping, concurrent capture and reconciliation failures.
- **337 browser assertions passed** at 1300, 1240, 1024, 820, 767, 375 and 320px. Existing Voting Progress/Latest Election panel screenshots and shared header screenshots are pixel-identical to the pre-feature Dashboard. Original fonts/colors/styles/server controls and all seven metrics were checked.
- Actual selected election: **Election #4, Closed**, captured roster. Independent per-eligible-student SQL verification matched:

  | Recorded program | Voted | Eligible | Participation |
  | --- | ---: | ---: | ---: |
  | BSCS | 0 | 1 | 0.0% |
  | BSHM | 0 | 1 | 0.0% |
  | BSIT | 3 | 3 | 100.0% |
  | **Combined** | **3** | **5** | **60.0% overall** |

- Counts reconcile with overall Eligible **5**, Voted **3**, Not Yet Voted **2**. Displayed percentages, bar widths, ARIA values and threshold colors matched the data.
- Full-width placement, compact responsive layout, no page overflow, preserved existing panels, shared Quick Search/clear/program search and ordinary database-backed reload all passed without JavaScript exceptions. The actual browser card was reviewed against the reference.
- **All 14 database table fingerprints and schema metadata matched before/after.** No record, schema, account, election or test database was created/modified. Test-only authentication bootstrap exists only in a temporary copied site.

Original calculation artifacts: `C:\Users\Genecy\AppData\Local\Temp\opencode\STIAdminDashboardReadOnly_3416f24b83b74c6f8f4d940d03c4a35f`.

Final academic-unit screenshots, independent SQL totals, comparison snapshots, test outputs and database fingerprints: `C:\Users\Genecy\AppData\Local\Temp\opencode\STIAcademicUnitReadOnly_6336dbdec63b48c1bfecc3f557214da4`.
