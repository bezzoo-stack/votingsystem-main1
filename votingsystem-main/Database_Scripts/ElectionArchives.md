# Election Archives — deployment and behaviour

## Status / approval boundary

The feature is implemented in source and tested against disposable databases. The
actual `STIVotingSystem` database is **not migrated or backfilled by the agent**.
`AddElectionArchives.sql` is an explicit, administrator-run migration. Neither
application startup nor the archive page executes DDL.

## Safe activation

**Preserving an expired development election?** Follow
[ElectionArchivesDevelopment.md](ElectionArchivesDevelopment.md) first. The current
Web.config has an explicit local-development automatic-archiving pause. Build the
new **Debug** DLL and confirm the pause banner before installing schema. The
production/enabled steps below intentionally finalize overdue elections; do not
switch to Release/full IIS/debug=false or re-enable automatic archiving until ready.

1. Back up the existing database and restore/test that backup separately first.
2. Put the site into maintenance mode; avoid votes/admin edits during deployment.
3. Review `Database_Scripts/AddElectionArchives.sql`. In SSMS, explicitly select
   the intended database, then run **only that file**, after approval. It has no
   `USE`, database reset, deletion, reseeding, or historical backfill. SQL Server
   2016 SP1+ is required for `CREATE OR ALTER TRIGGER` (tested on the installed
   SQL Server instance, version 17.0.1000.7).
4. Rebuild `STIVotingSystem.csproj` for .NET Framework 4.8, deploy its new DLL plus
   updated pages, controls, `Global.asax.cs` compiled code and `Content/Admin.css`.
   Do not deploy the temporary tests' Web.config/credentials/database names.
5. For normal production/enabled operation, set `EnableAutomaticElectionArchiving`
   to true, use Release/full IIS with debug=false, and bring the site back online.
   On its next ASPX page request, overdue or already
   closed elections are reconciled automatically. **This changes their live
   status to Closed and inserts read-only snapshots**, so approve this operational
   effect before activation, not just the schema additions.
6. Log in as admin and open **Election Archives**. Verify results/legacy warnings.

**Never run `Schema.sql` or `CreateSTIVotingSystem.sql` on the existing database:**
those are destructive provisioning scripts, not upgrades.

Before the new migration is installed, the rebuilt app keeps existing voting
behaviour. The archive page shows activation instructions; it does not manufacture
archives or cutoffs. Back up the new tables along with the existing voting tables.
There is deliberately no automatic destructive rollback script. Keep a tested
backup and retain snapshots if reverting application binaries.

## Schema additions

- `Elections.EligibilityCapturedAt` (nullable DATETIME2, server local time).
- `ElectionEligibleStudents`: PK `(ElectionID, StudentID)`; frozen ID, full name,
  program and year level, copied from active students at first Open.
- `ElectionArchives`: PK `ElectionID` (original ID, also the no-duplicates guard);
  original title/dates/status/activation/release rule, final Closed status,
  closure reason/admin, local closure time, UTC archival time, nullable historical
  statistics, and an explanatory history note.
- `ElectionArchiveParticipation`: PK `(ElectionID, StudentID)`; copied student
  profile and `HasVoted`, **no VoteID, timestamp, password, or candidate selection**.
- `ElectionArchiveResults`: PK `(ElectionID, CandidateID)`; frozen position and
  candidate display data, aggregate vote counts and Winner/Tie outcome.

Snapshot profile rows have no foreign keys to the current Students/Candidates/
Positions rows; changing those mutable registries cannot rewrite saved history.
They retain election/archive foreign keys without cascade deletion. Cutoff data
is frozen by a trigger. Archive headers/participation/results reject UPDATE and
DELETE. Additional triggers reject changes to archived Elections, Candidates,
Votes and VoteDetails, including candidate reassignment into/out of an archive.
The application never inserts additional snapshot children after finalization.
Database owners/sysadmins can still deliberately disable protections; these are
application integrity safeguards, not protection against a privileged SQL operator.

## Eligibility and participation rules

