# Local development: activate archive tables without finalizing the test election

## Current boundary

The development switch is implemented and tested. **The actual STIVotingSystem
database has not been migrated, closed, backfilled, reseeded or reset.** The SQL
migration file is unchanged. Tests apply it only to disposable test databases.

## Configuration

The project's `Web.config` now contains:

```xml
<add key="EnableAutomaticElectionArchiving" value="false" />
```

This is an explicit **local development pause**, not a general-purpose production
off switch. False is honoured only when ALL conditions hold:

1. The application DLL was compiled in **Debug**, with the DEBUG constant.
2. `<compilation debug="true" ... />` is enabled in the running site's Web.config.
3. The actual hosting process is **IIS Express** (`iisexpress`), not full IIS.
4. The request is local, its URL host is localhost/a loopback IP, and its server
   local address is a loopback IP.
5. The request does not carry the checked proxy/forwarding headers (`Forwarded`,
   `X-Forwarded-For/Host/Proto`, `X-Original-For`, `X-ARR-LOG-ID`).

Release binaries, full IIS/other hosts, debug=false, non-local/non-loopback or
forwarded requests, and service/job calls without HTTP context **always enable
automatic archiving even if this setting is false**. Missing/invalid settings
also default to enabled. This is deliberate production safety, not a bypass to
turn off using another request parameter, cookie or database record.

**Important:** while preserving the expired test election, do not switch to Release,
full IIS, debug=false, a LAN hostname or a proxy. After migration, a request from
one of those contexts can finalize overdue elections. Production must be deployed
as Release/full IIS with debug=false and the setting explicitly true. Running a
production deployment as debug-enabled local IIS Express is not supported.

## What the pause does / does not do

- No automatic status updates or snapshots from ordinary website requests.
- Archive list/details remain admin-only and accessible; existing saved archives
  remain visible. No archives yet is normal immediately after schema activation.
- Admin Archive page shows **"Local development: automatic archiving is paused"**.
  This banner is shown even before migration, beside the separate activation notice.
- Manual admin **Close still permanently closes AND archives that election**.
  Do not click Close on the existing test election unless you intend to finalize it.
- Expired voting remains blocked. Stored Status can remain Open while the effective
  status displayed by the system is Closed. The switch does not make it votable.
- Current dates, electorate/cutoff checks, account activation, duplicate protection,
  SQL read-only triggers and frozen archives are not bypassed.
- Finished candidate edits/inserts/toggles remain rejected even while snapshots
  are paused. The setting is not an expired-election editing mode.
- No VoteSubmitted event/delegate, collections, exception handling, streams or
  voting-service code was removed or rewritten for this change.

## Every automatic entry point is covered

| Entry point | Protection |
| --- | --- |
| `Global.Application_BeginRequest()` | Checks the central policy before reconciliation |
| `Admin/ElectionArchives.Page_Load()` | Calls guarded reconciliation; can still display data |
| `ElectionArchiveService.ReconcileExpiredElections()` | Returns immediately during a verified pause |
| Public `ElectionArchiveService.ArchiveElection(id)` | Central finalizer rejects automatic calls during a pause |
| `ElectionService.UpdateElection()` | Implicit archive call goes through the finalizer guard; expired update still fails |
| `ElectionService.SetStatus()` for Open/Draft/Upcoming | Implicit archive is guarded; cannot reopen/reset a finished election |
| `CandidateService.CanEditElection()` (Insert/Update/SetActive) | Implicit archive is guarded; independently rejects finished candidates |
| Manual `CloseAndArchive()` through authorized admin Close | Intentionally not paused; authorization/transaction protections stay intact |

The policy is enforced inside the shared finalizer, not only at the page hook,
so a new caller of the automatic service cannot accidentally ignore the pause.

## Safe activation steps — do these only after migration approval

1. **Stop IIS Express / stop debugging first.** Do not leave an old running copy
   able to serve requests while installing the database objects.
2. In Visual Studio select **Debug**, then **Build > Rebuild Solution** (or rebuild
   `STIVotingSystem.csproj`). The root project's Debug DLL must include this guard;
   setting false alone cannot protect an older DLL that does not read the setting.
   The project now explicitly defines DEBUG/TRACE for Debug and only TRACE for Release.
3. Confirm the actual site's Web.config (not a temporary test copy) has false and
   debug=true. Use the configured `localhost` IIS Express URL only.
4. Before migration, you may briefly run the rebuilt site locally and open
   `Admin/ElectionArchives.aspx` as admin. Confirm the **local pause banner** and
   the separate missing-migration notice, then **stop IIS Express again**.
   **If the pause banner is missing, do not migrate yet.**
5. Back up `STIVotingSystem` in SSMS: connect to **localhost** using Windows
   Authentication; right-click database > **Tasks > Back Up...** > **Full**.
   Use a new `.bak` filename in a SQL Server service-writable backup folder. Verify
   the backup; ideally test restore to a different database name. Treat a usable
   full backup as required safety even though SQL Server does not enforce it.
6. Open **only** `Database_Scripts/AddElectionArchives.sql` in SSMS. Select
   **STIVotingSystem** in the query database dropdown. In a separate query verify:

   ```sql
   SELECT @@SERVERNAME AS ServerName, DB_NAME() AS DatabaseName;
   SELECT ElectionID, Status, StartDateTime, EndDateTime FROM dbo.Elections;
   ```

7. Once approved, execute the **whole migration file**. If it fails, leave the
   website stopped and inspect the error; do not reset/reseed anything. The script
   adds schema transactionally and does not itself run archival reconciliation.
   **Never execute `Schema.sql` or `CreateSTIVotingSystem.sql` on existing data.**
