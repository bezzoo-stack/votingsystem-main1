# Archived election soft deletion

Apply `AddElectionArchiveDeletions.sql` only after approval and a verified database
backup. It is additive and repeatable: no data backfill, destructive SQL,
cascades, or changes to the existing archive/election/ballot protection triggers.
The application never installs the migration automatically.

Deleting means appending one immutable `ElectionArchiveDeletions` row keyed by
ElectionID. It records UTC time, AdminID, and the current database username/name.
The election, archive snapshots, votes, ballot details, candidates, students,
positions and frozen electorate remain stored and protected. This interface
does not offer permanent deletion or restoration.

Only a fresh authenticated administrator session with a stable AdminID/username
can confirm. Sessions created before this update must sign out and sign in
again. The service rechecks the administrator's current active account and both
the election's Closed status and its archived Closed status inside a transaction.
It locks the election first, matching voting/archive lock order. Duplicate
confirmation creates no second audit record. Session-bound, MAC-protected and
encrypted ViewState holds the pending ID; the browser does not supply the audit
identity or the confirmation title.

Soft-deleted elections are excluded from archive lists/details, Manage Elections,
election dropdowns, candidate grids, current/latest election selection, and archive
participation/results reads. `IsArchived` deliberately remains true: hiding an
archive must never remove read-only guards, reopen voting, or let reconciliation
recreate an archive. Statistics for unrelated preserved records retain their
existing definitions. If the migration is absent, ordinary browsing remains
compatible and Delete is unavailable.

Test deletion only against disposable fixtures, never actual election records.

Run `powershell -NoProfile -ExecutionPolicy Bypass -File
.\Tests\Run-ArchiveSoftDeletionTests.ps1` from the project directory. The runner
creates an explicitly named disposable database and copied IIS Express site,
checks pre-migration compatibility, installs the migration twice, and exercises
authorization, preservation, concurrency, audit immutability, real postbacks,
and Chrome modal behavior. It drops only its own disposable database afterward.
It never submits deletion requests to the actual application site/database.
