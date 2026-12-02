# Manage Positions cleanup audit

## Backup and scope

Pre-cleanup files are in `Backups/ManagePositions-Cleanup-20261125-202052/`.
Application changes are limited to `Admin/ManagePositions.aspx`, its code-behind,
and `Content/ManagePositions.css`. No other page, shared theme, SVG icon, logo,
sidebar, service, database schema, ballot rule, or port configuration was changed.

## Removed or clarified

- Removed the COMELEC audit/version labels and Verification Hash card/calculation.
- Removed academic years inferred from election dates. The real election title remains.
- Removed name-derived position classifications and their classification helper.
  The existing badge treatment now shows the actual Active/Disabled database status.
- Removed the notification bell/dot: its link opened Elections, not notifications.
- Removed the decorative profile badge: no profile/account action existed.
- Removed repeated inspector guidance and filler descriptions. Display order remains.
- Changed `Active Configuration` to `Selected Configuration`, since disabled
  positions can also be inspected.
- Changed `Print Spec Sheet (PDF)` to `Print Spec Sheet`: this invokes native
  browser printing, whose destination can be Save as PDF; it is not a PDF exporter.
- Clarified that Validate Ballot Seats is advisory and does not enforce new rules,
  save changes, publish, or lock the ballot.

## Retained functionality

| Element | Verified behavior |
| --- | --- |
| Search icon/field | Filters actual position names, shows no-match feedback; Enter does not submit the Web Form. |
| Help icon | Displays existing workflow guidance in an announced status message. |
| Reorder Ballot Sequence | Opens the selected position's existing Edit modal, focusing Display Order. Uses the existing save handler. |
| Add Position | Existing modal, field styling, server validation, insert, Cancel, Escape and focus handling. |
| Position number/name | Number follows database sort order; name is encoded database text. |
| Active/Disabled badge and dot | Reflect `Positions.IsActive`, not a role inferred from the name. |
| Max Selections | Uses `Positions.MaxVotes`. |
| Candidates Filed | Counts filings for this position in the currently selected system election. |
| Edit Position | Loads persisted fields and saves through the unchanged service; Cancel/close do not save. |
| Manage Candidates | Navigates to the existing working candidate-management page; no new per-position filter is claimed. |
| Enable/Disable | Existing reversible update to `IsActive`; never deletes a position. |
| Eligibility | Describes the existing election-wide captured roster or currently active-student fallback; no invented program/year restrictions. |
| Inspector | Selection updates actual name, quota, filings, active status, sequence badge and stored display order. |
| Validate Ballot Seats | Existing local advisory check of displayed quotas and filing counts; no backend mutation or new voting requirement. |
| Print Spec Sheet | Calls `window.print()`; existing print stylesheet retains ballot cards and hides controls. |
| Other SVG symbols | Informational icons accompanying real labels/values, not dummy buttons. Original artwork, sizing and strokes retained. |

## Metric definitions

- **Configured Seats:** count of active `Positions` records, preserving the existing
  position-count definition (not a sum of `MaxVotes`).
- **Filed Candidates:** all candidate filings for `ElectionService.GetVotingElection()`;
  other elections are excluded. Inactive filings remain filings.
- **Target Electorate:** the current election's captured eligible-student roster;
  without a captured roster, the existing active-student fallback is used.

The same existing services still supply these values. The three cards use equal
desktop columns and stack on smaller screens without squeezing their contents.
Their typography, icons, color highlights, padding, borders and shadows are unchanged.

## Verification

```powershell
.\Tests\Run-IntegrationTests.ps1 -PositionBrowserTests -LiveSchema
```

- Application build and all Web Forms precompilation passed.
- **203 integration assertions** and **38 live Chrome assertions** passed.
- Mutating action checks ran only on the runner's disposable copied site/database,
  not on actual administrator/student records.
- Chrome screenshots at 1300, 1280, 820, 375 and 320px were captured and desktop/mobile
  output was inspected against `UI-References/Admin Portal - Manage Positions.png`.
  Reference long names were used only in the disposable fixture.
- Font loading confirmed `Inter Elections`, with the unchanged desktop title font
  `700 32px / 40px`. No replacement icons or palette were introduced.
- `ManagePositionsReadOnlyTests.cs` was compiled outside the site with a copied
  application configuration. **13 SELECT-only assertions** verified the actual
  page bindings against independent SQL queries, including every position's name,
  quota, order, status, action and candidate count. No live application request or
  authorization bypass was needed for this binding audit.
- At verification time, actual election **#4** showed **7 configured seats,
  4 filed candidates, and 5 target voters**, using a captured roster.
- All actual database table fingerprints and schema metadata matched before/after
  the read-only audit; no actual database records or schema were modified.

Browser screenshots/logs: `%LOCALAPPDATA%\Temp\opencode\STIVotingTests_c59fe95c119f461bb156950306b105c5\`.