- The first admin **Open** transaction copies the then-active student registry
  before publishing Open status. A zero-student snapshot is valid and distinguishable
  from a missing cutoff. Opening a new election directly through `CreateElection`
  with Open status follows the same rule.
- An election may be opened in advance; voting remains blocked until StartDateTime.
- Later registrations/reactivations are not added to that frozen roster. Register/
  activate the intended electorate **before first Open**. Open cannot be undone by
  demoting to Draft/Upcoming, and repeated Open does not reset the cutoff.
- The active-account requirement remains in place: deactivation revokes voting
  access but does not remove a student from historical eligibility.
- Deleting a non-voter from the current registry does not delete their cutoff copy.
  A Student ID used in a frozen roster cannot be recycled through student creation.
  Students with actual voting records retain the existing deletion protection.
- Vote submission checks roster membership inside its existing transaction. The
  same check controls Continue to Voting. The existing private `VoteSubmitted`
  delegate/event and generic activity logging still run only after commit.
- `TotalVoted` / “Total votes cast” means submitted ballots, not the sum of candidate
  selections. Eligible minus voters gives non-voters. Empty electorate turnout is 0%.

## Legacy history: explicit unknowns

An already-open/finished election without a saved cutoff is **not** reconstructed
using today's students or their CreatedAt timestamps (neither proves historical
activation/eligibility). Existing ongoing legacy elections retain their current
voting eligibility until closure. On archiving:

- Existing voters and aggregate votes are preserved from actual voting records.
- Eligible total, non-voter total/list and turnout are **Unavailable**, not zero.
- Known voter profile information is explicitly labelled as captured at
  reconciliation, not a reconstructed profile from the old election date.
- Previously closed legacy elections have unknown actual closure time (`NULL`).
  Expiry closure uses the known configured end; archival time is always recorded
  separately. Missing legacy closing administrator is not inferred.
- Results are snapshots of the data available at reconciliation, not a claim that
  past edits never occurred or that results were certified at the original deadline.
- If imported/manual voting data contains voters outside an otherwise saved roster,
  totals are marked incomplete instead of producing a misleading turnout/non-voter list.

## Closing, reconciliation and concurrency

Manual admin Close calls the shared archive transaction immediately. It records
the admin's authenticated display name, closes the original election and saves
the header, participation and results together. Official closure overrides a
future scheduled start date. Archived elections cannot be reopened/edited.

When automatic archiving is enabled, `Global.Application_BeginRequest` invokes reconciliation on ASPX requests,
including Home/login/student requests with no authenticated administrator.
Only fixed database state (closed status or elapsed deadline) selects elections;
public input cannot request an early/manual close. Each due election is finalized
separately; one failure does not prevent attempts for the others. A failed
transaction rolls back, logs a generic diagnostic and retries on a later request.

**This is request-driven catch-up, NOT a real-time background scheduler.** When
IIS is stopped or there are no page requests, snapshots wait until the next page
request. The existing deadline/status checks still reject late votes independently
of reconciliation. Exact unattended wall-clock archival would need a separately
deployed scheduler; none is installed or claimed by this student-project feature.

A verified direct local Debug/IIS Express request may pause automatic reconciliation
using `EnableAutomaticElectionArchiving=false`. Every automatic finalization call
shares that guard, including page/service edit/open/candidate paths. Manual Close
is not paused. Release/full IIS/non-local contexts cannot use this exception.
See the [development guide](ElectionArchivesDevelopment.md) for exact prerequisites,
tests and safe activation without finalizing an existing test election.

CastVote and archive/open transactions take the same election update lock first.
An accepted in-flight ballot is committed before its snapshot; a later submission
sees Closed. Concurrent finalizers recheck the archive under that lock and return
the existing archive. PK constraints provide a second duplicate guard.

## Results, read-only access and privacy

`Admin/ElectionArchives.aspx` uses existing RequireAdmin session authorization,
session-bound ViewState, no-store headers and HTML-encoded snapshot text. Its
details view has no edit/delete/open/close actions. Existing Results uses frozen
archive results instead of current shared position/candidate settings. Shared
Positions remain editable for future elections; their frozen archive copies do
not change. Archived candidate edit/toggle actions are hidden and service/SQL
guards reject forged mutations.

