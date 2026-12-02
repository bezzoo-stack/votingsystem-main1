using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.UI.HtmlControls;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

internal static class AdminDashboardReadOnlyTests
{
    private static int checks;
    private static readonly MethodInfo QueryBuilder = typeof(AdminService).GetMethod("BuildParticipationSql", BindingFlags.Static | BindingFlags.NonPublic);

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        checks++;
        Console.WriteLine("PASS: " + name);
    }

    private static int Scalar(string sql, int electionId)
    {
        return Convert.ToInt32(DatabaseHelper.ExecuteScalar(sql, DatabaseHelper.Parameter("@ElectionID", electionId)));
    }

    private static void Verify(ElectionParticipation result, int eligible, int voted, bool captured, string name)
    {
        Check(result.TotalEligible == eligible && result.Voted == voted && result.NotYetVoted == eligible - voted
            && result.UsesCapturedEligibility == captured
            && Math.Abs(result.Percentage - (eligible == 0 ? 0 : voted * 100.0 / eligible)) < 0.000001, name);
    }

    private static ElectionParticipation Fixture(int id, bool snapshotsInstalled)
    {
        // SELECT-only CTE fixtures. No inserts, temp tables, new elections or test ballots.
        const string fixtures = @"WITH FixtureElections(ElectionID,EligibilityCapturedAt) AS (
            SELECT * FROM (VALUES (1,CAST('2026-11-01' AS datetime2)),(4,CAST('2026-11-02' AS datetime2)),
                (50001,CAST('2026-12-01' AS datetime2)),(6,CAST('2026-11-02' AS datetime2)),
                (7,CAST(NULL AS datetime2)),(9,CAST('2026-11-02' AS datetime2)),
                (10,CAST('2026-11-02' AS datetime2))) f(ID,Cutoff)),
            FixtureStudents(StudentID,IsActive) AS (
                SELECT * FROM (VALUES ('a',1),('b',0),('c',1),('d',1),('e',1),('late',1)) f(ID,Active)),
            FixtureEligibleStudents(ElectionID,StudentID) AS (
                SELECT * FROM (VALUES (1,'a'),(1,'b'),(4,'a'),(4,'b'),(4,'c'),(4,'d'),(4,'e'),
                    (50001,'a'),(50001,'b'),(9,'b'),(10,'a'),(10,'c'),(10,'d')) f(Election,Student)),
            FixtureVotes(ElectionID,StudentID) AS (
                SELECT * FROM (VALUES (1,'a'),(1,'b'),(4,'a'),(4,'a'),(4,'late'),(6,'a'),
                    (7,'a'),(7,'b'),(9,'b'),(10,'a'),(10,'c')) f(Election,Student)), ";
        string sql = (string)QueryBuilder.Invoke(null, new object[] { snapshotsInstalled });
        sql = fixtures + sql.Substring("WITH ".Length)
            .Replace("dbo.Elections", "FixtureElections")
            .Replace("dbo.Students", "FixtureStudents")
            .Replace("dbo.ElectionEligibleStudents", "FixtureEligibleStudents")
            .Replace("dbo.Votes", "FixtureVotes");
        using (SqlConnection connection = DatabaseHelper.CreateConnection())
        using (SqlCommand command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@ElectionID", id);
            connection.Open();
            using (SqlDataReader reader = command.ExecuteReader())
            {
                reader.Read();
                ElectionParticipation result = new ElectionParticipation();
                typeof(ElectionParticipation).GetProperty("TotalEligible").SetValue(result, reader.GetInt32(0), null);
                typeof(ElectionParticipation).GetProperty("Voted").SetValue(result, reader.GetInt32(1), null);
                typeof(ElectionParticipation).GetProperty("UsesCapturedEligibility").SetValue(result, reader.GetBoolean(2), null);
                return result;
            }
        }
    }

    private static STIVotingSystem.Admin.Dashboard Bind(Election current, ElectionParticipation participation)
    {
        STIVotingSystem.Admin.Dashboard page = new STIVotingSystem.Admin.Dashboard();
        foreach (FieldInfo field in page.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            if (field.FieldType == typeof(Label)) field.SetValue(page, new Label());
            else if (field.FieldType == typeof(HtmlGenericControl)) field.SetValue(page, new HtmlGenericControl("div"));
            else if (field.FieldType == typeof(Panel)) field.SetValue(page, new Panel());
        }
        page.GetType().GetMethod("BindVotingParticipation", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(page, new object[] { current, participation });
        return page;
    }

    private static string Text(STIVotingSystem.Admin.Dashboard page, string field)
    {
        return ((Label)page.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(page)).Text;
    }

    private static void TestBinding(Election current, ElectionParticipation participation)
    {
        STIVotingSystem.Admin.Dashboard page = Bind(current, participation);
        Check(Text(page, "lblVotedCount") == Text(page, "lblProgVoted")
            && Text(page, "lblNotVotedCount") == Text(page, "lblProgNotVoted")
            && Text(page, "lblProgTotal") == participation.TotalEligible.ToString(CultureInfo.InvariantCulture),
            "Cards and progress bind the same election-specific participation result");
        page.GetType().GetMethod("LoadStats", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(page, new object[] { current });
        Check(Text(page, "lblTotalStudents") == AdminService.CountTotalStudents().ToString(CultureInfo.InvariantCulture)
            && Text(page, "lblElectionCount") == ElectionService.GetAll().Count.ToString(CultureInfo.InvariantCulture)
            && Text(page, "lblCandidateCount") == AdminService.CountTotalCandidates().ToString(CultureInfo.InvariantCulture)
            && Text(page, "lblPositionCount") == AdminService.CountTotalPositions().ToString(CultureInfo.InvariantCulture),
            "Other dashboard totals retain their existing definitions");
        int open = 0;
        foreach (Election election in ElectionService.GetAll())
            if (ElectionService.EffectiveStatus(election) == ElectionService.StatusOpen) open++;
        Check(Text(page, "lblOpenElectionCount") == open.ToString(CultureInfo.InvariantCulture), "Open election statistic is preserved");

        // Render a static preview from the actual ASPX and bound labels for offline Chrome layout checks.
        // This does not request the real site, fabricate authentication or run Global.asax.
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        string html = File.ReadAllText(Path.Combine(directory, "site", "Admin", "Dashboard.aspx"));
        html = Regex.Replace(html, @"<%@.*?%>", "", RegexOptions.Singleline);
        html = Regex.Replace(html, @"<uc:AdminSidebar[^>]+/>", "<aside class=\"admin-sidebar\"></aside>");
        html = Regex.Replace(html, @"<asp:Panel ID=""pnlNoElection"".*?</asp:Panel>", "", RegexOptions.Singleline);
        html = Regex.Replace(html, @"<asp:Label\b[^>]+/>", delegate(Match match) {
            string id = Regex.Match(match.Value, "ID=\"([^\"]+)\"").Groups[1].Value;
            return "<span id=\"" + id + "\">" + Text(page, id) + "</span>";
        });
        html = html.Replace("id=\"progressVoting\" runat=\"server\"", "id=\"progressVoting\" style=\"width:" + Text(page, "lblVotingPercentage") + "\"");
        File.WriteAllText(Path.Combine(directory, "site", "Admin", "Dashboard-preview.html"), html);

        STIVotingSystem.Admin.Dashboard empty = Bind(null, new ElectionParticipation());
        Check(Text(empty, "lblProgTotal") == "0" && Text(empty, "lblVotedCount") == "0"
            && Text(empty, "lblNotVotedCount") == "0" && Text(empty, "lblVotingPercentage") == "0%",
            "No current election safely displays zero progress with unavailable context");
        STIVotingSystem.Admin.Dashboard future = Bind(new Election { ElectionID = 50001, ElectionTitle = "In-memory future election" }, Fixture(50001, true));
        Check(Text(future, "lblVotedCount") == "0" && Text(future, "lblNotVotedCount") == "2"
            && Text(future, "lblVotingPercentage") == "0%", "Future zero-vote election binds 0% without being created");
    }

    private static int Main()
    {
        try
        {
            Verify(Fixture(4, true), 5, 1, true, "Captured roster ignores other elections, duplicate ballots and out-of-roster records");
            Verify(Fixture(50001, true), 2, 0, true, "New election with no votes starts at zero despite previous-election votes");
            Verify(Fixture(6, true), 0, 0, true, "Captured zero-eligible roster does not fall back to registered students or divide by zero");
            Verify(Fixture(7, true), 5, 1, false, "No snapshot uses current active eligibility, excluding inactive students");
            Verify(Fixture(8, true), 0, 0, false, "Missing election has no invented participation");
            Verify(Fixture(9, true), 1, 1, true, "Captured cohort remains fixed even when a roster student's current account is inactive");
            Verify(Fixture(10, true), 3, 2, true, "Progress uses voted divided by eligible without integer truncation");
            Verify(Fixture(4, false), 5, 2, false, "Pre-snapshot schema uses current active-student eligibility without missing-column errors");
            Verify(AdminService.GetElectionParticipation(0), 0, 0, false, "No-election service result is safe");

            Election current = ElectionService.GetVotingElection();
            int expectedCurrent = Scalar(@"SELECT TOP 1 ElectionID FROM dbo.Elections WHERE IsActive=1
                ORDER BY CASE WHEN Status='Open' AND StartDateTime<=GETDATE() AND EndDateTime>=GETDATE()
                    THEN 0 ELSE 1 END, ElectionID DESC", 0);
            Check(current != null && current.ElectionID == expectedCurrent, "Current election uses the existing voting-election selection policy");
            Election four = ElectionService.GetById(4);
            Check(four != null, "Election #4 exists (read-only inspection)");
            ElectionParticipation actual = AdminService.GetElectionParticipation(4);
            bool captured = Scalar("SELECT COUNT(*) FROM dbo.Elections WHERE ElectionID=@ElectionID AND EligibilityCapturedAt IS NOT NULL", 4) == 1;
            string eligibleSource = captured ? "SELECT StudentID FROM dbo.ElectionEligibleStudents WHERE ElectionID=@ElectionID"
                : "SELECT StudentID FROM dbo.Students WHERE IsActive=1";
            int total = Scalar("SELECT COUNT(*) FROM (" + eligibleSource + ") s", 4);
            int voted = Scalar("SELECT COUNT(*) FROM (" + eligibleSource + @") s WHERE EXISTS
                (SELECT 1 FROM dbo.Votes v WHERE v.ElectionID=@ElectionID AND v.StudentID=s.StudentID)", 4);
            Verify(actual, total, voted, captured, "Election #4 service counts agree with independent read-only eligible/voter queries");
            Console.WriteLine("Election #4: Eligible={0}; Voted={1}; NotYetVoted={2}; Progress={3:0.#}%; Captured={4}; CurrentElection={5}",
                actual.TotalEligible, actual.Voted, actual.NotYetVoted, actual.Percentage, actual.UsesCapturedEligibility, current.ElectionID);
            TestBinding(current, AdminService.GetElectionParticipation(current.ElectionID));
            Console.WriteLine("PASS: {0} read-only assertions; no database records or schema were modified.", checks);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
