using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace STIVotingSystem.Classes
{
   
    public static class ElectionService
    {
        public const string StatusDraft = "Draft";
        public const string StatusUpcoming = "Upcoming";
        public const string StatusOpen = "Open";
        public const string StatusClosed = "Closed";

        public static List<Election> GetAll()
        {
            List<Election> list = new List<Election>();
            const string sql = @"SELECT ElectionID, ElectionTitle, StartDateTime, EndDateTime,
                                        Status, ResultReleaseRule, IsActive
                                 FROM dbo.Elections WHERE 1=1 {VISIBLE}
                                 ORDER BY ElectionID DESC";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql.Replace("{VISIBLE}", ElectionArchiveDeletionService.ExcludeDeleted("dbo.Elections.ElectionID")), conn))
            {
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadElection(reader));
                    }
                }
            }
            return list;
        }

        public static Election GetById(int electionId)
        {
            if (ElectionArchiveDeletionService.IsDeleted(electionId)) return null;
            const string sql = @"SELECT ElectionID, ElectionTitle, StartDateTime, EndDateTime,
                                        Status, ResultReleaseRule, IsActive
                                 FROM dbo.Elections
                                 WHERE ElectionID = @ElectionID";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@ElectionID", electionId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }
                    return ReadElection(reader);
                }
            }
        }

        /// <summary>
        /// Returns the election students should vote in: an open election inside its
        /// configured voting window if one exists, otherwise the most recent active election.
        /// </summary>
        public static Election GetVotingElection()
        {
            const string openSql = @"SELECT TOP 1 ElectionID, ElectionTitle, StartDateTime, EndDateTime,
                                            Status, ResultReleaseRule, IsActive
                                     FROM dbo.Elections
                                     WHERE IsActive = 1
                                       AND Status = @Status
                                       AND StartDateTime <= GETDATE()
                                        AND EndDateTime >= GETDATE() {VISIBLE}
                                     ORDER BY ElectionID DESC";
            const string latestSql = @"SELECT TOP 1 ElectionID, ElectionTitle, StartDateTime, EndDateTime,
                                              Status, ResultReleaseRule, IsActive
                                       FROM dbo.Elections
                                        WHERE IsActive = 1 {VISIBLE}
                                       ORDER BY ElectionID DESC";

            string visible = ElectionArchiveDeletionService.ExcludeDeleted("dbo.Elections.ElectionID");
            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            {
                conn.Open();
                using (SqlCommand cmd = new SqlCommand(openSql.Replace("{VISIBLE}", visible), conn))
                {
                    cmd.Parameters.AddWithValue("@Status", StatusOpen);
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            Election open = ReadElection(reader);
                            reader.Close();
                            return open;
                        }
                        reader.Close();
                    }
                }
                using (SqlCommand cmd = new SqlCommand(latestSql.Replace("{VISIBLE}", visible), conn))
                {
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return ReadElection(reader);
                        }
                    }
                }
            }
            return null;
        }

        public static Election GetLatest()
        {
            return GetVotingElection();
        }

        /// <summary>
        /// Official closure wins; otherwise apply the voting window automatically.
        /// Voting is blocked outside the configured period even before reconciliation.
        /// </summary>
        public static string EffectiveStatus(Election election)
        {
            if (election == null)
            {
                return StatusDraft;
            }

            // An official manual close wins even when the scheduled start is in the future.
            if (string.Equals(election.Status, StatusClosed, StringComparison.OrdinalIgnoreCase))
                return StatusClosed;

            DateTime now = DateTime.Now;
            if (now < election.StartDateTime)
            {
                return StatusUpcoming;
            }
            if (now > election.EndDateTime)
            {
                return StatusClosed;
            }
            return election.Status;
        }

        public static bool CanVote(Election election)
        {
            return election != null
                && election.IsActive
                && string.Equals(election.Status, StatusOpen, StringComparison.OrdinalIgnoreCase)
                && string.Equals(EffectiveStatus(election), StatusOpen, StringComparison.OrdinalIgnoreCase);
        }

        public static List<Position> GetElectionPositions(int electionId)
        {
            const string linkedSql = @"SELECT p.PositionID, p.PositionName, p.MaxVotes, p.SortOrder, p.IsActive
                                       FROM dbo.ElectionPositions ep
                                       INNER JOIN dbo.Positions p ON p.PositionID = ep.PositionID
                                       WHERE ep.ElectionID = @ElectionID AND p.IsActive = 1
                                       ORDER BY p.SortOrder, p.PositionName";
            const string fallbackSql = @"SELECT PositionID, PositionName, MaxVotes, SortOrder, IsActive
                                         FROM dbo.Positions
                                         WHERE IsActive = 1
                                         ORDER BY SortOrder, PositionName";

            List<Position> positions = new List<Position>();
            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(linkedSql, conn))
            {
                cmd.Parameters.AddWithValue("@ElectionID", electionId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        positions.Add(ReadPosition(reader));
                    }
                }
            }

            if (positions.Count > 0)
            {
                return positions;
            }

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(fallbackSql, conn))
            {
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        positions.Add(ReadPosition(reader));
                    }
                }
            }
            return positions;
        }

        public static List<Candidate> GetCandidates(int electionId, bool activeOnly)
        {
            List<Candidate> list = new List<Candidate>();
            const string sql = @"SELECT c.CandidateID, c.ElectionID, c.PositionID, p.PositionName,
                                        c.CandidateName, c.StudentID, c.Program, c.YearLevel,
                                        c.PartyName, c.Platform, c.PhotoPath, c.IsActive, c.SortOrder
                                 FROM dbo.Candidates c
                                 INNER JOIN dbo.Positions p ON p.PositionID = c.PositionID
                                 WHERE c.ElectionID = @ElectionID {ACTIVE}
                                 ORDER BY p.SortOrder, p.PositionName, c.SortOrder, c.CandidateName";

            string activeFilter = activeOnly ? "AND c.IsActive = 1" : string.Empty;
            string sqlWithFilter = sql.Replace("{ACTIVE}", activeFilter);

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sqlWithFilter, conn))
            {
                cmd.Parameters.AddWithValue("@ElectionID", electionId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadCandidate(reader));
                    }
                }
            }
            return list;
        }

        /// <summary>Aggregated results per position per candidate. Ballots are not exposed at this level.</summary>
        public static DataTable GetResults(int electionId)
        {
            if (ElectionArchiveService.IsArchived(electionId))
                return ElectionArchiveService.GetResults(electionId);

            const string sql = @"SELECT p.PositionID, p.PositionName, p.SortOrder,
                                        c.CandidateID, c.CandidateName, c.PartyName, c.IsActive,
                                        COUNT(CASE WHEN v.VoteID IS NOT NULL THEN 1 END) AS VoteCount
                                 FROM dbo.Positions p
                                 INNER JOIN dbo.Candidates c
                                     ON c.PositionID = p.PositionID AND c.ElectionID = @ElectionID
                                 LEFT JOIN dbo.VoteDetails vd ON vd.CandidateID = c.CandidateID
                                 LEFT JOIN dbo.Votes v ON v.VoteID = vd.VoteID AND v.ElectionID = @ElectionID
                                 WHERE p.IsActive = 1
                                 GROUP BY p.PositionID, p.PositionName, p.SortOrder,
                                          c.CandidateID, c.CandidateName, c.PartyName, c.IsActive
                                 ORDER BY p.SortOrder, p.PositionName, VoteCount DESC";

            return DatabaseHelper.GetDataTable(sql, DatabaseHelper.Parameter("@ElectionID", electionId));
        }

        public static int CreateElection(Election election)
        {
            bool archivesInstalled = ElectionArchiveService.IsInstalled();
            const string sql = @"INSERT INTO dbo.Elections (ElectionTitle, StartDateTime, EndDateTime, Status, ResultReleaseRule)
                                 VALUES (@Title, @Start, @End, @Status, @Rule);
                                 SELECT SCOPE_IDENTITY();";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    int electionId;
                    using (SqlCommand cmd = new SqlCommand(sql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@Title", election.ElectionTitle);
                        cmd.Parameters.AddWithValue("@Start", election.StartDateTime);
                        cmd.Parameters.AddWithValue("@End", election.EndDateTime);
                        cmd.Parameters.AddWithValue("@Status", election.Status);
                        cmd.Parameters.AddWithValue("@Rule", election.ResultReleaseRule);
                        object value = cmd.ExecuteScalar();
                        electionId = Convert.ToInt32(value);
                    }

                    const string linkSql = @"INSERT INTO dbo.ElectionPositions (ElectionID, PositionID)
                                             SELECT @ElectionID, PositionID FROM dbo.Positions WHERE IsActive = 1";
                    using (SqlCommand cmd = new SqlCommand(linkSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@ElectionID", electionId);
                        cmd.ExecuteNonQuery();
                    }

                    if (archivesInstalled && string.Equals(election.Status, StatusOpen, StringComparison.OrdinalIgnoreCase))
                        ElectionArchiveService.CaptureEligibility(electionId, conn, tx);

                    tx.Commit();
                    return electionId;
                }
            }
        }

        public static bool UpdateElection(Election election)
        {
            if (ElectionArchiveService.IsInstalled())
            {
                // Do not extend/relabel a finished election before reconciliation catches up.
                ElectionArchiveService.ArchiveElection(election.ElectionID);
                if (ElectionArchiveService.IsArchived(election.ElectionID)) return false;
            }
            const string sql = @"UPDATE dbo.Elections
                                 SET ElectionTitle = @Title, StartDateTime = @Start, EndDateTime = @End,
                                     ResultReleaseRule = @Rule
                                  WHERE ElectionID = @ElectionID AND Status <> 'Closed'
                                    AND EndDateTime >= GETDATE()";
            try
            {
                return DatabaseHelper.ExecuteNonQuery(sql,
                    DatabaseHelper.Parameter("@Title", election.ElectionTitle),
                    DatabaseHelper.Parameter("@Start", election.StartDateTime),
                    DatabaseHelper.Parameter("@End", election.EndDateTime),
                    DatabaseHelper.Parameter("@Rule", election.ResultReleaseRule),
                    DatabaseHelper.Parameter("@ElectionID", election.ElectionID)) > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool SetStatus(int electionId, string status)
        {
            if (status != StatusDraft && status != StatusUpcoming && status != StatusOpen && status != StatusClosed)
                return false;
            if (ElectionArchiveService.IsInstalled())
            {
                try
                {
                    if (status == StatusClosed)
                        return ElectionArchiveService.CloseAndArchive(electionId,
                            System.Web.HttpContext.Current == null ? null :
                            SecurityHelper.CurrentAdminName(System.Web.HttpContext.Current));
                    ElectionArchiveService.ArchiveElection(electionId);
                    using (SqlConnection conn = DatabaseHelper.CreateConnection())
                    {
                        conn.Open();
                        using (SqlTransaction tx = conn.BeginTransaction())
                        {
                            string originalStatus;
                            using (SqlCommand cmd = new SqlCommand(@"SELECT Status FROM dbo.Elections
                                WITH (UPDLOCK, HOLDLOCK) WHERE ElectionID=@ID AND Status<>'Closed'
                                AND EndDateTime>=GETDATE() AND NOT EXISTS
                                    (SELECT 1 FROM dbo.ElectionArchives WHERE ElectionID=@ID)", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@ID", electionId);
                                originalStatus = cmd.ExecuteScalar() as string;
                            }
                            if (originalStatus == null) return false;
                            // First Open is a real cutoff, not reversible publication. In particular,
                            // never demote/reopen legacy Open rows to fabricate a historical roster.
                            if (originalStatus == StatusOpen && status != StatusOpen) return false;
                            // Never invent a cutoff for legacy elections already published Open.
                            if (status == StatusOpen && (originalStatus == StatusDraft || originalStatus == StatusUpcoming))
                                ElectionArchiveService.CaptureEligibility(electionId, conn, tx);
                            using (SqlCommand cmd = new SqlCommand(
                                "UPDATE dbo.Elections SET Status=@Status WHERE ElectionID=@ID", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@ID", electionId);
                                cmd.Parameters.AddWithValue("@Status", status);
                                cmd.ExecuteNonQuery();
                            }
                            tx.Commit();
                            return true;
                        }
                    }
                }
                catch (Exception) { return false; }
            }
            const string sql = @"UPDATE dbo.Elections SET Status = @Status WHERE ElectionID = @ElectionID";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql,
                    DatabaseHelper.Parameter("@Status", status),
                    DatabaseHelper.Parameter("@ElectionID", electionId));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ----------------------------- Positions --------------------------------

        public static List<Position> GetAllPositions()
        {
            List<Position> list = new List<Position>();
            const string sql = @"SELECT PositionID, PositionName, MaxVotes, SortOrder, IsActive
                                 FROM dbo.Positions
                                 ORDER BY SortOrder, PositionName";
            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadPosition(reader));
                    }
                }
            }
            return list;
        }

        public static Position GetPositionById(int positionId)
        {
            const string sql = @"SELECT PositionID, PositionName, MaxVotes, SortOrder, IsActive
                                 FROM dbo.Positions
                                 WHERE PositionID = @PositionID";
            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@PositionID", positionId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }
                    return ReadPosition(reader);
                }
            }
        }

        public static int CreatePosition(Position position)
        {
            const string sql = @"INSERT INTO dbo.Positions (PositionName, MaxVotes, SortOrder, IsActive)
                                 VALUES (@Name, @MaxVotes, @SortOrder, @IsActive);
                                 SELECT SCOPE_IDENTITY();";
            object value = DatabaseHelper.ExecuteScalar(sql,
                DatabaseHelper.Parameter("@Name", position.PositionName),
                DatabaseHelper.Parameter("@MaxVotes", position.MaxVotes),
                DatabaseHelper.Parameter("@SortOrder", position.SortOrder),
                DatabaseHelper.Parameter("@IsActive", position.IsActive));
            return Convert.ToInt32(value);
        }

        public static bool UpdatePosition(Position position)
        {
            const string sql = @"UPDATE dbo.Positions
                                 SET PositionName = @Name, MaxVotes = @MaxVotes, SortOrder = @SortOrder, IsActive = @IsActive
                                 WHERE PositionID = @PositionID";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql,
                    DatabaseHelper.Parameter("@Name", position.PositionName),
                    DatabaseHelper.Parameter("@MaxVotes", position.MaxVotes),
                    DatabaseHelper.Parameter("@SortOrder", position.SortOrder),
                    DatabaseHelper.Parameter("@IsActive", position.IsActive),
                    DatabaseHelper.Parameter("@PositionID", position.PositionID));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool PositionHasCandidates(int positionId)
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.Candidates WHERE PositionID = @PositionID", 0,
                DatabaseHelper.Parameter("@PositionID", positionId)) > 0;
        }

        // ----------------------------- Readers --------------------------------

        private static Election ReadElection(SqlDataReader reader)
        {
            Election election = new Election();
            election.ElectionID = reader.GetInt32(reader.GetOrdinal("ElectionID"));
            election.ElectionTitle = GetString(reader, "ElectionTitle");
            election.StartDateTime = reader.GetDateTime(reader.GetOrdinal("StartDateTime"));
            election.EndDateTime = reader.GetDateTime(reader.GetOrdinal("EndDateTime"));
            election.Status = GetString(reader, "Status");
            election.ResultReleaseRule = GetString(reader, "ResultReleaseRule");
            election.IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"));
            return election;
        }

        private static Position ReadPosition(SqlDataReader reader)
        {
            Position position = new Position();
            position.PositionID = reader.GetInt32(reader.GetOrdinal("PositionID"));
            position.PositionName = GetString(reader, "PositionName");
            position.MaxVotes = reader.GetInt32(reader.GetOrdinal("MaxVotes"));
            position.SortOrder = reader.GetInt32(reader.GetOrdinal("SortOrder"));
            position.IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"));
            return position;
        }

        private static Candidate ReadCandidate(SqlDataReader reader)
        {
            Candidate candidate = new Candidate();
            candidate.CandidateID = reader.GetInt32(reader.GetOrdinal("CandidateID"));
            candidate.ElectionID = reader.GetInt32(reader.GetOrdinal("ElectionID"));
            candidate.PositionID = reader.GetInt32(reader.GetOrdinal("PositionID"));
            candidate.PositionName = GetString(reader, "PositionName");
            candidate.CandidateName = GetString(reader, "CandidateName");
            candidate.StudentID = GetStringOrNull(reader, "StudentID");
            candidate.Program = GetStringOrNull(reader, "Program");
            candidate.YearLevel = GetStringOrNull(reader, "YearLevel");
            candidate.PartyName = GetStringOrNull(reader, "PartyName");
            candidate.Platform = GetStringOrNull(reader, "Platform");
            candidate.PhotoPath = GetStringOrNull(reader, "PhotoPath");
            candidate.IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"));
            candidate.SortOrder = reader.GetInt32(reader.GetOrdinal("SortOrder"));
            return candidate;
        }

        private static string GetString(SqlDataReader reader, string column)
        {
            return reader.IsDBNull(reader.GetOrdinal(column))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal(column));
        }

        private static string GetStringOrNull(SqlDataReader reader, string column)
        {
            return reader.IsDBNull(reader.GetOrdinal(column))
                ? null
                : reader.GetString(reader.GetOrdinal(column));
        }
    }
}
