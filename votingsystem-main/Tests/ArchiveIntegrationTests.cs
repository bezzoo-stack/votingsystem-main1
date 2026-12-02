using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using STIVotingSystem.Classes;

internal static class ArchiveIntegrationTests
{
    private static int checks;
    private static string url;
    private static readonly string Password = "Isolated-only!" + Guid.NewGuid().ToString("N");
    private static int position, first, firstCandidate, alternative;
    private static Browser admin;

    private static int Main(string[] args)
    {
        try
        {
            url = args[0];
            Check(ElectionArchiveService.IsInstalled(), "Repeat-applied additive migration is detected");
            Check(Count("SELECT COUNT(*) FROM dbo.Elections WHERE ElectionTitle='Pre-migration election' AND Status='Open' AND EligibilityCapturedAt IS NULL") == 1
                && Count("SELECT COUNT(*) FROM dbo.ElectionArchives") == 0,
                "Migration preserves pre-existing election and does not invent archives or eligibility");
            Seed();
            TestActiveAndCutoff();
            StartWeb();
            TestExpiryAndSnapshots();
            TestManualCloseAndWinners();
            TestConcurrencyAndRollback();
            TestLegacyAndEmptyRoster();
            TestWebSecurity();
            Console.WriteLine("PASS: {0} archive assertions; all fixtures are in the disposable test database.", checks);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("FAIL: " + label);
        checks++;
        Console.WriteLine("PASS: " + label);
    }

    private static int Count(string sql)
    {
        return Convert.ToInt32(DatabaseHelper.ExecuteScalar(sql));
    }

    private static void AddStudent(string id, bool active)
    {
        Check(StudentService.Insert(new Student { StudentID=id, FullName="Original " + id,
            Program="Original program", YearLevel="Original year", IsActive=active }, Password), "Create isolated student " + id);
    }

    private static void Seed()
    {
        AddStudent("voter", true);
        AddStudent("nonvoter", true);
        AddStudent("inactive", false);
        DatabaseHelper.ExecuteNonQuery("INSERT dbo.Admins (Username, PasswordHash, FullName) VALUES ('archive-admin', @Hash, 'Archive Test Admin')",
            DatabaseHelper.Parameter("@Hash", PasswordHelper.HashPassword(Password)));
        position = ElectionService.CreatePosition(new Position { PositionName="Original President", MaxVotes=1, SortOrder=1, IsActive=true });
        first = NewElection("Frozen <script>election</script>", false);
        firstCandidate = AddCandidate(first, "Candidate <script>one</script>");
        alternative = AddCandidate(first, "Alternative");
        Check(ElectionService.SetStatus(first, "Open"), "First Open succeeds and captures roster");
    }

    private static int NewElection(string title, bool future)
    {
        return ElectionService.CreateElection(new Election { ElectionTitle=title, Status="Draft",
            StartDateTime=DateTime.Now.AddHours(future ? 2 : -1), EndDateTime=DateTime.Now.AddHours(4), ResultReleaseRule="AfterClose" });
    }

    private static int AddCandidate(int electionId, string name)
    {
        Check(CandidateService.Insert(new Candidate { ElectionID=electionId, PositionID=position, CandidateName=name, IsActive=true }),
            "Create fixture candidate");
        return Count("SELECT MAX(CandidateID) FROM dbo.Candidates");
    }

    private static Dictionary<int, List<int>> Ballot(int candidateId)
    {
        return new Dictionary<int, List<int>> { { position, new List<int> { candidateId } } };
    }

    private static void Expire(int electionId)
    {
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET EndDateTime=DATEADD(second,-1,GETDATE()) WHERE ElectionID=@ID",
            DatabaseHelper.Parameter("@ID", electionId));
    }

    private static DataRow Archive(int electionId)
    {
        return ElectionArchiveService.GetById(electionId).Rows[0];
    }

