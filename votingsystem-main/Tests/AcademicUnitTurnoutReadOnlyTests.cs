using System;
using System.Data;
using System.Globalization;
using System.Reflection;
using STIVotingSystem.Classes;

internal static class AcademicUnitTurnoutReadOnlyTests
{
    private static int checks;
    private static readonly MethodInfo Query = typeof(AcademicUnitTurnoutService).GetMethod("BuildCountsSql", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly MethodInfo Group = typeof(AcademicUnitTurnoutService).GetMethod("BuildFromCounts", BindingFlags.Static | BindingFlags.NonPublic);
    private static void Check(bool value, string label) { if (!value) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    private static ElectionParticipation Participation(int eligible, int voted, bool captured)
    {
        ElectionParticipation result = new ElectionParticipation();
        typeof(ElectionParticipation).GetProperty("TotalEligible").SetValue(result, eligible, null);
        typeof(ElectionParticipation).GetProperty("Voted").SetValue(result, voted, null);
        typeof(ElectionParticipation).GetProperty("UsesCapturedEligibility").SetValue(result, captured, null);
        return result;
    }
    private static AcademicUnitTurnout Build(DataTable rows, int eligible, int voted)
    {
        return (AcademicUnitTurnout)Group.Invoke(null, new object[] { rows, Participation(eligible, voted, true), "Read-only test source." });
    }
    private static DataTable Fixture(int id, bool captured, bool snapshotsInstalled)
    {
        // SELECT-only CTE data: no DB records, schema, temp tables or fake ballots.
        const string fixtures = @"WITH FixtureElections(ElectionID,EligibilityCapturedAt) AS (
            SELECT * FROM (VALUES (101,CAST('2026-11-01' AS datetime2)),(103,CAST('2026-11-01' AS datetime2)),
                (104,CAST(NULL AS datetime2)),(105,CAST('2026-11-01' AS datetime2))) e(ID,Cutoff)),
            FixtureStudents(StudentID,Program,IsActive) AS (
                SELECT * FROM (VALUES ('a','Current changed program',1),('b','Now inactive',0),('c','Current other program',1),
                    ('d',CAST(NULL AS varchar(100)),1),('e','  CC  ',1)) s(ID,Program,Active)),
            FixtureEligibleStudents(ElectionID,StudentID,Program) AS (
                SELECT * FROM (VALUES (101,'a','AA'),(101,'b','AA'),(101,'c','BB'),(101,'d',CAST(NULL AS varchar(100))),
                    (101,'e',''),(101,'f','   '),(105,'a','Frozen after capture')) s(Election,ID,Program)),
            FixtureVotes(ElectionID,StudentID) AS (
                SELECT * FROM (VALUES (101,'a'),(101,'a'),(101,'c'),(101,'e'),(101,'outside'),(999,'b'),
                    (104,'a'),(104,'c'),(104,'c')) v(Election,ID)), ";
        string query = (string)Query.Invoke(null, new object[] { captured, snapshotsInstalled });
        query = fixtures + query.Substring("WITH ".Length).Replace("dbo.ElectionEligibleStudents", "FixtureEligibleStudents")
            .Replace("dbo.Elections", "FixtureElections").Replace("dbo.Students", "FixtureStudents").Replace("dbo.Votes", "FixtureVotes");
        return DatabaseHelper.GetDataTable(query, DatabaseHelper.Parameter("@ElectionID", id));
    }
    private static DataTable Counts()
    {
        DataTable table = new DataTable(); table.Columns.Add("Program", typeof(string)); table.Columns.Add("Eligible", typeof(int)); table.Columns.Add("Voted", typeof(int)); return table;
    }
    private static int Main()
    {
        try
        {
            AcademicUnitTurnout captured = Build(Fixture(101, true, true), 6, 3);
            Check(captured.IsAvailable && captured.TotalEligible == 6 && captured.TotalVoted == 3 && captured.Units.Count == 3, "Frozen program groups reconcile including missing programs");
            Check(captured.Units[0].Program == "AA" && captured.Units[0].Eligible == 2 && captured.Units[0].Voted == 1,
                "Distinct successful voters exclude duplicate submissions, other elections, outsider votes and today's program/account changes");
            Check(captured.Units[1].Program == "BB" && captured.Units[1].Percentage == 100 && captured.Units[1].IndicatorClass == "academic-unit-navy", "100% captured unit uses navy");
            Check(captured.Units[2].ProgramName == "Program not recorded" && captured.Units[2].Eligible == 3 && captured.Units[2].Voted == 1,
                "Null, empty and whitespace programs form one explicit missing-program group");
            Check(captured.Units[2].PercentText == "33.3" && captured.Units[2].IndicatorClass == "academic-unit-gold", "Partial participation uses position-independent student counts and gold below 70%");
            AcademicUnitTurnout live = Build(Fixture(104, false, true), 4, 2);
            Check(live.IsAvailable && live.TotalEligible == 4 && live.TotalVoted == 2, "Uncaptured current eligibility uses the same active-student cohort as Voting Progress");
            Check(Build(Fixture(104, false, false), 4, 2).IsAvailable, "Pre-snapshot schema query remains compatible");
            Check(!Build(Fixture(105, false, true), 4, 0).IsAvailable, "Concurrent eligibility capture cannot silently publish today's programs as frozen history");
            AcademicUnitTurnout empty = Build(Fixture(103, true, true), 0, 0);
            Check(empty.IsAvailable && empty.Units.Count == 0 && empty.TotalEligible == 0, "Captured empty roster stays empty with no division by zero or invented programs");
            Check(!Build(Fixture(101, true, true), 7, 3).IsAvailable && !Build(Fixture(101, true, true), 6, 4).IsAvailable, "Mismatched eligibility or voter totals fail closed instead of showing non-reconciling rows");
            DataTable threshold = Counts(); threshold.Rows.Add("AT70", 10, 7); threshold.Rows.Add("BELOW70", 100, 69); threshold.Rows.Add("ZERO", 0, 0);
            AcademicUnitTurnout colors = Build(threshold, 110, 76);
            Check(colors.IsAvailable && colors.Units[0].IndicatorClass == "academic-unit-navy" && colors.Units[1].IndicatorClass == "academic-unit-gold"
                && colors.Units[2].PercentText == "0.0", "Exact 70% threshold is navy; below threshold/zero is gold, visual only");
            DataTable names = Counts(); names.Rows.Add(" XX ", 1, 1); names.Rows.Add("xx", 2, 0); names.Rows.Add("Recorded full program name", 1, 0);
            AcademicUnitTurnout normalized = Build(names, 4, 1);
            Check(normalized.Units.Count == 2 && normalized.Units[0].ProgramName == "Recorded full program name" && normalized.Units[1].Eligible == 3,
                "Stored full names are preserved and trimmed/case-equivalent program codes are combined without a hardcoded catalog");
            DataTable courses = Counts();
            courses.Rows.Add("BSCS", 1, 1); courses.Rows.Add("BSHM", 1, 0); courses.Rows.Add("BSIT", 1, 0); courses.Rows.Add("UNKNOWN", 1, 0);
            AcademicUnitTurnout courseNames = Build(courses, 4, 1);
            Check(courseNames.Units[0].ProgramName == "Bachelor of Science in Computer Science", "BSCS uses the administrator-supplied course-name mapping");
            Check(courseNames.Units[1].ProgramName == "Bachelor of Science in Hospitality Management", "BSHM uses the administrator-supplied course-name mapping");
            Check(courseNames.Units[2].ProgramName == "Bachelor of Science in Information Technology", "BSIT uses the administrator-supplied course-name mapping");
            Check(courseNames.Units[3].ProgramCode == "UNKNOWN" && courseNames.Units[3].ProgramName == string.Empty, "Unknown programs retain their abbreviation without an invented full title");
            DataTable lowerCase = Counts(); lowerCase.Rows.Add("bsit", 1, 0);
            AcademicUnitParticipation lowerUnit = Build(lowerCase, 1, 0).Units[0];
            Check(lowerUnit.HasProgramCode && lowerUnit.ProgramCode == "bsit" && lowerUnit.ProgramName == "Bachelor of Science in Information Technology", "Verified course lookup is case-insensitive and preserves the recorded code");
            Check(AcademicUnitTurnoutService.GetForElection(null, Participation(0, 0, false)).IsAvailable == false, "No election reports unavailable");
            AcademicUnitTurnout missingHistory = AcademicUnitTurnoutService.GetForElection(new Election { ElectionID = int.MaxValue, Status = "Closed", EndDateTime = DateTime.Today.AddDays(-1) }, Participation(5, 3, false));
            Check(!missingHistory.IsAvailable && missingHistory.Message.Contains("Historical program turnout is unavailable") && missingHistory.Units.Count == 0,
                "Closed election without captured eligibility never reconstructs turnout from current students");
            Election current = ElectionService.GetVotingElection(); ElectionParticipation overall = AdminService.GetElectionParticipation(current == null ? 0 : current.ElectionID);
            AcademicUnitTurnout actual = AcademicUnitTurnoutService.GetForElection(current, overall);
            Check(actual.IsAvailable && actual.ElectionID == current.ElectionID && actual.TotalEligible == overall.TotalEligible && actual.TotalVoted == overall.Voted,
                "Actual selected election's academic totals reconcile with the unchanged Dashboard calculation");
            foreach (AcademicUnitParticipation unit in actual.Units)
                Console.WriteLine("Actual Program={0}; Voted={1}; Eligible={2}; Participation={3}%; Indicator={4}", unit.Program, unit.Voted, unit.Eligible, unit.PercentText, unit.IndicatorClass);
            Console.WriteLine("PASS: {0} academic-unit read-only assertions; no records or schema changed.", checks); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
