using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Net;
using System.Web;

namespace STIVotingSystem.Classes
{
    /// <summary>
    /// Request-driven reconciliation, NOT an IIS timer/background scheduler.
    /// No schema creation or guessing of historical electorates happens here.
    /// </summary>
    public static class ElectionArchiveService
    {
        /// <summary>
        /// Fail safe to automatic archiving. A pause is allowed ONLY for direct local
        /// IIS Express requests using both a Debug DLL and debug-enabled Web.config.
        /// No request context (jobs/services), Release DLLs and full IIS cannot pause.
        /// This policy never changes dates, voting eligibility or manual Close.
        /// </summary>
        public static bool AutomaticArchivingEnabled
        {
            get
            {
                string requested = ConfigurationManager.AppSettings["EnableAutomaticElectionArchiving"];
                bool configured;
                if (!bool.TryParse(requested, out configured) || configured) return true;
                try
                {
                    HttpContext context = HttpContext.Current;
                    if (context == null) return true;
                    bool debugBuild;
#if DEBUG
                    debugBuild = true;
#else
                    debugBuild = false;
#endif
                    HttpRequest request = context.Request;
                    IPAddress hostAddress;
                    IPAddress localAddress;
                    string host = request.Url.Host.Trim('[', ']');
                    bool loopbackHost = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                        || (IPAddress.TryParse(host, out hostAddress) && IPAddress.IsLoopback(hostAddress));
                    bool loopbackServer = IPAddress.TryParse(request.ServerVariables["LOCAL_ADDR"], out localAddress)
                        && IPAddress.IsLoopback(localAddress);
                    bool forwarded = request.Headers["Forwarded"] != null
                        || request.Headers["X-Forwarded-For"] != null
                        || request.Headers["X-Forwarded-Host"] != null
                        || request.Headers["X-Forwarded-Proto"] != null
                        || request.Headers["X-Original-For"] != null
                        || request.Headers["X-ARR-LOG-ID"] != null;
                    string processName;
                    using (Process process = Process.GetCurrentProcess()) processName = process.ProcessName;
                    return EvaluateAutomaticArchivingPolicy(requested, debugBuild, context.IsDebuggingEnabled,
                        string.Equals(processName, "iisexpress", StringComparison.OrdinalIgnoreCase),
                        request.IsLocal, loopbackHost && loopbackServer, forwarded);
                }
                catch (Exception)
                {
                    // Unknown host/configuration context must never silently disable production archiving.
                    return true;
                }
            }
        }

        internal static bool EvaluateAutomaticArchivingPolicy(string requested, bool debugBuild,
            bool debugEnabled, bool iisExpress, bool localRequest, bool loopback, bool forwarded)
        {
            bool enabled;
            if (!bool.TryParse(requested, out enabled) || enabled) return true;
            return !(debugBuild && debugEnabled && iisExpress && localRequest && loopback && !forwarded);
        }

        public static bool IsInstalled()
        {
            const string key = "ElectionArchives.Installed";
            HttpContext context = HttpContext.Current;
            if (context != null && context.Items[key] != null)
                return (bool)context.Items[key];
            bool ready = DatabaseHelper.ExecuteScalarOrDefault<int>(@"SELECT CASE WHEN
                COL_LENGTH('dbo.Elections', 'EligibilityCapturedAt') IS NOT NULL
                AND OBJECT_ID('dbo.ElectionEligibleStudents', 'U') IS NOT NULL
                AND OBJECT_ID('dbo.ElectionArchives', 'U') IS NOT NULL
                AND OBJECT_ID('dbo.ElectionArchiveParticipation', 'U') IS NOT NULL
                AND OBJECT_ID('dbo.ElectionArchiveResults', 'U') IS NOT NULL THEN 1 ELSE 0 END", 0) == 1;
            if (context != null) context.Items[key] = ready;
            return ready;
        }

        public static bool IsArchived(int electionId)
        {
            return IsInstalled() && DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.ElectionArchives WHERE ElectionID=@ID", 0,
                DatabaseHelper.Parameter("@ID", electionId)) > 0;
        }

