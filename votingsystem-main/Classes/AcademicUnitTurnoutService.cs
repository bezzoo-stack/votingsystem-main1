using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;

namespace STIVotingSystem.Classes
{
    /// <summary>SELECT-only program aggregates for the Dashboard's already-resolved cohort.</summary>
    public static class AcademicUnitTurnoutService
    {
        public static AcademicUnitTurnout GetForElection(Election election, ElectionParticipation participation)
        {
            if (election == null || election.ElectionID <= 0)
                return Unavailable("Unavailable: no election is selected by Voting Progress.");
            if (participation == null) throw new ArgumentNullException("participation");
            if (ElectionArchiveDeletionService.IsDeleted(election.ElectionID))
                return Unavailable("Unavailable: this election is no longer in the visible election list.");

            bool captured = participation.UsesCapturedEligibility;
            bool historical = ElectionArchiveService.IsArchived(election.ElectionID)
                || ElectionService.EffectiveStatus(election) == ElectionService.StatusClosed;
            if (!captured && historical)
                return Unavailable("Historical program turnout is unavailable: this election has no captured eligibility roster. Today's student programs cannot reconstruct its historical participation.");

            if (captured && DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT CASE WHEN COL_LENGTH('dbo.ElectionEligibleStudents', 'Program') IS NULL THEN 0 ELSE 1 END", 0) != 1)
                return Unavailable("Historical program turnout is unavailable: program information was not captured in the eligibility roster.");

            DataTable counts = DatabaseHelper.GetDataTable(BuildCountsSql(captured, ElectionArchiveService.IsInstalled()),
                DatabaseHelper.Parameter("@ElectionID", SqlDbType.Int, election.ElectionID));
            string source = captured
                ? "Using the captured eligibility roster and its recorded programs for this election."
                : "Using currently active students, matching Voting Progress. No eligibility snapshot has been captured; these are current eligibility totals, not historical turnout.";
            AcademicUnitTurnout result = BuildFromCounts(counts, participation, source);
            result.ElectionID = election.ElectionID;
            result.UsesCapturedEligibility = captured;
            return result;
        }

        private static string BuildCountsSql(bool captured, bool snapshotsInstalled)
        {
            // Program is the only registered program/course field. No catalog of
            // expanded course names exists, so never manufacture one from codes.
            string eligible = captured
                ? @"SELECT s.StudentID, s.Program FROM dbo.ElectionEligibleStudents s
                    JOIN dbo.Elections e ON e.ElectionID=s.ElectionID
                    WHERE s.ElectionID=@ElectionID AND e.EligibilityCapturedAt IS NOT NULL"
                : @"SELECT s.StudentID, s.Program FROM dbo.Students s WHERE s.IsActive=1
                    AND EXISTS (SELECT 1 FROM dbo.Elections e WHERE e.ElectionID=@ElectionID"
                    + (snapshotsInstalled ? " AND e.EligibilityCapturedAt IS NULL" : string.Empty) + ")";
            // Votes is the successful-submission header; VoteDetails contains
            // individual choices and is deliberately never read. DISTINCT keeps
            // each eligible student in this election's numerator at most once.
            return @"WITH Eligible AS (" + eligible + @")
                SELECT e.Program, COUNT(*) AS Eligible, COUNT(v.StudentID) AS Voted
                FROM Eligible e
                LEFT JOIN (SELECT DISTINCT StudentID FROM dbo.Votes WHERE ElectionID=@ElectionID) v
                    ON v.StudentID=e.StudentID
                GROUP BY e.Program";
        }

        private static AcademicUnitTurnout BuildFromCounts(DataTable counts, ElectionParticipation participation, string source)
        {
            Dictionary<string, AcademicUnitParticipation> programs = new Dictionary<string, AcademicUnitParticipation>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow row in counts.Rows)
            {
                string program = Convert.ToString(row["Program"]).Trim();
                int eligible = Convert.ToInt32(row["Eligible"]);
                int voted = Convert.ToInt32(row["Voted"]);
                if (eligible < 0 || voted < 0 || voted > eligible)
                    return Unavailable("Program turnout is unavailable because the participation counts could not be verified.");
                AcademicUnitParticipation unit;
                if (!programs.TryGetValue(program, out unit))
                {
                    unit = new AcademicUnitParticipation { Program = program };
                    programs.Add(program, unit);
                }
                unit.Eligible += eligible;
                unit.Voted += voted;
            }

            AcademicUnitTurnout result = new AcademicUnitTurnout { Message = source };
            result.Units.AddRange(programs.Values);
            result.Units.Sort(delegate(AcademicUnitParticipation left, AcademicUnitParticipation right)
            {
                if (left.Program.Length == 0) return right.Program.Length == 0 ? 0 : 1;
                if (right.Program.Length == 0) return -1;
                return StringComparer.OrdinalIgnoreCase.Compare(left.Program, right.Program);
            });
            bool missing = false;
            foreach (AcademicUnitParticipation unit in result.Units)
            {
                result.TotalEligible += unit.Eligible;
                result.TotalVoted += unit.Voted;
                if (unit.Program.Length == 0) missing = true;
            }
            // Separate SELECTs can observe a ballot committed between requests.
            // Never publish a breakdown that fails to reconcile with the exact
            // participation instance already used for this page's overall stats.
            if (result.TotalEligible != participation.TotalEligible || result.TotalVoted != participation.Voted)
                return Unavailable("Program turnout is temporarily unavailable because its totals do not match Voting Progress. Reload the page to obtain a consistent breakdown.");
            result.IsAvailable = true;
            if (missing) result.Message += " Students without a recorded program are included under Program not recorded; no program is inferred from today's records.";
            if (result.Units.Count == 0) result.Message += " No eligible students were recorded for this cohort.";
            return result;
        }

        private static AcademicUnitTurnout Unavailable(string message)
        {
            return new AcademicUnitTurnout { Message = message };
        }
    }

