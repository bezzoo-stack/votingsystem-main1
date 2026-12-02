# Visual Studio 2022 Exception Helper - actual Web Forms application

## Existing implementation

`Classes/VotingService.cs`, class `STIVotingSystem.Classes.VotingService`, already
implements `ValidateVoteArguments()` with manual `if` / `throw new` checks:

| Input | Exception | Throw line |
|---|---|---:|
| Null Student ID | ArgumentNullException, parameter studentId | 191 |
| Null entire ballot | ArgumentNullException, parameter ballot | 195 |
| Empty/whitespace Student ID | ArgumentException, parameter studentId | 199 |
| Empty ballot or all positions skipped | ArgumentException, parameter ballot | 213 |

`CastVote()` calls that same validator at line 222 and catches these exceptions
before archive detection or database work. Partial ballots remain allowed: a null
or empty list for one position is a skip, not a null entire ballot.

## Small development-only addition

`Student/Information.aspx.cs`, class `STIVotingSystem.StudentPages.Information`,
has a private `TryRunDebugValidationTest()` checkpoint inside `#if DEBUG`.
It runs only after the existing authenticated-session and active-student checks.
It accepts no URL, form, cookie, session or browser-controlled test selector.
The developer changes only a local variable through the attached debugger.

The checkpoint requires:
- An attached debugger.
- An initial GET, not a postback.
- `ElectionArchiveService.AutomaticArchivingEnabled == false`, which already
  verifies the false setting, Debug DLL, debug-enabled configuration, direct local
  loopback request, IIS Express process, and absence of forwarding headers.

The checkpoint and its call are absent from Release builds. With no debugger or
with its local selector left null, it is a no-op. It never calls `CastVote()`, reads
the session ballot, updates session selections, grants voting access, or writes SQL.
The existing page performs its normal account lookup before reaching the test.

## F5 defense walkthrough

1. Open `STIVotingSystem.sln` in Visual Studio 2022. Set **STIVotingSystem**, not
   ExceptionHandlingDemo, as the startup project. Select **Debug / Any CPU** and
   **IIS Express**. Make sure local project changes have been saved.
2. Confirm `Web.config` still contains `EnableAutomaticElectionArchiving=false`
   and `<compilation debug="true" ... />`. Use direct `http://localhost:.../`, not
   remote access, full IIS, Release, a proxy, or forwarded requests. The flag is
   intentionally NOT an unconditional production archiving off-switch. Global.asax
   evaluates archive policy before the page, so do not experiment with other hosts.
3. Open **Debug > Windows > Exception Settings** (`Ctrl+Alt+E`). Enable **Break
   When Thrown** for `System.ArgumentException` and `System.ArgumentNullException`
   under Common Language Runtime Exceptions. If absent, add them with `+`.
   Do not add an exclusion for the voting assembly or uncheck these when the helper
   offers to stop breaking. No unhandled exception is needed for this demonstration.
4. In `Student/Information.aspx.cs`, find:

   ```csharp
   string validationScenario = null;
   if (string.IsNullOrEmpty(validationScenario)) return false;
   ```

   Set **F9** on the `if` line, NOT on the assignment. It must stop after the local
   has been assigned so the assignment does not overwrite your debugger edit.
5. Press **F5** to start the actual ASP.NET application. Log in normally using an
   existing authorized, active student account. Do not create accounts or elections.
   If already logged in, navigate to/refresh `Student/Information.aspx` using GET.
   No need to open the voting dashboard or press Confirm Vote.
6. At the breakpoint, open **Debug > Windows > Locals**. Set `validationScenario`
   to ONE of these strings, including quotation marks:

   - `"null-ballot"`
   - `"empty-ballot"`
   - `"blank-student-id"`

   Do not edit the real student ID, session ballot, election, or any other variable.
   Do not change the source initializer; it must stay `null`.
7. Press **F5 / Continue**. The normal ASP.NET request thread now calls the actual
   `VotingService.ValidateVoteArguments()`. Visual Studio should break at its
   corresponding `throw new` and show the Exception Helper type/message.
   This is NOT a call made through Immediate/Watch function evaluation, which may
   suppress normal exception-break behavior.
8. Press **F5 / Continue** again. The private checkpoint catches `ArgumentException`
   (including its ArgumentNullException subclass) and shows ONLY:

   > Development validation test completed. No vote was submitted. Refresh to continue normally.

   Continue to Voting stays disabled on this test response. There is no submission,
   database mutation, ballot/session modification, or exception-detail logging.
9. Refresh the page for the next case. Each new request resets the selector to null.
   To resume normal usage, disable the checkpoint breakpoint and refresh. Stop
   debugging when finished. Never use Set Next Statement to jump into persistence.

## Expected Exception Helper

| Scenario | Type | Message (runtime may append parameter name) |
|---|---|---|
| null-ballot | System.ArgumentNullException | A ballot is required. / Parameter name: ballot |
| empty-ballot | System.ArgumentException | Select at least one candidate across the ballot. / Parameter name: ballot |
| blank-student-id | System.ArgumentException | A student ID must not be empty or whitespace. / Parameter name: studentId |

The heading may say **Exception thrown**, not **Unhandled**. This is expected:
Break When Thrown stops before the safe catch. The helper belongs to Visual Studio;
the website does not render it, and exact popup appearance varies by VS version.

## Troubleshooting

- If the checkpoint never stops, verify normal authentication and active account,
  Debug configuration, debugger attached to IIS Express, direct localhost GET,
  false archiving setting, and debug-enabled Web.config. Do not weaken guards.
- If source breakpoints are hollow or source mismatches, rebuild the Debug web
  project before F5 and check **Debug > Windows > Modules** for matching DLL/PDB.
  Keep source matching enabled. These changes are source changes, not an automatic
  deployment to an already running site.
- If Visual Studio skips the validator, disable **Enable Just My Code** under
  **Tools > Options > Debugging > General**, then retry with Break When Thrown on.
- If execution stops but the helper is hidden, try **Debug > Windows > Exception
  Helper** if available, or the exception indicator near the highlighted statement.
- A long debugger pause can time out an IIS request. Keep the demo short, continue,
  and refresh. Never increase production timeouts just for the popup.

## Verification boundaries

Compile Debug and Release outside the live site's bin/obj. Verify the private
checkpoint exists only in Debug and returns false without a debugger. The existing
safe offline validator suite can test exception types and partial-ballot argument
acceptance without SQL. Do not run vote-submitting integration suites for this task.
Actually seeing the popup requires your interactive VS 2022/IIS Express session;
offline builds and checks cannot certify the IDE's visual behavior.