        // Called within the opening/creation transaction, BEFORE publishing Status=Open.
        internal static void CaptureEligibility(int electionId, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = @"IF EXISTS (SELECT 1 FROM dbo.Elections
                    WHERE ElectionID=@ID AND EligibilityCapturedAt IS NULL)
                BEGIN
                    IF EXISTS (SELECT 1 FROM dbo.Votes WHERE ElectionID=@ID)
                        THROW 51000, 'An existing electorate cannot be reconstructed from current students.', 1;
                    INSERT dbo.ElectionEligibleStudents (ElectionID, StudentID, FullName, Program, YearLevel)
                    SELECT @ID, StudentID, FullName, Program, YearLevel
                    FROM dbo.Students WITH (HOLDLOCK) WHERE IsActive=1;
                    UPDATE dbo.Elections SET EligibilityCapturedAt=GETDATE() WHERE ElectionID=@ID;
                END";
            using (SqlCommand cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@ID", electionId);
                cmd.ExecuteNonQuery();
            }
        }

        public static bool IsEligible(string studentId, int electionId)
        {
            if (!IsInstalled()) return true; // Compatibility until the reviewed migration is applied.
            return DatabaseHelper.ExecuteScalarOrDefault<int>(@"SELECT COUNT(*) FROM dbo.Elections e
                WHERE e.ElectionID=@ID AND (e.EligibilityCapturedAt IS NULL OR EXISTS
                    (SELECT 1 FROM dbo.ElectionEligibleStudents s
                     WHERE s.ElectionID=e.ElectionID AND s.StudentID=@Student))", 0,
                DatabaseHelper.Parameter("@ID", electionId),
                DatabaseHelper.Parameter("@Student", studentId)) > 0;
        }