    public sealed class AcademicUnitTurnout
    {
        public int ElectionID { get; internal set; }
        public bool IsAvailable { get; internal set; }
        public bool UsesCapturedEligibility { get; internal set; }
        public string Message { get; internal set; }
        public int TotalEligible { get; internal set; }
        public int TotalVoted { get; internal set; }
        public List<AcademicUnitParticipation> Units { get; private set; }

        public AcademicUnitTurnout() { Units = new List<AcademicUnitParticipation>(); }
    }

    public sealed class AcademicUnitParticipation
    {
        // Presentation-only course titles explicitly supplied by the administrator.
        // Unknown programs remain dynamic roster entries, never guessed titles.
        private static readonly Dictionary<string, string> VerifiedProgramNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "BSCS", "Bachelor of Science in Computer Science" },
            { "BSHM", "Bachelor of Science in Hospitality Management" },
            { "BSIT", "Bachelor of Science in Information Technology" }
        };

        public AcademicUnitParticipation() { Program = string.Empty; }
        public string Program { get; internal set; }
        public int Eligible { get; internal set; }
        public int Voted { get; internal set; }
        public double Percentage { get { return Eligible == 0 ? 0 : Voted * 100.0 / Eligible; } }
        public string PercentText { get { return Percentage.ToString("0.0", CultureInfo.InvariantCulture); } }
        public string VotedText { get { return Voted.ToString("N0", CultureInfo.InvariantCulture); } }
        public string EligibleText { get { return Eligible.ToString("N0", CultureInfo.InvariantCulture); } }
        public string IndicatorClass { get { return Percentage >= 70 ? "academic-unit-navy" : "academic-unit-gold"; } }
        public bool HasProgramCode { get { return VerifiedProgramNames.ContainsKey(Program) || (Program.Length > 0 && Program.Length <= 20 && Program.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) < 0 && Program == Program.ToUpperInvariant()); } }
        public string ProgramCode { get { return HasProgramCode ? Program : string.Empty; } }
        public string ProgramName
        {
            get
            {
                if (Program.Length == 0) return "Program not recorded";
                string name;
                if (VerifiedProgramNames.TryGetValue(Program, out name)) return name;
                return HasProgramCode ? string.Empty : Program;
            }
        }
    }
}