    private static void TestActiveAndCutoff()
    {
        Check(!ElectionArchiveService.ArchiveElection(first) && !ElectionArchiveService.IsArchived(first),
            "1. Active election is not archived prematurely");
        Check(Count("SELECT COUNT(*) FROM dbo.ElectionEligibleStudents WHERE ElectionID=" + first) == 2,
            "Roster captures active students only at first Open");
        AddStudent("late", true);
        Check(ElectionService.SetStatus(first, "Open")
            && Count("SELECT COUNT(*) FROM dbo.ElectionEligibleStudents WHERE ElectionID=" + first) == 2,
            "Repeated Open does not recapture new students");
        Check(VotingService.CastVote("late", first, Ballot(firstCandidate)) == VoteResult.StudentInactive,
            "Student added after cutoff cannot cast a ballot in the frozen election");
        int events = 0;
        bool privatePayload = true;
        VoteSubmittedEventHandler handler = delegate(object sender, EventArgs e) {
            events++; privatePayload = privatePayload && sender == null && object.ReferenceEquals(e, EventArgs.Empty);
        };
        VotingService.VoteSubmitted += handler;
        try
        {
            Check(VotingService.CastVote("voter", first, Ballot(firstCandidate)) == VoteResult.Success,
                "Eligible student ballot commits");
        }
        finally { VotingService.VoteSubmitted -= handler; }
        Check(events == 1 && privatePayload, "Existing delegate/event fires once without voter or ballot payload");
        Student voter = StudentService.GetById("voter");
        voter.FullName="Changed today"; voter.Program="Changed program";
        Check(StudentService.Update(voter, null), "Current student profile can change independently");
        Check(StudentService.Delete("nonvoter") == DeleteStudentResult.Success,
            "Delete an unrelated non-voter from current registry without deleting the frozen roster");
        Check(!StudentService.Insert(new Student { StudentID="nonvoter", FullName="Different person", IsActive=true }, Password),
            "A deleted frozen-roster student ID cannot be recycled to bypass the cutoff");
        Check(!ElectionService.SetStatus(first, "Draft"), "Published election cannot be demoted to reset the eligibility cutoff");
    }

    private static void StartWeb()
    {
        Browser browser = new Browser();
        Reply reply = null;
        for (int attempt=0; attempt<30; attempt++)
        {
            try { reply=browser.Get("/Default.aspx"); break; }
            catch (WebException) { Thread.Sleep(500); }
        }
        Check(reply != null && reply.Status == 200, "Isolated IIS Express site starts");
        admin = new Browser();
        Reply login = admin.Get("/Admin/Login.aspx");
        Check(admin.Post("/Admin/Login.aspx", login.Body, new Dictionary<string,string> {
            {"txtUsername", "archive-admin"}, {"txtPassword", Password}, {"btnLogin", "Log In"}
        }).Location == "/Admin/Dashboard.aspx", "Existing administrator authentication works");
    }

