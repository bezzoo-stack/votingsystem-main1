# IT1811 - Safe Exception Handling Defense

Actual production code ang ginagamit: `Classes/VotingService.cs`, class
`STIVotingSystem.Classes.VotingService`. The existing null/blank argument checks
were moved, not duplicated, into `ValidateVoteArguments()`. `CastVote()` calls it
before database work and catches the exceptions as safe `VoteResult` values.

The validator checks required arguments and at least one selection overall.
It does not require every position. Omitted, null or empty per-position lists are
allowed skips if another position has a selection. Candidate ownership, limits,
eligibility, duplicate-vote checks and transactions remain in the existing flow.

## Safe build and verification

From the solution folder, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\ExceptionHandlingDemo\RunDemo.ps1 -NoPause
```

The script builds current application source and the console demo in a unique
`%LOCALAPPDATA%\Temp\opencode\IT1811_ExceptionDemo_*` folder. It does not replace
the live site's DLL/PDB, write its bin/obj, start IIS, or request any web page.
The console references that freshly built DLL with matching debug symbols.
Do not use old binaries in the project's demo bin folders for this demonstration.

`App.config` clears all connection strings, and the demo refuses to run if
`VotingDB` is present. Only invalid inputs reach `CastVote()`. Nonempty partial
ballots call **only** `ValidateVoteArguments()`; they are never submitted.
If an invalid-input guard regresses, the missing VotingDB configuration prevents
SQL connection creation. No real credentials or database setup are used.

## Cases

| Case | Expected result |
|---|---|
| Null Student ID | ArgumentNullException / studentId / InvalidCandidate |
| Null entire ballot | ArgumentNullException / ballot / InvalidCandidate |
| Empty Student ID | ArgumentException / studentId / InvalidCandidate |
| Whitespace Student ID | ArgumentException / studentId / InvalidCandidate |
| Empty ballot dictionary | ArgumentException / ballot / InvalidCount |
| All positions skipped (empty/null lists) | ArgumentException / ballot / InvalidCount |
| One selected position; others omitted | Argument validation accepted only |
| One selected position with null/empty skips | Argument validation accepted only |
| Two selected positions with another skipped | Argument validation accepted only |
| Multiple candidates in one position | Argument validation accepted only |

All cases require zero VoteSubmitted events. These checks are deliberately not
end-to-end election/candidate/database tests, and do not establish that synthetic
candidate IDs are real or eligible. Existing transaction validation is retained.

## Visual Studio 2022: pause on the exact throw statement

1. Open `STIVotingSystem.sln` in Visual Studio 2022. Do not start the web project.
2. In a separate PowerShell window at the solution folder, run:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\ExceptionHandlingDemo\RunDemo.ps1 -WaitForDebugger
   ```

3. The console prints its **PID** and waits before running any case.
4. In Visual Studio, open **Debug > Windows > Exception Settings**
   (`Ctrl+Alt+E`). Search for and check **Break When Thrown** for both:
   - `System.ArgumentNullException`
   - `System.ArgumentException`
   Add them with the `+` button under Common Language Runtime Exceptions if absent.
5. Under **Tools > Options > Debugging > General**, turn off **Enable Just My Code**
   if Visual Studio skips the referenced DLL. Keep source-file matching enabled.
6. Select **Debug > Attach to Process** (`Ctrl+Alt+P`). Select the printed PID of
   `ExceptionHandlingDemo.exe`, not IIS Express. Choose **Managed (.NET Framework
   4.x)** code if automatic detection does not select managed debugging.
7. Open `Classes/VotingService.cs`, method `ValidateVoteArguments()`. In the console,
   press Enter to begin. Visual Studio should stop on the corresponding
   `throw new` statement even though `CastVote()` catches that exception later.
8. Press **F5 / Continue** after each expected exception. Empty-ballot and
   all-skipped cases stop on the ArgumentException for `ballot`. Partial cases
   pass the pure validator without submitting anything.
9. If source does not open, use **Debug > Windows > Modules** and locate
   `STIVotingSystem.dll`. It must be under the script's isolated demo-build folder
   with matching symbols loaded. Do not bypass a source mismatch or use stale DLLs.

`FirstChanceException` in the console is only an observer that verifies the actual
type/parameter before the original catch. It is not the debugger setting and does
not replace application handling. The demo removes its temporary subscriptions
inside `finally` blocks.

## Student-facing behavior and safety

The existing review page maps `InvalidCount` / `InvalidCandidate` to friendly
messages; no exception message, stack trace or parameter detail is shown to students.
An invalid argument returns before archive detection, SQL connection creation,
transaction creation, inserts or post-commit notifications. Existing locking,
rollback, duplicate checks, deadline checks and Election Archives code are unchanged.
`EnableAutomaticElectionArchiving=false` remains unchanged. This runner does not
evaluate archive policy or access a database. No elections or votes are modified.