        internal static bool IsEligible(string studentId, int electionId, SqlConnection conn, SqlTransaction tx)
        {
            // The caller already holds the election update lock. Roster rows are frozen.
            using (SqlCommand cmd = new SqlCommand(@"SELECT COUNT(*) FROM dbo.Elections e
                WHERE e.ElectionID=@ID AND (e.EligibilityCapturedAt IS NULL OR EXISTS
                    (SELECT 1 FROM dbo.ElectionEligibleStudents s
                     WHERE s.ElectionID=e.ElectionID AND s.StudentID=@Student))", conn, tx))
            {
                cmd.Parameters.AddWithValue("@ID", electionId);
                cmd.Parameters.AddWithValue("@Student", studentId);
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        /// <summary>Automatic path: false when paused, not due or not found; existing archives are success.</summary>
        public static bool ArchiveElection(int electionId)
        {
            return ArchiveElection(electionId, false, null);
        }

        // Manual close is internal: only the protected Manage Elections action supplies it.
        internal static bool CloseAndArchive(int electionId, string adminName)
        {
            return ArchiveElection(electionId, true, adminName);
        }

        private static bool ArchiveElection(int electionId, bool manualClose, string adminName)
        {
            // All automatic entry points (including edit/open/candidate guards) come through here.
            // Manual Close deliberately bypasses only this pause, never voting restrictions.
            if (!manualClose && !AutomaticArchivingEnabled) return false;
            if (!IsInstalled()) return false;
            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        // Same first lock as CastVote/open/edit. Existing in-flight ballots finish
                        // before the snapshot; subsequent ballots see Closed. No partial archives.
                        using (SqlCommand cmd = new SqlCommand(@"SELECT ElectionID FROM dbo.Elections
                            WITH (UPDLOCK, HOLDLOCK) WHERE ElectionID=@ID", conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@ID", electionId);
                            if (cmd.ExecuteScalar() == null) return false;
                        }
                        const string sql = @"
                            IF EXISTS (SELECT 1 FROM dbo.ElectionArchives WHERE ElectionID=@ID)
                            BEGIN SELECT 1; RETURN; END;
                            DECLARE @Now DATETIME=GETDATE(), @Cutoff DATETIME2, @End DATETIME,
                                @Status NVARCHAR(40), @Voted INT, @Eligible INT, @Complete BIT=0;
                            SELECT @Cutoff=EligibilityCapturedAt, @End=EndDateTime, @Status=Status
                                FROM dbo.Elections WHERE ElectionID=@ID;
                            IF @Manual=0 AND @Status<>'Closed' AND @End>=@Now
                            BEGIN SELECT 0; RETURN; END;
                            SELECT @Voted=COUNT(*) FROM dbo.Votes WHERE ElectionID=@ID;
                            IF @Cutoff IS NOT NULL AND NOT EXISTS
                                (SELECT 1 FROM dbo.Votes v WHERE v.ElectionID=@ID AND NOT EXISTS
                                    (SELECT 1 FROM dbo.ElectionEligibleStudents s
                                     WHERE s.ElectionID=@ID AND s.StudentID=v.StudentID))
                            BEGIN
                                SET @Complete=1;
                                SELECT @Eligible=COUNT(*) FROM dbo.ElectionEligibleStudents WHERE ElectionID=@ID;
                            END;

                            -- Update before inserting the archive: the read-only trigger then seals it.
                            UPDATE dbo.Elections SET Status='Closed' WHERE ElectionID=@ID;
                            INSERT dbo.ElectionArchives
                                (ElectionID, ElectionTitle, StartDateTime, EndDateTime, OriginalStatus,
                                 FinalStatus, ResultReleaseRule, OriginalIsActive, ClosedAt, ArchivedAtUtc,
                                 CloseReason, ClosedBy, EligibilityCapturedAt, TotalEligible, TotalVoted,
                                 TotalNotVoted, ParticipationPercentage, HistoryNote)
                            SELECT ElectionID, ElectionTitle, StartDateTime, EndDateTime, @Status,
                                'Closed', ResultReleaseRule, IsActive,
                                CASE WHEN @Status='Closed' THEN NULL WHEN @End<@Now THEN @End ELSE @Now END, SYSUTCDATETIME(),
                                CASE WHEN @Manual=1 THEN 'AdminClosed' WHEN @Status='Closed'
                                     THEN 'PreviouslyClosed' ELSE 'Expired' END,
                                @Admin, @Cutoff, @Eligible, @Voted,
                                CASE WHEN @Complete=1 THEN @Eligible-@Voted END,
                                CASE WHEN @Complete=1 THEN
                                    CASE WHEN @Eligible=0 THEN 0 ELSE @Voted*100.0/@Eligible END END,
                                CASE WHEN @Complete=1 THEN
                                    'Eligibility and student details are frozen at first Open. Results are captured at reconciliation; archive time may be later than the voting deadline.'
                                ELSE 'Historical eligibility unavailable. Non-voters, eligible total and turnout are unknown. Known voter profile details and available results were captured at reconciliation, not reconstructed as of the old election date.' END
                            FROM dbo.Elections WHERE ElectionID=@ID;

                            IF @Complete=1
                                INSERT dbo.ElectionArchiveParticipation
                                    (ElectionID, StudentID, FullName, Program, YearLevel, HasVoted)
                                SELECT @ID, s.StudentID, s.FullName, s.Program, s.YearLevel,
                                    CASE WHEN EXISTS (SELECT 1 FROM dbo.Votes v
                                        WHERE v.ElectionID=@ID AND v.StudentID=s.StudentID) THEN 1 ELSE 0 END
                                FROM dbo.ElectionEligibleStudents s WHERE s.ElectionID=@ID;
                            ELSE
                                INSERT dbo.ElectionArchiveParticipation
                                    (ElectionID, StudentID, FullName, Program, YearLevel, HasVoted)
                                SELECT @ID, v.StudentID, s.FullName, s.Program, s.YearLevel, 1
                                FROM dbo.Votes v JOIN dbo.Students s ON s.StudentID=v.StudentID
                                WHERE v.ElectionID=@ID;

                            -- Aggregate only: no student/vote IDs are copied into results.
                            -- Include inactive positions too, so recorded votes never disappear.
                            ;WITH Counts AS
                            (
                                SELECT p.PositionID, p.PositionName, p.SortOrder, c.CandidateID,
                                    c.CandidateName, c.PartyName, c.IsActive,
                                    COUNT(CASE WHEN v.VoteID IS NOT NULL THEN 1 END) AS VoteCount
                                FROM dbo.Candidates c WITH (HOLDLOCK)
                                JOIN dbo.Positions p WITH (HOLDLOCK) ON p.PositionID=c.PositionID
                                LEFT JOIN dbo.VoteDetails vd ON vd.CandidateID=c.CandidateID
                                LEFT JOIN dbo.Votes v ON v.VoteID=vd.VoteID AND v.ElectionID=@ID
                                WHERE c.ElectionID=@ID
                                GROUP BY p.PositionID, p.PositionName, p.SortOrder, c.CandidateID,
                                    c.CandidateName, c.PartyName, c.IsActive
                            ), Ranked AS
                            (
                                SELECT *, MAX(VoteCount) OVER (PARTITION BY PositionID) AS Highest,
                                    COUNT(*) OVER (PARTITION BY PositionID, VoteCount) AS Tied
                                FROM Counts
                            )
                            INSERT dbo.ElectionArchiveResults
                                (ElectionID, PositionID, PositionName, SortOrder, CandidateID,
                                 CandidateName, PartyName, IsActive, VoteCount, Outcome)
                            SELECT @ID, PositionID, PositionName, SortOrder, CandidateID,
                                CandidateName, PartyName, IsActive, VoteCount,
                                CASE WHEN VoteCount=0 OR VoteCount<Highest THEN ''
                                     WHEN Tied>1 THEN 'Tie' ELSE 'Winner' END
                            FROM Ranked;
                            SELECT 1;";
                        using (SqlCommand cmd = new SqlCommand(sql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@ID", electionId);
                            cmd.Parameters.AddWithValue("@Manual", manualClose);
                            cmd.Parameters.Add("@Admin", SqlDbType.NVarChar, 300).Value =
                                (object)adminName ?? DBNull.Value;
                            bool archived = Convert.ToInt32(cmd.ExecuteScalar()) == 1;
                            tx.Commit();
                            return archived;
                        }
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch (Exception) { }
                        throw;
                    }
                }
            }
        }

        public static void ReconcileExpiredElections()
        {
            if (!AutomaticArchivingEnabled) return;
            if (!IsInstalled()) return;
            DataTable due = DatabaseHelper.GetDataTable(@"SELECT e.ElectionID FROM dbo.Elections e
                WHERE (e.Status='Closed' OR e.EndDateTime<GETDATE())
                AND NOT EXISTS (SELECT 1 FROM dbo.ElectionArchives a WHERE a.ElectionID=e.ElectionID)
                ORDER BY e.ElectionID");
            List<int> electionIds = new List<int>();
            foreach (DataRow row in due.Rows) electionIds.Add((int)row["ElectionID"]);
            bool failed = false;
            foreach (int id in electionIds)
            {
                try { ArchiveElection(id); }
                catch (Exception) { failed = true; } // One bad election must not starve the others.
            }
            if (failed) throw new InvalidOperationException("Some election archives could not be reconciled; retry on the next request.");
        }

        public static DataTable GetAll()
        {
            return DatabaseHelper.GetDataTable(@"SELECT a.*,
                CAST(CASE WHEN e.Status='Closed' AND a.FinalStatus='Closed' THEN 1 ELSE 0 END AS bit) AS CanDelete
                FROM dbo.ElectionArchives a JOIN dbo.Elections e ON e.ElectionID=a.ElectionID WHERE 1=1"
                + ElectionArchiveDeletionService.ExcludeDeleted("a.ElectionID") + " ORDER BY a.ArchivedAtUtc DESC,a.ElectionID DESC");
        }

        public static DataTable GetById(int electionId)
        {
            return DatabaseHelper.GetDataTable("SELECT * FROM dbo.ElectionArchives WHERE ElectionID=@ID"
                + ElectionArchiveDeletionService.ExcludeDeleted("dbo.ElectionArchives.ElectionID"),
                DatabaseHelper.Parameter("@ID", electionId));
        }

        public static DataTable GetParticipation(int electionId, bool voted)
        {
            return DatabaseHelper.GetDataTable(@"SELECT StudentID, FullName, Program, YearLevel
                FROM dbo.ElectionArchiveParticipation WHERE ElectionID=@ID AND HasVoted=@Voted
                {VISIBLE} ORDER BY FullName, StudentID".Replace("{VISIBLE}",
                    ElectionArchiveDeletionService.ExcludeDeleted("dbo.ElectionArchiveParticipation.ElectionID")), DatabaseHelper.Parameter("@ID", electionId),
                DatabaseHelper.Parameter("@Voted", voted));
        }

        public static DataTable GetResults(int electionId)
        {
            return DatabaseHelper.GetDataTable(@"SELECT PositionID, PositionName, SortOrder,
                CandidateID, CandidateName, PartyName, IsActive, VoteCount, Outcome
                FROM dbo.ElectionArchiveResults WHERE ElectionID=@ID
                {VISIBLE} ORDER BY SortOrder, PositionID, VoteCount DESC, CandidateName, CandidateID".Replace("{VISIBLE}",
                    ElectionArchiveDeletionService.ExcludeDeleted("dbo.ElectionArchiveResults.ElectionID")),
                DatabaseHelper.Parameter("@ID", electionId));
        }
    }
}