Winner rule matches the existing system: highest **positive** count per position
is Winner; equal highest counts are Tie; zero votes never declares a winner.
MaxVotes remains a ballot-selection limit, not a newly invented seat-count rule.
Archive results include inactive positions so existing recorded votes do not
disappear if a shared position was disabled. This retention is explicit in the UI.

The archive exposes voter participation and aggregate results separately. It does
not display individual choices. The pre-existing `Votes -> VoteDetails` linkage
is intentionally not redesigned, so an operator with sufficient SQL access can
still link original ballots; this is **not** a new cryptographic anonymity scheme.

## Verification commands

From PowerShell in the project root:

```powershell
# Archive tests against the schema matching the inspected database
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveTests -LiveSchema

# Archive compatibility with the older provisioning schema
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveTests

# Existing authentication/voting/events regression suite, without the migration
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1
```

The runner builds DLLs outside the running site, precompiles all ASPX/ASCX pages,
creates `STIVotingTests_<guid>`, copies the site/config into a unique temp folder,
and applies migration **only there**, twice, to check repeat safety. It starts its
own IIS Express process/port and removes only its disposable database afterward.
Real student, election and voting records are never seeded, reset or migrated.

### Actual verification — November 20, 2026

| Run | Result |
| --- | --- |
| Archive suite, inspected/live schema shape | **88 / 88 passed** |
| Archive suite, older provisioning schema | **88 / 88 passed** |
| Existing authentication/voting/events plus pre-migration compatibility | **151 / 151 passed** |
| .NET Framework build and ASPX/ASCX precompilation | **Passed in all three runs** |

All ten requested archive scenarios are covered. These were SQL/service and real
HTTP Web Forms tests, not a screenshot-based visual review. Latest run artifacts
are under `%LOCALAPPDATA%\Temp\opencode\` in:

- `STIVotingTests_ceb1bc141c1a448eac84384c8094f6d9` (live schema shape)
- `STIVotingTests_950e9fc214c94093a9f515ae74d019f6` (older schema)
- `STIVotingTests_77cbcabfc4fc47abb680a8bd7bd61e4a` (existing regression suite)

A final **read-only** check of actual `STIVotingSystem` confirmed 5 students,
1 election, 18 candidates, 0 ballots and 0 selections, with the existing election
still stored Open and its original inspected dates unchanged. The new cutoff
column and archive table are absent: no production migration/archival occurred.

Archive tests exercise all ten requested scenarios, real admin Close postbacks,
public-request expiry reconciliation, cutoff/deletion/profile changes, legacy
unknowns, empty rosters, ties/zero votes, failed-transaction retry, concurrent
close/vote/finalizers, SQL read-only guards, HTML encoding, ID validation and
anonymous/student GET/POST restrictions.

## Source changes

New: `Classes/ElectionArchiveService.cs`, `Admin/ElectionArchives.aspx`, its
code-behind, `Database_Scripts/AddElectionArchives.sql`, this guide, and
`Tests/ArchiveIntegrationTests.cs`.

Updated: `Classes/ElectionService.cs`, `Classes/VotingService.cs` (election lock,
roster check and final deadline recheck), `Classes/StudentService.cs` (Student ID reuse safeguard),
`Classes/CandidateService.cs`, `Classes/SecurityHelper.cs`,
`Student/Information.aspx.cs`, `Global.asax.cs`, `Controls/AdminSidebar.ascx`,
`Content/Admin.css`, `STIVotingSystem.csproj`,
`Admin/ManageElections.aspx` and code-behind, `Admin/ManageCandidates.aspx` and
code-behind, `Admin/Results.aspx` and code-behind,
`Admin/Dashboard.aspx`, `Admin/ManagePositions.aspx`, `Admin/ManageStudents.aspx`
(the latter three only refresh the shared admin stylesheet URL),
`Tests/Run-IntegrationTests.ps1`, `Tests/IntegrationTests.cs`, and `Tests/README.md`.
