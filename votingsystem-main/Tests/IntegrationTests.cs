using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using STIVotingSystem.Classes;

internal static class IntegrationTests
{
    private static string baseUrl;
    private static readonly string Password = "Test-only!" + Guid.NewGuid().ToString("N");
    private static int checks;
    private static int election;
    private static int otherElection;
    private static int president;
    private static int representative;
    private static int unlinked;
    private static int candidate;
    private static int alternative;
    private static int repCandidate;
    private static int foreignCandidate;
    private static int submittedEvents;
    private static int observerFailures;
    private static int observedVoteCount;
    private static int observedDetailCount;
    private static bool privateEventPayload = true;

    private static int Main(string[] args)
    {
        VotingService.VoteSubmitted += ObserveCommittedVote;
        try
        {
            baseUrl = args[0];
            using (SqlConnection safety = DatabaseHelper.CreateConnection())
            {
                Check(safety.Database.StartsWith("STIVotingTests_", StringComparison.Ordinal),
                    "Refuse to test against a non-disposable database");
            }
            Seed();
            TestPasswords();
            TestVoteValidation();
            TestConcurrentVotes();
            TestVoteSubmittedFailures();
            TestWebFlow();
            TestPartialService();
            TestPartialWeb();
            if (args.Length > 1)
            {
                System.Diagnostics.ProcessStartInfo browserTests = new System.Diagnostics.ProcessStartInfo("node.exe",
                    "\"" + args[1] + "\" \"" + baseUrl + "\"");
                browserTests.UseShellExecute = false;
                // Only disposable fixture credentials; never print or persist them.
                browserTests.EnvironmentVariables["STI_TEST_PASSWORD"] = Password;
                browserTests.EnvironmentVariables["STI_TEST_ARTIFACTS"] = AppDomain.CurrentDomain.BaseDirectory;
                using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(browserTests))
                {
                    if (!process.WaitForExit(120000))
                    {
                        process.Kill();
                        throw new Exception("Browser modal tests timed out.");
                    }
                    Check(process.ExitCode == 0, "Live browser login modal tests");
                }
            }
            Console.WriteLine("PASS: {0} integration assertions; existing application database untouched.", checks);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            VotingService.VoteSubmitted -= ObserveCommittedVote;
        }
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        checks++;
        Console.WriteLine("PASS: " + name);
    }

    private static void Seed()
    {
        foreach (string id in new[] { "web", "inactive", "service", "race", "reset", "session", "late", "delete", "event-failure", "log-failure", "partial-browser" })
        {
            Check(StudentService.Insert(new Student { StudentID = id, FullName = "Test " + id,
                IsActive = id != "inactive" }, Password), "Create isolated account: " + id);
        }
        DatabaseHelper.ExecuteNonQuery("INSERT dbo.Admins (Username, PasswordHash, FullName) VALUES ('test-admin', @Hash, 'Test Admin')",
            DatabaseHelper.Parameter("@Hash", PasswordHelper.HashPassword(Password)));
        election = ElectionService.CreateElection(new Election { ElectionTitle = "Test election", Status = "Open",
            StartDateTime = DateTime.Now.AddHours(-1), EndDateTime = DateTime.Now.AddHours(1), ResultReleaseRule = "AfterClose" });
        otherElection = ElectionService.CreateElection(new Election { ElectionTitle = "Other election", Status = "Draft",
            StartDateTime = DateTime.Now.AddHours(-1), EndDateTime = DateTime.Now.AddHours(1), ResultReleaseRule = "AfterClose" });
        president = Position("President", 1);
        representative = Position("Representative", 2);
        unlinked = Position("Unlinked", 1);
        DatabaseHelper.ExecuteNonQuery("INSERT dbo.ElectionPositions (ElectionID, PositionID) VALUES (@Election, @President), (@Election, @Rep), (@Other, @President), (@Other, @Rep)",
            DatabaseHelper.Parameter("@Election", election), DatabaseHelper.Parameter("@Other", otherElection),
            DatabaseHelper.Parameter("@President", president), DatabaseHelper.Parameter("@Rep", representative));
        candidate = Candidate(election, president);
        alternative = Candidate(election, president);
        repCandidate = Candidate(election, representative);
        foreignCandidate = Candidate(otherElection, president);
    }

    private static int Position(string name, int max)
    {
        return Convert.ToInt32(DatabaseHelper.ExecuteScalar("INSERT dbo.Positions (PositionName, MaxVotes) VALUES (@Name, @Max); SELECT SCOPE_IDENTITY()",
            DatabaseHelper.Parameter("@Name", name), DatabaseHelper.Parameter("@Max", max)));
    }

    private static int Candidate(int electionId, int position)
    {
        return Convert.ToInt32(DatabaseHelper.ExecuteScalar("INSERT dbo.Candidates (ElectionID, PositionID, CandidateName) VALUES (@Election, @Position, 'Test Candidate'); SELECT SCOPE_IDENTITY()",
            DatabaseHelper.Parameter("@Election", electionId), DatabaseHelper.Parameter("@Position", position)));
    }

    private static Dictionary<int, List<int>> Ballot()
    {
        return new Dictionary<int, List<int>> { { president, new List<int> { candidate } },
            { representative, new List<int> { repCandidate } } };
    }

    private static void TestPasswords()
    {
        Student student;
        Check(StudentService.Authenticate("web", Password, out student), "Database password authentication");
        Check(!StudentService.Authenticate("web", "incorrect", out student), "Reject incorrect password");
        Check(!StudentService.Authenticate("missing", Password, out student), "Reject unknown student");
        Check(!StudentService.Authenticate("web' OR 1=1 --", Password, out student), "Parameterized login rejects injection");
        Student reset = StudentService.GetById("reset");
        string originalHash = reset.PasswordHash;
        Check(originalHash != Password && PasswordHelper.VerifyPassword(Password, originalHash), "Passwords stored only as salted hashes");
        Check(StudentService.Update(reset, "") && StudentService.GetById("reset").PasswordHash == originalHash,
            "Blank edit preserves existing password hash");
        Check(StudentService.Update(reset, Password + "new"), "Reset password using existing account management");
        Check(!StudentService.Authenticate("reset", Password, out student)
            && StudentService.Authenticate("reset", Password + "new", out student), "Only reset password authenticates");
        Check(!StudentService.Insert(new Student { StudentID = "blank", FullName = "Blank", IsActive = true }, " "),
            "Do not create passwordless accounts");
        DatabaseHelper.ExecuteNonQuery("INSERT dbo.OTPRecords (StudentID, OTPHash, ExpiresAt) VALUES ('delete', 'legacy', GETDATE())");
        Check(StudentService.Delete("delete") == DeleteStudentResult.Success, "Account deletion retains legacy foreign-key compatibility");
    }

    private static void ElectionUpdate(string set)
    {
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET " + set + " WHERE ElectionID = @Election",
            DatabaseHelper.Parameter("@Election", election));
    }

    private static void TestVoteValidation()
    {
        int beforeEvents = submittedEvents;
        Check(VotingService.CastVote("", election, Ballot()) == VoteResult.InvalidCandidate, "Blank student identity rejects vote");
        Check(VotingService.CastVote("service", election, null) == VoteResult.InvalidCandidate, "Null ballot rejected");
        Check(VotingService.CastVote("missing", election, Ballot()) == VoteResult.StudentInactive, "Missing student cannot vote");
        Check(VotingService.CastVote("inactive", election, Ballot()) == VoteResult.StudentInactive, "Inactive student cannot vote");
        foreach (string status in new[] { "Draft", "Upcoming", "Closed" })
        {
            ElectionUpdate("Status = '" + status + "'");
            Check(VotingService.CastVote("service", election, Ballot()) == VoteResult.ElectionNotOpen, status + " election rejects vote");
        }
        ElectionUpdate("Status = 'Open', IsActive = 0");
        Check(!ElectionService.CanVote(ElectionService.GetById(election))
            && VotingService.CastVote("service", election, Ballot()) == VoteResult.ElectionNotOpen, "Inactive election rejects vote");
        ElectionUpdate("IsActive = 1, StartDateTime = DATEADD(hour, 1, GETDATE())");
        Check(VotingService.CastVote("service", election, Ballot()) == VoteResult.ElectionNotOpen, "Future election rejects vote");
        ElectionUpdate("StartDateTime = DATEADD(hour, -2, GETDATE()), EndDateTime = DATEADD(hour, -1, GETDATE())");
        Check(VotingService.CastVote("service", election, Ballot()) == VoteResult.ElectionNotOpen, "Expired election rejects vote");
        ElectionUpdate("EndDateTime = DATEADD(hour, 1, GETDATE())");
        Check(VotingService.CastVote("service", election, new Dictionary<int, List<int>>()) == VoteResult.InvalidCount, "Empty ballot rejected");
        Dictionary<int, List<int>> ballot = Ballot();
        ballot.Remove(representative);
        Check(Validate(ballot).Count == 0, "Omitted position is a valid partial ballot");
        ballot = Ballot(); ballot[president] = null; ballot[representative].Clear();
        Check(VotingService.CastVote("service", election, ballot) == VoteResult.InvalidCount, "All skipped selections rejected");
        ballot = Ballot(); ballot[president].Add(alternative);
        Check(VotingService.CastVote("service", election, ballot) == VoteResult.InvalidCount, "Too many selections rejected");
        ballot = Ballot(); ballot[president][0] = foreignCandidate;
        Check(VotingService.CastVote("service", election, ballot) == VoteResult.InvalidCandidate, "Candidate from another election rejected");
        ballot = Ballot(); ballot[president][0] = repCandidate;
        Check(VotingService.CastVote("service", election, ballot) == VoteResult.InvalidCandidate, "Candidate from another position rejected");
        ballot = Ballot(); ballot[unlinked] = new List<int> { candidate };
        Check(VotingService.CastVote("service", election, ballot) == VoteResult.InvalidCandidate, "Unlinked position rejected");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Candidates SET IsActive = 0 WHERE CandidateID = @Candidate", DatabaseHelper.Parameter("@Candidate", candidate));
        Check(VotingService.CastVote("service", election, Ballot()) == VoteResult.InvalidCandidate, "Inactive candidate rejected");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Candidates SET IsActive = 1 WHERE CandidateID = @Candidate", DatabaseHelper.Parameter("@Candidate", candidate));
        Check(!VotingService.HasVoted("service", election), "Invalid ballots leave no voting record");
        Check(submittedEvents == beforeEvents && !File.Exists(ActivityLogPath()), "Invalid attempts raise no event and write no activity log");
        Check(VotingService.CastVote("service", election, Ballot()) == VoteResult.Success, "Eligible ballot commits");
        Check(submittedEvents == beforeEvents + 1, "Successful ballot raises VoteSubmitted exactly once");
        Check(observerFailures == 0 && observedVoteCount == 1 && observedDetailCount == 2,
            "Event handler sees committed vote and details through a separate SQL connection");
        Check(privateEventPayload && PrivateActivityLog(ActivityLogPath()) && File.ReadAllLines(ActivityLogPath()).Length == 1,
            "Event exposes no voter/ballot data; activity log contains only date and generic message");
        Check(VotingService.CastVote("service", election, Ballot()) == VoteResult.AlreadyVoted, "Persistent duplicate vote rejected");
        Check(submittedEvents == beforeEvents + 1 && File.ReadAllLines(ActivityLogPath()).Length == 1,
            "Duplicate ballot raises no event and adds no activity entry");
        Check(StudentService.Delete("service") == DeleteStudentResult.HasVotingRecords, "Account deletion preserves votes");
        ElectionService.SetStatus(otherElection, "Open");
        Check(VotingService.CastVote("service", otherElection, new Dictionary<int, List<int>> {
            { president, new List<int> { foreignCandidate } },
            { representative, new List<int> { Candidate(otherElection, representative) } }
        }) == VoteResult.Success, "One vote allowed independently per election");
        Check(submittedEvents == beforeEvents + 2 && File.ReadAllLines(ActivityLogPath()).Length == 2,
            "Repeated service calls do not register duplicate activity handlers");
        ElectionService.SetStatus(otherElection, "Draft");
    }

    private static void TestConcurrentVotes()
    {
        int beforeEvents = submittedEvents;
        int beforeLines = File.ReadAllLines(ActivityLogPath()).Length;
        Task<VoteResult> first = Task.Factory.StartNew(() => VotingService.CastVote("race", election, Ballot()));
        Task<VoteResult> second = Task.Factory.StartNew(() => VotingService.CastVote("race", election, Ballot()));
        Task.WaitAll(first, second);
        Check((first.Result == VoteResult.Success && second.Result == VoteResult.AlreadyVoted)
            || (second.Result == VoteResult.Success && first.Result == VoteResult.AlreadyVoted), "Concurrent submissions produce exactly one success");
        Check(Convert.ToInt32(DatabaseHelper.ExecuteScalar("SELECT COUNT(*) FROM dbo.Votes WHERE StudentID = 'race'")) == 1,
            "Database unique constraint preserves one ballot");
        Check(submittedEvents == beforeEvents + 1 && File.ReadAllLines(ActivityLogPath()).Length == beforeLines + 1,
            "Concurrent duplicate submissions produce exactly one event and activity entry");
    }

    private static string ActivityLogPath()
    {
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "VotingActivity.log");
    }

    private static bool PrivateActivityLog(string path)
    {
        foreach (string line in File.ReadAllLines(path))
        {
            if (!Regex.IsMatch(line, @"^\d{4}-\d{2}-\d{2} UTC \| VoteSubmitted \| A ballot was saved successfully\.$"))
            {
                return false;
            }
        }
        return true;
    }

    private static void ObserveCommittedVote(object sender, EventArgs e)
    {
        Interlocked.Increment(ref submittedEvents);
        privateEventPayload = privateEventPayload && sender == null && object.ReferenceEquals(e, EventArgs.Empty);
        try
        {
            // A premature notification would block behind the transaction's
            // uncommitted inserts, then fail this short independent read.
            using (SqlConnection connection = DatabaseHelper.CreateConnection())
            using (SqlCommand command = new SqlCommand(
                "SELECT (SELECT COUNT(*) FROM dbo.Votes), (SELECT COUNT(*) FROM dbo.VoteDetails)", connection))
            {
                command.CommandTimeout = 2;
                connection.Open();
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    reader.Read();
                    observedVoteCount = reader.GetInt32(0);
                    observedDetailCount = reader.GetInt32(1);
                }
            }
        }
        catch (Exception)
        {
            Interlocked.Increment(ref observerFailures);
        }
    }

    private static void TestVoteSubmittedFailures()
    {
        int laterSubscriberCalls = 0;
        VoteSubmittedEventHandler failing = delegate(object sender, EventArgs e)
        {
            throw new InvalidOperationException("Simulated subscriber failure.");
        };
        VoteSubmittedEventHandler later = delegate(object sender, EventArgs e)
        {
            Interlocked.Increment(ref laterSubscriberCalls);
        };
        int beforeEvents = submittedEvents;
        int beforeLines = File.ReadAllLines(ActivityLogPath()).Length;
        VotingService.VoteSubmitted += failing;
        VotingService.VoteSubmitted += later;
        try
        {
            Check(VotingService.CastVote("event-failure", election, Ballot()) == VoteResult.Success
                && VotingService.HasVoted("event-failure", election), "Subscriber exception cannot undo or misreport a committed vote");
            Check(laterSubscriberCalls == 1 && submittedEvents == beforeEvents + 1,
                "A failing subscriber does not stop subsequent event handlers");
            Check(File.ReadAllLines(ActivityLogPath()).Length == beforeLines + 1, "Default activity handler still logs once despite another subscriber failing");
            Check(VotingService.CastVote("event-failure", election, Ballot()) == VoteResult.AlreadyVoted
                && laterSubscriberCalls == 1, "Subscriber failure does not weaken duplicate-vote prevention");
        }
        finally
        {
            VotingService.VoteSubmitted -= failing;
            VotingService.VoteSubmitted -= later;
        }

        beforeEvents = submittedEvents;
        beforeLines = File.ReadAllLines(ActivityLogPath()).Length;
        VoteResult result;
        // Lock only this test run's file to simulate a read-only/unavailable log.
        using (FileStream locked = new FileStream(ActivityLogPath(), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            result = VotingService.CastVote("log-failure", election, Ballot());
        }
        Check(result == VoteResult.Success && VotingService.HasVoted("log-failure", election), "Activity-log I/O failure does not change successful voting result");
        Check(submittedEvents == beforeEvents + 1 && observerFailures == 0,
            "Committed-vote notification still reaches other subscribers when activity logging fails");
        Check(File.ReadAllLines(ActivityLogPath()).Length == beforeLines && PrivateActivityLog(ActivityLogPath()),
            "Unavailable log adds no corrupt or sensitive entry");
        Check(VotingService.CastVote("log-failure", election, Ballot()) == VoteResult.AlreadyVoted
            && submittedEvents == beforeEvents + 1, "Log failure cannot cause a second vote or second notification");
    }

    private static void TestWebFlow()
    {
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET IsActive = 0 WHERE ElectionID = @Other",
            DatabaseHelper.Parameter("@Other", otherElection));
        Browser anonymous = new Browser();
        Response login = null;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            try { login = anonymous.Get("/Student/Login.aspx"); break; }
            catch (WebException) { Thread.Sleep(500); }
        }
        Check(login != null && login.Status == 200, "IIS Express serves student login");
        Check(NoVerificationUi(login.Body), "No verification UI on login");
        foreach (string page in new[] { "Dashboard", "Information", "Review", "Success" })
            Check(anonymous.Get("/Student/" + page + ".aspx").Location == "/Student/Login.aspx", "Anonymous access blocked: " + page);
        Check(anonymous.Get("/Admin/ManageStudents.aspx").Location == "/Admin/Login.aspx", "Anonymous account management blocked");
        Check(anonymous.Get("/Student/OTP.aspx").Status == 404, "Removed verification page is not served");

        Browser invalid = new Browser();
        Response result = invalid.Login("web", "wrong");
        Check(result.Status == 200 && result.Body.Contains("Invalid Student ID or password."), "Invalid credentials show friendly error");
        Check(invalid.Get("/Student/Dashboard.aspx").Location == "/Student/Login.aspx", "Failed login creates no authenticated session");
        result = invalid.Login("missing", Password);
        Check(result.Status == 200 && result.Body.Contains("Invalid Student ID or password."), "Unknown student login rejected");
        result = invalid.Login("inactive", Password);
        Check(result.Status == 200 && result.Body.Contains("not yet activated"), "Inactive student login rejected");
        Check(invalid.Get("/Student/Dashboard.aspx").Location == "/Student/Login.aspx", "Inactive account has no student-page access");

        Browser browser = new Browser();
        Check(browser.Login("web", Password).Location == "/Student/Information.aspx", "Password login starts on Student Information");
        Cookie session = browser.Cookies.GetCookies(new Uri(baseUrl))["ASP.NET_SessionId"];
        Cookie binding = browser.Cookies.GetCookies(new Uri(baseUrl))["STIVotingStudent"];
        Check(binding != null && binding.HttpOnly, "Student authentication cookie is HttpOnly");
        Browser fixedSession = new Browser();
        fixedSession.Cookies.Add(new Uri(baseUrl), new Cookie("ASP.NET_SessionId", session.Value));
        Check(fixedSession.Get("/Student/Dashboard.aspx").Location == "/Student/Login.aspx", "Session ID alone cannot impersonate a student");
        Response information = browser.Get("/Student/Information.aspx");
        Check(information.Status == 200 && information.Body.Contains("Test web") && information.Body.Contains("Not Yet Voted")
            && information.Body.Contains(">Open</span>"), "Information displays student, voting and election status");
        Check(!HasDashboardTab(information.Body) && ContinueEnabled(information.Body), "Only information/logout tabs shown before Continue");
        Check(ContinueLabel(information.Body) == "Continue to Voting \u2192", "Open eligible election shows Continue label");
        foreach (string page in new[] { "Dashboard", "Review" })
        {
            Check(browser.Get("/Student/" + page + ".aspx").Location == "/Student/Information.aspx", "Direct URL blocked before Continue: " + page);
            Check(browser.Post("/Student/" + page + ".aspx", "", new Dictionary<string, string> { { "btnConfirmVote", "Confirm Vote" } }).Location
                == "/Student/Information.aspx", "Direct postback blocked before Continue: " + page);
        }
        Check(browser.Get("/Student/Success.aspx").Location == "/Student/Information.aspx", "Confirmation cannot be opened before voting");
        Check(browser.Get("/Student/Login.aspx").Location == "/Student/Information.aspx", "Authenticated login navigation returns to Information");
        Check(browser.Continue().Location == "/Student/Dashboard.aspx", "Continue grants access and redirects to dashboard");
        Response dashboard = browser.Get("/Student/Dashboard.aspx");
        Check(dashboard.Status == 200 && dashboard.Body.Contains("btnReview"), "Authorized eligible student can access ballot");
        Check(NoVerificationUi(dashboard.Body), "Dashboard contains no verification UI");
        information = browser.Get("/Student/Information.aspx");
        Check(HasDashboardTab(information.Body), "Voting Dashboard tab appears after authorization");
        Check(browser.Get("/Student/Dashboard.aspx").Status == 200, "Return from Information needs no second Continue");
        Check(browser.Get("/Student/Dashboard.aspx").Status == 200, "Refresh preserves authorized navigation");

        information = browser.Get("/Student/Information.aspx");
        ElectionUpdate("Status = 'Closed'");
        result = browser.Post("/Student/Information.aspx", information.Body, ContinueFields());
        Check(result.Status == 200 && result.Body.Contains("Voting is currently closed.") && !ContinueEnabled(result.Body),
            "Continue rechecks election closure on server and is disabled");
        Check(ContinueLabel(result.Body) == "Voting Closed", "Closed election renders disabled Voting Closed button");
        Response closedInformation = browser.Get("/Student/Information.aspx");
        Check(!ContinueEnabled(closedInformation.Body) && ContinueLabel(closedInformation.Body) == "Voting Closed",
            "Closed election GET has actual disabled attribute and Voting Closed label");
        Check(browser.Post("/Student/Information.aspx", closedInformation.Body, ContinueFields()).Location == null,
            "Forged disabled-button click cannot redirect to voting");
        Response stylesheet = browser.Get("/Content/Style.css?v=20261105-1");
        Check(Regex.IsMatch(stylesheet.Body, @"(?s)\.student-information-page #btnContinue:disabled:active\s*\{[^}]*background:\s*var\(--disabled-background\);[^}]*cursor:\s*not-allowed;"),
            "Page-specific disabled rule overrides blue background and hover cursor");
        Check(!HasDashboardTab(result.Body), "Closed election revokes the navigation tab");
        Check(browser.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx", "Closed election blocks previously authorized dashboard");
        ElectionUpdate("Status = 'Open'");
        information = browser.Get("/Student/Information.aspx");
        Check(ContinueEnabled(information.Body) && ContinueLabel(information.Body) == "Continue to Voting \u2192",
            "Reopening restores enabled Continue label and normal blue button style");
        Check(browser.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx", "Reopening does not restore revoked permission");
        ElectionUpdate("StartDateTime = DATEADD(hour, 1, GETDATE()), EndDateTime = DATEADD(hour, 2, GETDATE())");
        information = browser.Get("/Student/Information.aspx");
        Check(information.Body.Contains("Voting has not started yet.") && !ContinueEnabled(information.Body), "Future election shows message and disables Continue");
        Check(browser.Continue().Status == 200 && browser.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx",
            "Forged Continue cannot grant access before start time");
        ElectionUpdate("StartDateTime = DATEADD(hour, -1, GETDATE()), EndDateTime = DATEADD(hour, 1, GETDATE()), Status = 'Draft'");
        information = browser.Get("/Student/Information.aspx");
        Check(!ContinueEnabled(information.Body) && !HasDashboardTab(information.Body), "Draft election never grants voting access");
        ElectionUpdate("Status = 'Open', IsActive = 0");
        information = browser.Get("/Student/Information.aspx");
        Check(information.Body.Contains("No active election") && !ContinueEnabled(information.Body), "No election fails closed");
        ElectionUpdate("IsActive = 1");

        Check(browser.Continue().Location == "/Student/Dashboard.aspx", "Eligible student can authorize after reopening");
        information = browser.Get("/Student/Information.aspx");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET IsActive = 1, Status = 'Open' WHERE ElectionID = @Other",
            DatabaseHelper.Parameter("@Other", otherElection));
        result = browser.Post("/Student/Information.aspx", information.Body, ContinueFields());
        Check(result.Status == 200 && result.Body.Contains("selected election has changed") && !HasDashboardTab(result.Body),
            "Stale Information post cannot authorize a replacement election");
        Check(browser.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx", "Election change clears old authorization");
        Check(browser.Continue().Location == "/Student/Dashboard.aspx"
            && browser.Get("/Student/Dashboard.aspx").Body.Contains("Other election"), "Continue authorizes only the newly selected election");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET IsActive = 0 WHERE ElectionID = @Other",
            DatabaseHelper.Parameter("@Other", otherElection));
        Check(browser.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx", "Returning to a previous election requires fresh Continue");

        Response review = OpenReview(browser);
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET IsActive = 1, Status = 'Open' WHERE ElectionID = @Other",
            DatabaseHelper.Parameter("@Other", otherElection));
        result = browser.Post("/Student/Review.aspx", review.Body, new Dictionary<string, string> { { "btnConfirmVote", "Confirm Vote" } });
        Check(result.Location == "/Student/Information.aspx" && !VotingService.HasVoted("web", election)
            && !VotingService.HasVoted("web", otherElection), "Election change blocks stale review submission and clears pending ballot");
        Check(browser.Continue().Location == "/Student/Dashboard.aspx", "Authorize replacement election for stale-form test");
        result = browser.Post("/Student/Review.aspx", review.Body, new Dictionary<string, string> { { "btnConfirmVote", "Confirm Vote" } });
        Check(result.Status == 500 && !VotingService.HasVoted("web", election) && !VotingService.HasVoted("web", otherElection),
            "Election-bound ViewState rejects old review after new election authorization");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET IsActive = 0 WHERE ElectionID = @Other",
            DatabaseHelper.Parameter("@Other", otherElection));
        review = OpenReview(browser);
        Check(review.Status == 200 && review.Body.Contains("btnConfirmVote"), "Authenticated ballot review available after Continue");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Students SET IsActive = 0 WHERE StudentID = 'web'");
        result = browser.Post("/Student/Review.aspx", review.Body, new Dictionary<string, string> { { "btnConfirmVote", "Confirm Vote" } });
        Check(result.Location == "/Student/Information.aspx" && !VotingService.HasVoted("web", election),
            "Student eligibility rechecked after account deactivation");
        information = browser.Get("/Student/Information.aspx");
        Check(!ContinueEnabled(information.Body) && !HasDashboardTab(information.Body), "Inactive account loses navigation permission");
        result = browser.Post("/Student/Information.aspx", information.Body, ContinueFields());
        Check(result.Status == 200 && !ContinueEnabled(result.Body) && result.Location == null,
            "Forged Continue cannot re-enable button for an inactive student");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Students SET IsActive = 1 WHERE StudentID = 'web'");
        review = OpenReview(browser);
        ElectionUpdate("IsActive = 0");
        result = browser.Post("/Student/Review.aspx", review.Body, new Dictionary<string, string> { { "btnConfirmVote", "Confirm Vote" } });
        Check(result.Location == "/Student/Information.aspx" && !VotingService.HasVoted("web", election),
            "Election eligibility rechecked on final HTTP submission");
        ElectionUpdate("IsActive = 1");
        review = OpenReview(browser);
        result = browser.Post("/Student/Review.aspx", review.Body, new Dictionary<string, string> { { "btnConfirmVote", "Confirm Vote" } });
        Check(result.Location == "/Student/Success.aspx" && VotingService.HasVoted("web", election), "HTTP vote submission records ballot");
        string webLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "site", "App_Data", "VotingActivity.log");
        Check(File.Exists(webLog) && File.ReadAllLines(webLog).Length == 1 && PrivateActivityLog(webLog),
            "Existing Web Forms confirmation handler triggers one private post-commit activity entry");
        result = browser.Get("/Student/Success.aspx");
        Check(result.Status == 200 && result.Body.Contains("successfully submitted"), "Voting confirmation displayed");
        Check(browser.Get("/Student/Dashboard.aspx").Location == "/Student/Login.aspx", "Confirmation preserves automatic logout");
        Check(browser.Login("web", Password).Location == "/Student/Information.aspx", "Re-login after voting starts on Information");
        result = browser.Get("/Student/Information.aspx");
        Check(result.Body.Contains(">Voted</span>") && result.Body.Contains("Your ballot has been submitted.")
            && !ContinueEnabled(result.Body) && !HasDashboardTab(result.Body), "Voted student sees status but cannot Continue");
        Check(ContinueLabel(result.Body) == "Already Voted", "Voted student sees disabled Already Voted button");
        Check(browser.Continue().Status == 200 && browser.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx",
            "Forged Continue after re-login cannot enable duplicate voting");
        Check(!ContinueEnabled(browser.Get("/Student/Information.aspx").Body), "Refresh does not enable a duplicate vote");
        Check(File.ReadAllLines(webLog).Length == 1, "Web Forms postbacks, refresh and re-login do not duplicate event subscriptions/logs");

        Browser logout = new Browser();
        logout.Login("session", Password);
        Check(logout.Continue().Location == "/Student/Dashboard.aspx", "Grant access before logout test");
        Cookie oldSession = logout.Cookies.GetCookies(new Uri(baseUrl))["ASP.NET_SessionId"];
        Cookie oldBinding = logout.Cookies.GetCookies(new Uri(baseUrl))["STIVotingStudent"];
        Check(logout.Get("/Student/Logout.aspx").Location == "/Default.aspx?login=1", "Logout redirects to the existing Welcome login picker");
        Check(logout.Get("/Student/Dashboard.aspx").Location == "/Student/Login.aspx", "Logout blocks protected student pages");
        Browser replay = new Browser();
        replay.Cookies.Add(new Uri(baseUrl), new Cookie("ASP.NET_SessionId", oldSession.Value));
        replay.Cookies.Add(new Uri(baseUrl), new Cookie("STIVotingStudent", oldBinding.Value));
        Check(replay.Get("/Student/Dashboard.aspx").Location == "/Student/Login.aspx", "Old cookies cannot restore abandoned session");
        Check(logout.Login("session", Password).Location == "/Student/Information.aspx"
            && !HasDashboardTab(logout.Get("/Student/Information.aspx").Body)
            && logout.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx", "New login cannot inherit previous voting authorization");

        Browser admin = new Browser();
        Response adminLogin = admin.Get("/Admin/Login.aspx");
        result = admin.Post("/Admin/Login.aspx", adminLogin.Body, new Dictionary<string, string> {
            { "txtUsername", "test-admin" }, { "txtPassword", Password }, { "btnLogin", "Log In" }
        });
        Check(result.Location == "/Admin/Dashboard.aspx", "Existing administrator login preserved");
        Check(!ElectionArchiveService.IsInstalled(), "Existing site remains compatible before archive migration");
        Response archives = admin.Get("/Admin/ElectionArchives.aspx");
        Check(archives.Status == 200 && archives.Body.Contains("not activated")
            && archives.Body.Contains("AddElectionArchives.sql"), "Missing migration shows safe admin-only activation instructions");
        Check(new Browser().Get("/Admin/ElectionArchives.aspx").Location == "/Admin/Login.aspx",
            "Archive activation instructions are not exposed to anonymous visitors");
        Response manage = admin.Get("/Admin/ManageStudents.aspx");
        Check(manage.Status == 200 && !manage.Body.Contains(Password)
            && !manage.Body.Contains(StudentService.GetById("web").PasswordHash), "Account management never displays passwords or hashes");
        result = admin.Post("/Admin/ManageStudents.aspx", manage.Body, new Dictionary<string, string> {
            { "hdnStudentID", "reset" }, { "txtStudentID", "reset" }, { "txtFullName", "Reset Student" },
            { "txtPassword", Password + "admin" }, { "chkActive", "on" }, { "btnSaveStudent", "Save Changes" }
        });
        Student reset;
        Check(result.Status == 200 && StudentService.Authenticate("reset", Password + "admin", out reset)
            && !StudentService.Authenticate("reset", Password + "new", out reset), "Authorized administrator can reset password over HTTP");
        Check(Convert.ToInt32(DatabaseHelper.ExecuteScalar("SELECT COUNT(*) FROM dbo.OTPRecords")) == 0, "Login and voting never create legacy verification records");

        // This DROP is confined to the disposable test database created by the runner.
        DatabaseHelper.ExecuteNonQuery("DROP TABLE dbo.OTPRecords");
        Check(new Browser().Login("late", Password).Location == "/Student/Information.aspx", "Login also works when legacy table is absent");
        Check(VotingService.CastVote("late", election, Ballot()) == VoteResult.Success, "Voting also works when legacy table is absent");
        Check(StudentService.Insert(new Student { StudentID = "no-legacy", FullName = "No legacy", IsActive = true }, Password),
            "Account creation works when legacy table is absent");
        Check(StudentService.Delete("no-legacy") == DeleteStudentResult.Success, "Account deletion works when legacy table is absent");
    }

    private static List<string> Validate(Dictionary<int, List<int>> ballot)
    {
        return VotingService.ValidateBallot(election, ElectionService.GetById(election),
            ElectionService.GetElectionPositions(election), ballot);
    }

    private static int Scalar(string sql)
    {
        return Convert.ToInt32(DatabaseHelper.ExecuteScalar(sql));
    }

    private static void TestPartialService()
    {
        int secondRep = Candidate(election, representative);
        int thirdRep = Candidate(election, representative);
        Dictionary<int, List<int>> partial = new Dictionary<int, List<int>> {
            { representative, new List<int> { repCandidate } }
        };
        Check(Validate(partial).Count == 0, "One multi-seat selection with single-choice skipped is valid");
        Check(Validate(new Dictionary<int, List<int>>()).Count > 0 && Validate(null).Count > 0,
            "Validation rejects empty and null ballots");
        partial[president] = null;
        Check(Validate(partial).Count == 0, "Null per-position list means skipped");
        List<Position> positions = ElectionService.GetElectionPositions(election);
        List<Position> skipped = VotingService.GetSkippedPositions(positions, partial);
        Check(skipped.Count == 1 && skipped[0].PositionID == president, "Skipped list includes unselected President");
        List<ReviewItem> reviewed = VotingService.GetReviewItems(election, partial);
        Check(reviewed.Count == 1 && reviewed[0].CandidateID == repCandidate, "Review contains only selected candidates");
        partial[representative].Add(repCandidate);
        Check(Validate(partial).Count == 0 && VotingService.GetReviewItems(election, partial).Count == 1,
            "Duplicate IDs cannot inflate review or votes");
        partial[representative].Add(secondRep);
        Check(Validate(partial).Count == 0, "Multi-seat maximum of two accepted");
        partial[representative].Add(thirdRep);
        Check(Validate(partial).Count > 0 && VotingService.CastVote("session", election, partial) == VoteResult.InvalidCount,
            "Three selections exceed multi-seat limit in validation and transaction");
        partial[representative] = new List<int> { repCandidate };
        partial[president] = new List<int> { candidate, alternative };
        Check(Validate(partial).Count > 0, "Single-choice maximum remains one in validation");
        partial[president] = null;
        partial[unlinked] = null;
        Check(Validate(partial).Count > 0 && VotingService.CastVote("session", election, partial) == VoteResult.InvalidCandidate,
            "Unknown position rejected even when its list is null");
        partial.Remove(unlinked);
        partial[representative] = new List<int> { foreignCandidate };
        Check(Validate(partial).Count > 0, "Partial validation rejects foreign-election candidate");
        partial[representative] = new List<int> { candidate };
        Check(Validate(partial).Count > 0 && VotingService.GetReviewItems(election, partial).Count == 0,
            "Review and validation reject mismatched candidate position");
        partial[representative] = new List<int> { repCandidate, repCandidate };

        int beforeEvents = submittedEvents;
        int beforeVotes = Scalar("SELECT COUNT(*) FROM dbo.Votes WHERE ElectionID=" + election);
        int beforePresident = ArchiveCount(candidate);
        int beforeRep = ArchiveCount(repCandidate);
        foreach (string id in new[] { "partial-null", "partial-empty", "partial-omitted", "partial-race" })
            Check(StudentService.Insert(new Student { StudentID = id, FullName = "Test " + id, IsActive = true }, Password),
                "Create isolated partial voter: " + id);
        Check(VotingService.CastVote("partial-null", election, partial) == VoteResult.Success,
            "Transaction accepts partial ballot with null skipped position");
        Check(submittedEvents == beforeEvents + 1 && observerFailures == 0,
            "Partial commit raises one event after commit");
        Check(VotingService.HasVoted("partial-null", election)
            && VotingService.GetVotingStatusForElection(election)["partial-null"], "Partial voter is marked VOTED");
        Check(Scalar("SELECT COUNT(*) FROM dbo.VoteDetails d JOIN dbo.Votes v ON v.VoteID=d.VoteID WHERE v.StudentID='partial-null'") == 1,
            "Only selected unique candidate persisted; skipped position has no detail");
        Check(VotingService.CastVote("partial-null", election, Ballot()) == VoteResult.AlreadyVoted,
            "Partial voter cannot submit a second complete ballot");
        partial[president] = new List<int>();
        Check(VotingService.CastVote("partial-empty", election, partial) == VoteResult.Success,
            "Transaction accepts empty skipped-position list");
        partial.Remove(president);
        Check(VotingService.CastVote("partial-omitted", election, partial) == VoteResult.Success,
            "Transaction accepts omitted single-choice position");
        Task<VoteResult> first = Task.Factory.StartNew(() => VotingService.CastVote("partial-race", election, partial));
        Task<VoteResult> second = Task.Factory.StartNew(() => VotingService.CastVote("partial-race", election, partial));
        Task.WaitAll(first, second);
        Check((first.Result == VoteResult.Success && second.Result == VoteResult.AlreadyVoted)
            || (second.Result == VoteResult.Success && first.Result == VoteResult.AlreadyVoted),
            "Concurrent partial submissions allow exactly one ballot");
        Check(Scalar("SELECT COUNT(*) FROM dbo.Votes WHERE ElectionID=" + election) == beforeVotes + 4
            && ArchiveCount(candidate) == beforePresident && ArchiveCount(repCandidate) == beforeRep + 4,
            "Archive counting expression adds selected votes only; participation counts four ballots");
        Check(submittedEvents == beforeEvents + 4, "Four partial commits produce exactly four events");
    }

    private static int ArchiveCount(int candidateId)
    {
        // Same aggregate/join semantics used by ElectionArchiveService; no Close/archive is invoked.
        return Scalar("SELECT COUNT(CASE WHEN v.VoteID IS NOT NULL THEN 1 END) FROM dbo.Candidates c "
            + "LEFT JOIN dbo.VoteDetails vd ON vd.CandidateID=c.CandidateID "
            + "LEFT JOIN dbo.Votes v ON v.VoteID=vd.VoteID AND v.ElectionID=" + election
            + " WHERE c.ElectionID=" + election + " AND c.CandidateID=" + candidateId);
    }

    private static Response ChoosePartial(Browser browser, int choice)
    {
        Response dashboard = browser.Get("/Student/Dashboard.aspx");
        Response result = browser.Post("/Student/Dashboard.aspx", dashboard.Body, new Dictionary<string, string> {
            { "sel_" + president, choice.ToString() }, { "btnReview", "Review My Vote" }
        });
        Check(result.Location == "/Student/Review.aspx", "One-position ballot proceeds to Review over HTTP");
        return browser.Get("/Student/Review.aspx");
    }

    private static Response Confirm(Browser browser, Response review, string button)
    {
        return browser.Post("/Student/Review.aspx", review.Body, new Dictionary<string, string> { { button, "Confirm" } });
    }

    private static void TestPartialWeb()
    {
        Check(StudentService.Insert(new Student { StudentID = "partial-web", FullName = "Test Partial", IsActive = true }, Password),
            "Create isolated partial web voter");
        Browser browser = new Browser();
        Check(browser.Login("partial-web", Password).Location == "/Student/Information.aspx"
            && browser.Continue().Location == "/Student/Dashboard.aspx", "Authenticate and authorize partial web voter");
        Response dashboard = browser.Get("/Student/Dashboard.aspx");
        Check(dashboard.Body.Contains("Every position is optional") && dashboard.Body.Contains("Skip / Clear Selection")
            && dashboard.Body.Contains("PartialVoting.js"), "Dashboard displays optional hints and clear controls");
        Response result = browser.Post("/Student/Dashboard.aspx", dashboard.Body,
            new Dictionary<string, string> { { "btnReview", "Review My Vote" } });
        Check(result.Status == 200 && result.Body.Contains("Select at least one candidate"),
            "Server rejects empty dashboard POST without JavaScript");
        result = browser.Post("/Student/Dashboard.aspx", dashboard.Body, new Dictionary<string, string> {
            { "sel_" + president, "invalid" }, { "sel_" + representative, repCandidate.ToString() }, { "btnReview", "Review My Vote" }
        });
        Check(result.Status == 200 && result.Body.Contains("candidate selections is invalid"),
            "Malformed posted candidate is not silently treated as skip");
        result = browser.Post("/Student/Dashboard.aspx", dashboard.Body, new Dictionary<string, string> {
            { "sel_" + unlinked, candidate.ToString() }, { "sel_" + president, candidate.ToString() }, { "btnReview", "Review My Vote" }
        });
        Check(result.Status == 200 && result.Body.Contains("does not belong to this election"), "Forged posted position rejected");
        result = browser.Post("/Student/Dashboard.aspx", dashboard.Body, new Dictionary<string, string> { { "btnReview", "Review My Vote" } },
            new Dictionary<string, List<string>> { { "sel_" + president, new List<string> { candidate.ToString(), alternative.ToString() } } });
        Check(result.Status == 200 && result.Body.Contains("Max allowed: 1"), "Forged two-radio POST rejected by server");
        Response review = ChoosePartial(browser, candidate);
        Check(review.Status == 200 && review.Body.Contains(">Review your selected candidates</div>")
            && review.Body.Contains("Selected Candidate") && review.Body.Contains("President")
            && Regex.Matches(review.Body, "<td>").Count == 3
            && !review.Body.Contains("Representative") && !review.Body.Contains("Skipped Positions")
            && !review.Body.Contains("pnlSkippedPositions") && !review.Body.Contains("No votes will be recorded for these positions"),
            "Review displays only the selected position and candidate, without skipped section");
        Response forged = Confirm(browser, review, "btnConfirmPartialVote");
        Check(forged.Status == 500 && !VotingService.HasVoted("partial-web", election),
            "Direct Yes POST cannot bypass server confirmation/event validation");
        result = Confirm(browser, review, "btnBack");
        Check(result.Location == "/Student/Dashboard.aspx", "Back/Edit returns to dashboard without voting");
        dashboard = browser.Get("/Student/Dashboard.aspx");
        Check(Regex.IsMatch(dashboard.Body, "value='" + candidate + "'\\s+checked=\"checked\""),
            "Back/Edit restores selected radio");
        review = ChoosePartial(browser, candidate);
        Response question = Confirm(browser, review, "btnConfirmVote");
        Check(question.Status == 200 && question.Body.Contains("You have skipped some positions. Your selected votes will still be counted. Do you want to continue?")
            && question.Body.Contains("btnConfirmPartialVote") && !VotingService.HasVoted("partial-web", election),
            "First Confirm displays exact question and does not submit ballot");
        result = Confirm(browser, question, "btnCancelPartialVote");
        Check(result.Status == 200 && result.Body.Contains("id=\"btnConfirmVote\"") && !result.Body.Contains("id=\"btnConfirmPartialVote\"")
            && !VotingService.HasVoted("partial-web", election), "No cancels confirmation without saving");
        question = Confirm(browser, result, "btnConfirmVote");
        Response changed = ChoosePartial(browser, alternative);
        result = Confirm(browser, question, "btnConfirmPartialVote");
        Check(result.Status == 200 && result.Body.Contains("Your ballot changed") && !VotingService.HasVoted("partial-web", election),
            "Old confirmation cannot submit changed session ballot from another tab");
        result = Confirm(browser, changed, "btnConfirmVote");
        Check(result.Status == 200 && result.Body.Contains("btnConfirmPartialVote"), "Changed ballot requires fresh partial confirmation");
        Response saved = Confirm(browser, result, "btnConfirmPartialVote");
        Check(saved.Location == "/Student/Success.aspx" && VotingService.HasVoted("partial-web", election),
            "Yes submits selected votes using real Web Forms flow without JavaScript");
        Check(Scalar("SELECT COUNT(*) FROM dbo.VoteDetails d JOIN dbo.Votes v ON v.VoteID=d.VoteID WHERE v.StudentID='partial-web'") == 1
            && Scalar("SELECT COUNT(*) FROM dbo.VoteDetails d JOIN dbo.Votes v ON v.VoteID=d.VoteID WHERE v.StudentID='partial-web' AND d.CandidateID=" + alternative) == 1,
            "HTTP partial ballot persists only latest confirmed candidate");
        Confirm(browser, result, "btnConfirmPartialVote");
        Check(Scalar("SELECT COUNT(*) FROM dbo.Votes WHERE StudentID='partial-web'") == 1, "Double-click/replayed confirmation cannot duplicate ballot");
        Check(browser.Get("/Student/Success.aspx").Status == 200, "Partial vote success page loads");
        browser.Login("partial-web", Password);
        Response information = browser.Get("/Student/Information.aspx");
        Check(information.Body.Contains(">Voted</span>") && !ContinueEnabled(information.Body)
            && browser.Get("/Student/Dashboard.aspx").Location == "/Student/Information.aspx",
            "Partial voter remains VOTED and blocked after re-login");
    }

    private static Dictionary<string, string> ContinueFields()
    {
        return new Dictionary<string, string> { { "btnContinue", "Continue to Voting" } };
    }

    private static bool HasDashboardTab(string html)
    {
        return html.Contains("id=\"lnkVotingDashboard\"");
    }

    private static bool ContinueEnabled(string html)
    {
        Match button = Regex.Match(html, "<input\\b[^>]*id=\"btnContinue\"[^>]*>", RegexOptions.IgnoreCase);
        return button.Success && !Regex.IsMatch(button.Value, @"\sdisabled(?:\s|=|>)", RegexOptions.IgnoreCase);
    }

    private static string ContinueLabel(string html)
    {
        Match button = Regex.Match(html, "<input\\b[^>]*id=\"btnContinue\"[^>]*>", RegexOptions.IgnoreCase);
        Match value = Regex.Match(button.Value, "value=\"([^\"]*)\"");
        return HttpUtility.HtmlDecode(value.Groups[1].Value);
    }

    private static Response OpenReview(Browser browser)
    {
        Check(browser.Continue().Location == "/Student/Dashboard.aspx", "Authorize pending ballot through Continue");
        Response dashboard = browser.Get("/Student/Dashboard.aspx");
        Response result = browser.Post("/Student/Dashboard.aspx", dashboard.Body, new Dictionary<string, string> {
            { "sel_" + president, candidate.ToString() }, { "sel_" + representative, repCandidate.ToString() }, { "btnReview", "Review My Vote" }
        });
        Check(result.Location == "/Student/Review.aspx", "Authorized ballot goes to review");
        return browser.Get("/Student/Review.aspx");
    }

    private static bool NoVerificationUi(string html)
    {
        string visible = Regex.Replace(html, "<input\\b[^>]*type=\"hidden\"[^>]*>", "", RegexOptions.IgnoreCase);
        return !Regex.IsMatch(visible, "\\botp\\b|one[- ]time password", RegexOptions.IgnoreCase);
    }

    private sealed class Response
    {
        public int Status;
        public string Body;
        public string Location;
    }

    private sealed class Browser
    {
        public readonly CookieContainer Cookies = new CookieContainer();

        public Response Login(string id, string password)
        {
            Response login = Get("/Student/Login.aspx");
            return Post("/Student/Login.aspx", login.Body, new Dictionary<string, string> {
                { "txtStudentID", id }, { "txtPassword", password }, { "btnLogin", "Log In" }
            });
        }

        public Response Get(string path) { return Send(path, null); }

        public Response Continue()
        {
            Response information = Get("/Student/Information.aspx");
            return Post("/Student/Information.aspx", information.Body, ContinueFields());
        }

        public Response Post(string path, string html, Dictionary<string, string> fields,
            Dictionary<string, List<string>> multiple = null)
        {
            Dictionary<string, string> form = new Dictionary<string, string>();
            foreach (Match input in Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                if (!Regex.IsMatch(input.Value, "type=\"hidden\"", RegexOptions.IgnoreCase)) continue;
                Match name = Regex.Match(input.Value, "name=\"([^\"]+)\"");
                Match value = Regex.Match(input.Value, "value=\"([^\"]*)\"");
                if (name.Success) form[HttpUtility.HtmlDecode(name.Groups[1].Value)] = HttpUtility.HtmlDecode(value.Groups[1].Value);
            }
            foreach (KeyValuePair<string, string> field in fields) form[field.Key] = field.Value;
            List<string> encoded = new List<string>();
            foreach (KeyValuePair<string, string> field in form)
                encoded.Add(HttpUtility.UrlEncode(field.Key) + "=" + HttpUtility.UrlEncode(field.Value));
            if (multiple != null)
                foreach (KeyValuePair<string, List<string>> field in multiple)
                    foreach (string value in field.Value)
                        encoded.Add(HttpUtility.UrlEncode(field.Key) + "=" + HttpUtility.UrlEncode(value));
            return Send(path, string.Join("&", encoded.ToArray()));
        }

        private Response Send(string path, string form)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(baseUrl + path);
            request.CookieContainer = Cookies;
            request.AllowAutoRedirect = false;
            request.Timeout = 30000;
            if (form != null)
            {
                request.Method = "POST";
                request.ContentType = "application/x-www-form-urlencoded";
                byte[] bytes = Encoding.UTF8.GetBytes(form);
                request.ContentLength = bytes.Length;
                using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
            }
            HttpWebResponse response;
            try { response = (HttpWebResponse)request.GetResponse(); }
            catch (WebException ex)
            {
                response = ex.Response as HttpWebResponse;
                if (response == null) throw;
            }
            using (response)
            using (StreamReader reader = new StreamReader(response.GetResponseStream()))
            {
                return new Response { Status = (int)response.StatusCode, Location = response.Headers["Location"], Body = reader.ReadToEnd() };
            }
        }
    }
}