    private static void TestExpiryAndSnapshots()
    {
        Expire(first);
        Check(VotingService.CastVote("late", first, Ballot(firstCandidate)) == VoteResult.ElectionNotOpen,
            "Deadline blocks votes even BEFORE reconciliation runs");
        Check(new Browser().Get("/Default.aspx").Status == 200 && ElectionArchiveService.IsArchived(first),
            "2. Public request archives expired election without any admin session");
        DataRow archive = Archive(first);
        Check((int)archive["TotalEligible"] == 2 && (int)archive["TotalVoted"] == 1
            && (int)archive["TotalNotVoted"] == 1 && (decimal)archive["ParticipationPercentage"] == 50m,
            "5/6. Frozen electorate, voted/non-voted totals and turnout are correct");
        DataTable voters = ElectionArchiveService.GetParticipation(first, true);
        DataTable nonvoters = ElectionArchiveService.GetParticipation(first, false);
        Check(voters.Rows.Count == 1 && (string)voters.Rows[0]["StudentID"] == "voter"
            && (string)voters.Rows[0]["FullName"] == "Original voter"
            && (string)voters.Rows[0]["Program"] == "Original program",
            "Voter details use cutoff snapshot, not the edited current profile");
        Check(nonvoters.Rows.Count == 1 && (string)nonvoters.Rows[0]["StudentID"] == "nonvoter",
            "Deleted non-voter remains in the historical roster; late student is excluded");
        Check((string)archive["OriginalStatus"] == "Open" && (string)archive["FinalStatus"] == "Closed"
            && (string)archive["CloseReason"] == "Expired" && (string)archive["ElectionTitle"] == "Frozen <script>election</script>",
            "Archive preserves original ID/title/status and records closure separately");
        Check(!ElectionService.SetStatus(first, "Open") && !ElectionService.CanVote(ElectionService.GetById(first))
            && VotingService.CastVote("late", first, Ballot(firstCandidate)) == VoteResult.ElectionNotOpen,
            "4. Archived election cannot be reopened or accept votes");
        Election changed = ElectionService.GetById(first);
        changed.ElectionTitle="Overwrite attempt";
        Check(!ElectionService.UpdateElection(changed), "Archived election metadata cannot be edited");
        Candidate moved = CandidateService.GetById(firstCandidate);
        moved.ElectionID=NewElection("New election does not reset history", false);
        Check(!CandidateService.Update(moved) && !CandidateService.SetActive(firstCandidate, false),
            "Archived candidate cannot be reassigned or deactivated");
        Position p = ElectionService.GetPositionById(position);
        p.PositionName="Renamed for future election"; p.IsActive=false;
        Check(ElectionService.UpdatePosition(p), "Shared position may be maintained for future elections");
        DataTable results = ElectionService.GetResults(first);
        Check(results.Rows.Count == 2 && (string)results.Rows[0]["PositionName"] == "Original President"
            && (int)results.Rows[0]["VoteCount"] == 1 && (string)results.Rows[0]["Outcome"] == "Winner",
            "Frozen results survive position rename/deactivation and existing Results service uses snapshot");
        p.IsActive=true;
        ElectionService.UpdatePosition(p);
        Check(ElectionArchiveService.GetById(first).Rows.Count == 1
            && ElectionArchiveService.GetParticipation(first, false).Rows.Count == 1,
            "7/8. Previous archive remains accessible and new election does not overwrite it");
        RejectMutation("UPDATE dbo.Elections SET Status='Open' WHERE ElectionID=" + first, "Database rejects archived election update");
        RejectMutation("UPDATE dbo.ElectionArchiveResults SET VoteCount=99 WHERE ElectionID=" + first, "Database rejects result snapshot overwrite");
        RejectMutation("UPDATE dbo.ElectionArchives SET ElectionTitle='Changed' WHERE ElectionID=" + first, "Database rejects archive header overwrite");
        RejectMutation("DELETE FROM dbo.ElectionArchiveParticipation WHERE ElectionID=" + first, "Database rejects participation snapshot deletion");
        RejectMutation("UPDATE dbo.VoteDetails SET CandidateID=" + alternative + " WHERE VoteID IN (SELECT VoteID FROM dbo.Votes WHERE ElectionID=" + first + ")", "Database rejects archived ballot edits");
        Check(Count("SELECT COUNT(*) FROM dbo.Votes WHERE ElectionID=" + first) == 1,
            "Original voting record remains stored");
    }

    private static void CloseThroughAdmin(int electionId)
    {
        Reply page = admin.Get("/Admin/ManageElections.aspx");
        Match row = Regex.Match(page.Body, @"<tr\b[^>]*>\s*<td>" + electionId + @"</td>.*?</tr>", RegexOptions.Singleline);
        Match close = Regex.Match(row.Value, "name=\"([^\"]*btnClose)\"");
        Check(close.Success, "Authorized admin sees Close action");
        Reply reply = admin.Post("/Admin/ManageElections.aspx", page.Body,
            new Dictionary<string,string> { { HttpUtility.HtmlDecode(close.Groups[1].Value), "Close" } });
        Check(reply.Status == 200 && reply.Body.Contains("Election closed and archived"),
            "3. Actual authorized Close postback archives immediately");
    }

    private static void TestManualCloseAndWinners()
    {
        AddStudent("manual-voter", true);
        int election = NewElection("Manual close fixture", false);
        int a = AddCandidate(election, "Tie candidate A");
        int b = AddCandidate(election, "Tie candidate B");
        AddCandidate(election, "Zero vote candidate");
        Check(ElectionService.SetStatus(election, "Open"), "Open manual close fixture");
        Check(VotingService.CastVote("voter", election, Ballot(a)) == VoteResult.Success
            && VotingService.CastVote("manual-voter", election, Ballot(b)) == VoteResult.Success,
            "Each student can vote in a new election without losing earlier participation");
        CloseThroughAdmin(election);
        DataTable results = ElectionArchiveService.GetResults(election);
        Check((string)results.Rows[0]["Outcome"] == "Tie" && (string)results.Rows[1]["Outcome"] == "Tie"
            && (string)results.Rows[2]["Outcome"] == "", "Existing highest-positive/tie rule preserved; zero votes never wins");
        Check((string)Archive(election)["ClosedBy"] == "Archive Test Admin"
            && (string)Archive(election)["CloseReason"] == "AdminClosed", "Manual archive records authorized admin name");
        int future = NewElection("Manual close before scheduled start", true);
        AddCandidate(future, "Future candidate");
        Check(ElectionService.SetStatus(future, "Open") && !ElectionService.CanVote(ElectionService.GetById(future)),
            "Scheduled election can freeze roster in advance without accepting early votes");
        Check(!ElectionArchiveService.ArchiveElection(future), "Scheduled election is not prematurely archived");
        CloseThroughAdmin(future);
        Check(ElectionService.EffectiveStatus(ElectionService.GetById(future)) == "Closed",
            "Official manual close wins over a future start date");
        Check((string)ElectionArchiveService.GetResults(future).Rows[0]["Outcome"] == "",
            "Zero-ballot election does not declare a winner");
    }