8. Verify schema with these read-only queries:

   ```sql
   SELECT name FROM sys.tables
   WHERE schema_id = SCHEMA_ID('dbo') AND name IN
       ('ElectionEligibleStudents', 'ElectionArchives',
        'ElectionArchiveParticipation', 'ElectionArchiveResults');

   SELECT name, TYPE_NAME(user_type_id) AS DataType
   FROM sys.columns
   WHERE object_id = OBJECT_ID('dbo.Elections')
     AND name = 'EligibilityCapturedAt';

   SELECT name, is_disabled FROM sys.triggers
   WHERE name IN ('TR_Elections_ArchiveReadOnly', 'TR_Candidates_ArchiveReadOnly',
       'TR_Votes_ArchiveReadOnly', 'TR_VoteDetails_ArchiveReadOnly',
       'TR_ElectionEligibleStudents_Frozen', 'TR_ElectionArchives_Immutable',
       'TR_ElectionArchiveParticipation_Immutable', 'TR_ElectionArchiveResults_Immutable');

   SELECT ElectionID, Status, StartDateTime, EndDateTime FROM dbo.Elections;
   SELECT COUNT(*) AS SavedArchives FROM dbo.ElectionArchives;
   ```

   Expect four tables, the nullable DATETIME2 cutoff column, eight enabled triggers,
   unchanged original election dates/status, and zero archives if none existed.
9. Start the **Debug / IIS Express / localhost** site. Open the Archive page as admin.
   Confirm the pause banner, no activation warning, and list/details access. Do not
   click Close on the test election. Re-run the last two read-only queries: the
   existing expired election should remain stored Open and unarchived.
10. For voting tests, use a separately approved/new test election with a valid
    voting window. The November 15 deadline is not extended or bypassed here.

You can use Visual Studio's SQL Server Object Explorer instead of SSMS for the
migration: connect localhost, select STIVotingSystem, New Query, paste the entire
reviewed script and Execute after backup/approval. Do not use a destructive Publish.

## Re-enable after testing

1. Make/verify another backup and ensure you are ready for overdue elections to
   become permanently Closed/read-only on the next request.
2. Change the setting to:

   ```xml
   <add key="EnableAutomaticElectionArchiving" value="true" />
   ```

3. Restart/reload the site and request a page. Reconciliation catches up without
   needing an admin session; repeated requests do not duplicate archives.
4. Confirm the pause banner is gone and view the archived election/details.
   Legacy elections lacking a cutoff still have unavailable historical eligibility
   and non-voter lists; turning the switch on does not reconstruct missing history.
5. For production, deploy a **Release** DLL, use full IIS, set debug=false and leave
   the setting true. Release compilation prevents the local pause from being used
   even if a false/debug=true Web.config is accidentally copied.

Switching back to false does **not** unarchive/reopen an election. There is no
automatic destructive rollback or voting-status reset.

## Verification performed (November 20, 2026)

Only disposable databases/sites were used, with build artifacts outside the running
site. The suite generates its diagnostic probe only inside the temporary test site;
no test/probe endpoint is added to the actual application.

| Suite | Actual result |
| --- | --- |
| Local Debug pause: real IIS Express pages, every automatic entry point, unchanged expired fixture, manual Close, voting security, re-enable | **59/59 passed** |
| Release DLL: false cannot disable automatic archiving, even on debug-enabled localhost IIS Express | **23/23 passed** |
| Enabled archive tests, live schema shape | **88/88 passed** |
| Enabled archive tests, older schema shape | **88/88 passed** |
| Existing login/voting/delegates/events/exception/stream regressions and no-migration compatibility | **151/151 passed** |
| Build and ASPX/ASCX precompilation | **Passed for all runs** |

After the isolated tests, the actual local project's `bin/STIVotingSystem.dll` was
rebuilt as Debug so it contains the policy before any future migration. A metadata
check confirmed the policy property/helper are present. No actual-site page
request, SQL migration or election close was issued by the agent.

Final read-only database verification: `STIVotingSystem` still has 5 students,
18 candidates, 0 ballots, 0 selections and the same single election stored **Open**
with its November 12 start / November 15 end dates unchanged. The archive table and
cutoff column are still absent. The actual Web.config is false with debug=true.

Production/non-local host rules are additionally covered by the deterministic policy
matrix. Full production IIS was not deployed or contacted by these tests.

Re-run with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveDevelopmentTests -LiveSchema
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run-IntegrationTests.ps1 -ArchiveDevelopmentTests -LiveSchema -ReleaseBuild
```

Existing enabled-archive tests explicitly enable the setting in their copied
Web.config. All database fixtures/migrations are confined to `STIVotingTests_<guid>`;
the actual STIVotingSystem connection/config/records are never used for test writes.

## Files changed for the development switch

- `Web.config`
- `STIVotingSystem.csproj`
- `Classes/ElectionArchiveService.cs`
- `Global.asax.cs`
- `Classes/CandidateService.cs`
- `Admin/ElectionArchives.aspx` and `Admin/ElectionArchives.aspx.cs`
- `Admin/ManageElections.aspx` (explanatory text only)
- `Tests/Run-IntegrationTests.ps1`
- `Tests/ArchiveDevelopmentTests.cs` (new)
- `Tests/README.md`
- `Database_Scripts/ElectionArchives.md`
- This guide (new)

`AddElectionArchives.sql` and `VotingService.cs` are unchanged for this task.