    private static void TestConcurrencyAndRollback()
    {
        Task<bool>[] repeats = new Task<bool>[6];
        for (int i=0; i<repeats.Length; i++) repeats[i]=Task.Factory.StartNew(() => ElectionArchiveService.ArchiveElection(first));
        Task.WaitAll(repeats);
        bool all=true;
        foreach (Task<bool> repeat in repeats) all=all && repeat.Result;
        Check(all && Count("SELECT COUNT(*) FROM dbo.ElectionArchives WHERE ElectionID=" + first) == 1
            && Count("SELECT COUNT(*) FROM dbo.ElectionArchiveParticipation WHERE ElectionID=" + first) == 2,
            "9. Concurrent/repeated archiving produces exactly one complete archive");

        int race=NewElection("Concurrent close and ballot", false);
        int candidate=AddCandidate(race, "Race candidate");
        Check(ElectionService.SetStatus(race, "Open"), "Open close/vote race fixture");
        Task<VoteResult> vote=Task.Factory.StartNew(() => VotingService.CastVote("late", race, Ballot(candidate)));
        Task<bool> close=Task.Factory.StartNew(() => ElectionService.SetStatus(race, "Closed"));
        Task.WaitAll(vote, close);
        Check(close.Result && (vote.Result == VoteResult.Success || vote.Result == VoteResult.ElectionNotOpen)
            && (int)Archive(race)["TotalVoted"] == Count("SELECT COUNT(*) FROM dbo.Votes WHERE ElectionID=" + race),
            "Concurrent close/vote serializes without a lost or partially archived ballot");

        int rollback=NewElection("Rollback fixture", false);
        AddCandidate(rollback, "Rollback candidate");
        Check(ElectionService.SetStatus(rollback, "Open"), "Open rollback fixture");
        // This fault trigger exists only in the runner-created disposable database.
        DatabaseHelper.ExecuteNonQuery(@"CREATE TRIGGER dbo.Test_ArchiveFailure ON dbo.ElectionArchiveResults
            AFTER INSERT AS BEGIN THROW 51001, 'Isolated test failure', 1; END");
        try
        {
            Check(!ElectionService.SetStatus(rollback, "Closed") && !ElectionArchiveService.IsArchived(rollback)
                && ElectionService.GetById(rollback).Status == "Open"
                && Count("SELECT COUNT(*) FROM dbo.ElectionArchiveParticipation WHERE ElectionID=" + rollback) == 0,
                "Archive failure rolls back status, header and participation atomically");
        }
        finally { DatabaseHelper.ExecuteNonQuery("DROP TRIGGER dbo.Test_ArchiveFailure"); }
        Check(ElectionService.SetStatus(rollback, "Closed"), "Failed archival safely retries without duplicate records");

        int deadline=NewElection("Deadline during ballot validation", false);
        int delayed=AddCandidate(deadline, "Delayed candidate");
        Check(ElectionService.SetStatus(deadline, "Open"), "Open lock-delayed ballot fixture");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET EndDateTime=DATEADD(second,2,GETDATE()) WHERE ElectionID=@ID",
            DatabaseHelper.Parameter("@ID", deadline));
        Task<VoteResult> delayedVote;
        using (SqlConnection conn=DatabaseHelper.CreateConnection())
        {
            conn.Open();
            using (SqlTransaction tx=conn.BeginTransaction())
            {
                using (SqlCommand cmd=new SqlCommand("SELECT CandidateID FROM dbo.Candidates WITH (XLOCK, HOLDLOCK) WHERE CandidateID=@ID", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@ID", delayed);
                    cmd.ExecuteScalar();
                }
                delayedVote=Task.Factory.StartNew(() => VotingService.CastVote("late", deadline, Ballot(delayed)));
                Thread.Sleep(3000); // Deliberately cross only this isolated fixture's deadline.
                tx.Commit();
            }
        }
        Check(delayedVote.Result == VoteResult.ElectionNotOpen && !VotingService.HasVoted("late", deadline),
            "A ballot delayed in validation across the deadline is not accepted");
    }

    private static void TestLegacyAndEmptyRoster()
    {
        int legacy = Convert.ToInt32(DatabaseHelper.ExecuteScalar(@"INSERT dbo.Elections
            (ElectionTitle, StartDateTime, EndDateTime, Status, ResultReleaseRule)
            VALUES ('Legacy existing election', DATEADD(hour,-1,GETDATE()), DATEADD(hour,1,GETDATE()), 'Open', 'AfterClose'); SELECT SCOPE_IDENTITY()"));
        int candidate=AddCandidate(legacy, "Legacy candidate");
        Check(VotingService.CastVote("voter", legacy, Ballot(candidate)) == VoteResult.Success,
            "Legacy ongoing election retains existing voting eligibility until it closes");
        Expire(legacy);
        ElectionArchiveService.ReconcileExpiredElections();
        DataRow old=Archive(legacy);
        Check(old["TotalEligible"] == DBNull.Value && old["TotalNotVoted"] == DBNull.Value
            && old["ParticipationPercentage"] == DBNull.Value && (int)old["TotalVoted"] == 1
            && ElectionArchiveService.GetParticipation(legacy, false).Rows.Count == 0,
            "Legacy archive preserves known voters but never guesses historical non-voters or turnout");
        Check(Count("SELECT COUNT(*) FROM dbo.ElectionEligibleStudents WHERE ElectionID=" + legacy) == 0,
            "Reconciliation never backfills legacy electorate using today's students");

        int previouslyClosed=NewElection("Legacy manually closed; closure time unknown", false);
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET Status='Closed' WHERE ElectionID=@ID",
            DatabaseHelper.Parameter("@ID", previouslyClosed));
        Check(ElectionArchiveService.ArchiveElection(previouslyClosed)
            && Archive(previouslyClosed)["ClosedAt"] == DBNull.Value,
            "Previously closed legacy election does not fabricate its missing actual closure timestamp");

        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Students SET IsActive=0");
        int empty=NewElection("Empty roster fixture", false);
        Check(ElectionService.SetStatus(empty, "Open") && ElectionService.SetStatus(empty, "Closed"),
            "A legitimately empty frozen electorate can be opened/closed");
        Check((int)Archive(empty)["TotalEligible"] == 0 && (decimal)Archive(empty)["ParticipationPercentage"] == 0m,
            "Known empty roster is distinct from missing historical eligibility; no division by zero");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Students SET IsActive=1 WHERE StudentID='late'");
    }

    private static void TestWebSecurity()
    {
        Browser anonymous=new Browser();
        Check(anonymous.Get("/Admin/ElectionArchives.aspx").Location == "/Admin/Login.aspx"
            && anonymous.Get("/Admin/ElectionArchives.aspx?electionId=" + first).Location == "/Admin/Login.aspx",
            "Anonymous archive list and details are blocked");
        Browser student=new Browser();
        Reply login=student.Get("/Student/Login.aspx");
        Check(student.Post("/Student/Login.aspx", login.Body, new Dictionary<string,string> {
            {"txtStudentID","late"}, {"txtPassword",Password}, {"btnLogin","Log In"}
        }).Location == "/Student/Information.aspx", "Student authentication still works");
        Check(student.Get("/Admin/ElectionArchives.aspx").Location == "/Admin/Login.aspx"
            && student.Get("/Admin/ElectionArchives.aspx?electionId=" + first).Location == "/Admin/Login.aspx"
            && student.Post("/Admin/ElectionArchives.aspx?electionId=" + first, "", new Dictionary<string,string>()).Location == "/Admin/Login.aspx",
            "10. Student GET/POST cannot access admin archive list or details");
        Reply list=admin.Get("/Admin/ElectionArchives.aspx");
        Check(list.Status == 200 && list.Body.Contains("View Details") && list.Body.Contains("Unavailable"),
            "Authorized admin sees archive list including incomplete legacy history");
        Reply details=admin.Get("/Admin/ElectionArchives.aspx?electionId=" + first);
        Check(details.Status == 200 && details.Body.Contains("Original voter") && details.Body.Contains("Original nonvoter")
            && details.Body.Contains("50.00%") && details.Body.Contains("Winner"),
            "Admin details render frozen participation, statistics and results");
        Check(details.Body.Contains("&lt;script&gt;") && !details.Body.Contains("<script>one</script>")
            && !details.Body.Contains("<script>election</script>"), "Snapshot text is HTML-encoded");
        Check(details.Headers["Cache-Control"] != null && details.Headers["Cache-Control"].Contains("no-store"),
            "Sensitive admin archive details are not browser-cached");
        Check(!details.Body.Contains(Password) && !details.Body.Contains("VoteTimestamp"),
            "Archive UI contains no credentials or per-student ballot timestamps");
        Check(Count(@"SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID('dbo.ElectionArchiveParticipation')
            AND name IN ('CandidateID','VoteID','VoteTimestamp','PasswordHash')") == 0,
            "Participation snapshot schema has no candidate/ballot identifiers or credentials");
        Check(admin.Get("/Admin/ElectionArchives.aspx?electionId=1%20OR%201=1").Status == 400,
            "Invalid/injection archive ID is rejected");
        Check(admin.Get("/Admin/ElectionArchives.aspx?electionId=2147483647").Status == 404,
            "Missing archive gives a safe not-found response");
        Check(admin.Get("/Admin/Dashboard.aspx").Body.Contains("ElectionArchives.aspx"),
            "Existing dashboard navigation includes Election Archives");
        Reply results=admin.Get("/Admin/Results.aspx");
        Reply selected=admin.Post("/Admin/Results.aspx", results.Body, new Dictionary<string,string> {
            {"ddlElection",first.ToString()}, {"btnViewResults","View Results"}
        });
        Check(selected.Status == 200 && selected.Body.Contains("Original President") && selected.Body.Contains("saved election archive"),
            "Existing historical Results page reads the saved archive after position changes");
        Check(!selected.Body.Contains("<script>one</script>") && selected.Body.Contains("&lt;script&gt;"),
            "Existing Results page also HTML-encodes archived names");
    }

    private static void RejectMutation(string sql, string label)
    {
        bool rejected=false;
        try { DatabaseHelper.ExecuteNonQuery(sql); }
        catch (SqlException ex) { rejected=ex.Number == 51000; }
        Check(rejected, label);
    }

    private sealed class Reply
    {
        public int Status;
        public string Body, Location;
        public WebHeaderCollection Headers;
    }

    private sealed class Browser
    {
        private readonly CookieContainer cookies=new CookieContainer();
        public Reply Get(string path) { return Send(path, null); }
        public Reply Post(string path, string html, Dictionary<string,string> fields)
        {
            Dictionary<string,string> form=new Dictionary<string,string>();
            foreach (Match input in Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                if (!Regex.IsMatch(input.Value, "type=\"hidden\"", RegexOptions.IgnoreCase)) continue;
                Match name=Regex.Match(input.Value, "name=\"([^\"]+)\"");
                Match value=Regex.Match(input.Value, "value=\"([^\"]*)\"");
                if (name.Success) form[HttpUtility.HtmlDecode(name.Groups[1].Value)]=HttpUtility.HtmlDecode(value.Groups[1].Value);
            }
            foreach (KeyValuePair<string,string> field in fields) form[field.Key]=field.Value;
            List<string> encoded=new List<string>();
            foreach (KeyValuePair<string,string> field in form)
                encoded.Add(HttpUtility.UrlEncode(field.Key) + "=" + HttpUtility.UrlEncode(field.Value));
            return Send(path, string.Join("&", encoded.ToArray()));
        }
        private Reply Send(string path, string form)
        {
            HttpWebRequest request=(HttpWebRequest)WebRequest.Create(url + path);
            request.CookieContainer=cookies;
            request.AllowAutoRedirect=false;
            request.Timeout=30000;
            if (form != null)
            {
                request.Method="POST";
                request.ContentType="application/x-www-form-urlencoded";
                byte[] bytes=Encoding.UTF8.GetBytes(form);
                request.ContentLength=bytes.Length;
                using (Stream stream=request.GetRequestStream()) stream.Write(bytes,0,bytes.Length);
            }
            HttpWebResponse response;
            try { response=(HttpWebResponse)request.GetResponse(); }
            catch (WebException ex) { response=ex.Response as HttpWebResponse; if (response == null) throw; }
            using (response)
            using (StreamReader reader=new StreamReader(response.GetResponseStream()))
                return new Reply { Status=(int)response.StatusCode, Location=response.Headers["Location"], Body=reader.ReadToEnd(), Headers=response.Headers };
        }
    }
}
