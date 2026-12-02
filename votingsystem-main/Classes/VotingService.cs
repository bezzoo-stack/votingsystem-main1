using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Web.Hosting;

namespace STIVotingSystem.Classes
{
    public enum VoteResult
    {
        Success,
        AlreadyVoted,
        ElectionNotOpen,
        InvalidCandidate,
        InvalidCount,
        StudentInactive,
        Error
    }

    /// a delegate defines the signature accepted by the event
    public delegate void VoteSubmittedEventHandler(object sender, EventArgs e);

    public static class VotingService
    {
        private static readonly object ActivityLogLock = new object();

                public static event VoteSubmittedEventHandler VoteSubmitted;

        static VotingService()
        {
            
            VoteSubmitted += RecordVotingActivity;
        }

        public static bool HasVoted(string studentId, int electionId)
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.Votes WHERE StudentID = @StudentID AND ElectionID = @ElectionID", 0,
                DatabaseHelper.Parameter("@StudentID", studentId),
                DatabaseHelper.Parameter("@ElectionID", electionId)) > 0;
        }

        public static Dictionary<string, bool> GetVotingStatusForElection(int electionId)
        {
            // COLLECTIONS AND GENERICS: Dito ginagawa ang voting-status Dictionary.
            // Dictionary ang collection; <string, bool> ang generic types ng key at value.
            // StudentID ang key; true kung voted na sa election, false kung hindi pa.
            // Temporary lookup lang ito para sa display; database pa rin ang permanent storage.
            Dictionary<string, bool> statuses = new Dictionary<string, bool>(StringComparer.Ordinal);
            if (electionId <= 0)
            {
                return statuses;
            }

            // Isang query para makuha ang voting status ng lahat ng registered students.
            // SQL ang nagko-compare ng IDs gamit ang database collation; Students table ang
            // source ng keys para kapareho ng IDs na galing sa StudentService.GetAll().
            const string sql = @"SELECT s.StudentID,
                                        CAST(CASE WHEN EXISTS (
                                            SELECT 1 FROM dbo.Votes v
                                            WHERE v.StudentID = s.StudentID AND v.ElectionID = @ElectionID
                                        ) THEN 1 ELSE 0 END AS bit) AS HasVoted
                                 FROM dbo.Students s";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@ElectionID", electionId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        // Idagdag ang actual database pair: StudentID -> true kung may vote sa election.
                        statuses.Add(reader.GetString(0), reader.GetBoolean(1));
                    }
                }
            }
            return statuses;
        }

        
        public static List<string> ValidateBallot(int electionId, Election election, List<Position> positions,
            Dictionary<int, List<int>> ballot)
        {
            List<string> errors = new List<string>();

            if (election == null || election.ElectionID != electionId)
            {
                errors.Add("No election is currently configured.");
                return errors;
            }

            if (!ElectionService.CanVote(election))
            {
                errors.Add("The election is not open for voting right now.");
                return errors;
            }

            List<Candidate> candidates = ElectionService.GetCandidates(election.ElectionID, true);
            Dictionary<int, Position> byPosition = new Dictionary<int, Position>();
            foreach (Position position in positions) byPosition[position.PositionID] = position;
            if (ballot != null)
            {
                foreach (int positionId in ballot.Keys)
                {
                    if (!byPosition.ContainsKey(positionId))
                        errors.Add("One of the selected positions does not belong to this election.");
                }
            }
            int totalSelections = 0;

            foreach (Position position in positions)
            {
                List<int> selected = new List<int>();
                if (ballot != null && ballot.ContainsKey(position.PositionID))
                {
                    List<int> raw = ballot[position.PositionID];
                    if (raw != null)
                    {
                        foreach (int candidateId in raw)
                        {
                            if (!selected.Contains(candidateId))
                            {
                                selected.Add(candidateId);
                            }
                        }
                    }
                }

                if (selected.Count > position.MaxVotes)
                {
                    errors.Add(String.Format("You selected too many for {0}. Max allowed: {1}.",
                        position.PositionName, position.MaxVotes));
                }
                // Zero selections in a position means skipped, not an invalid ballot.
                totalSelections += selected.Count;

                foreach (int candidateId in selected)
                {
                    bool found = false;
                    foreach (Candidate candidate in candidates)
                    {
                        if (candidate.CandidateID == candidateId
                            && candidate.ElectionID == election.ElectionID
                            && candidate.PositionID == position.PositionID)
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        errors.Add(String.Format("One of the selected candidates for {0} is no longer available.", position.PositionName));
                    }
                }
            }

            if (totalSelections == 0)
                errors.Add("Select at least one candidate across the ballot.");

            return errors;
        }

        /// <summary>Display-only skipped positions. No votes or abstention rows are created.</summary>
        public static List<Position> GetSkippedPositions(List<Position> positions, Dictionary<int, List<int>> ballot)
        {
            List<Position> skipped = new List<Position>();
            foreach (Position position in positions)
            {
                List<int> selected;
                if (ballot == null || !ballot.TryGetValue(position.PositionID, out selected)
                    || selected == null || selected.Count == 0)
                    skipped.Add(position);
            }
            return skipped;
        }

        
        public static void ValidateVoteArguments(string studentId, Dictionary<int, List<int>> ballot)
        {
            if (studentId == null)
            {
                throw new ArgumentNullException("studentId", "A student ID is required.");
            }
            if (ballot == null)
            {
                throw new ArgumentNullException("ballot", "A ballot is required.");
            }
            if (string.IsNullOrWhiteSpace(studentId))
            {
                throw new ArgumentException("A student ID must not be empty or whitespace.", "studentId");
            }

            bool hasSelection = false;
            foreach (List<int> selected in ballot.Values)
            {
                if (selected != null && selected.Count > 0)
                {
                    hasSelection = true;
                    break;
                }
            }
            if (!hasSelection)
            {
                throw new ArgumentException("Select at least one candidate across the ballot.", "ballot");
            }
        }

        public static VoteResult CastVote(string studentId, int electionId, Dictionary<int, List<int>> ballot)
        {
            // Exception Handling: i-check muna ang required arguments bago mag-database.
            try
            {
                ValidateVoteArguments(studentId, ballot);
            }
            // Unahin ang ArgumentNullException dahil subclass ito ng ArgumentException.
            catch (ArgumentNullException)
            {
                return VoteResult.InvalidCandidate;
            }
            catch (ArgumentException ex)
            {
                // Existing safe result pa rin; walang database write o VoteSubmitted event.
                return ex.ParamName == "ballot" ? VoteResult.InvalidCount : VoteResult.InvalidCandidate;
            }

            bool archivesInstalled = ElectionArchiveService.IsInstalled();
            const string studentSql = @"SELECT IsActive FROM dbo.Students WITH (HOLDLOCK) WHERE StudentID = @StudentID";
            const string votedSql = @"SELECT COUNT(*) FROM dbo.Votes WITH (UPDLOCK, HOLDLOCK)
                                      WHERE StudentID = @StudentID AND ElectionID = @ElectionID";
            const string electionSql = @"SELECT Status, StartDateTime, EndDateTime, IsActive
                                         FROM dbo.Elections WITH (HOLDLOCK) WHERE ElectionID = @ElectionID";
            
            const string positionsSql = @"SELECT p.PositionID, p.MaxVotes FROM dbo.Positions p WITH (HOLDLOCK)
                                          WHERE p.IsActive = 1 AND (
                                              EXISTS (SELECT 1 FROM dbo.ElectionPositions ep WITH (HOLDLOCK)
                                                      WHERE ep.ElectionID = @ElectionID AND ep.PositionID = p.PositionID)
                                              OR NOT EXISTS (
                                                  SELECT 1 FROM dbo.ElectionPositions ep WITH (HOLDLOCK)
                                                  INNER JOIN dbo.Positions linked WITH (HOLDLOCK) ON linked.PositionID = ep.PositionID
                                                  WHERE ep.ElectionID = @ElectionID AND linked.IsActive = 1))";
            const string candidateSql = @"SELECT COUNT(*) FROM dbo.Candidates WITH (HOLDLOCK)
                                          WHERE CandidateID = @CandidateID AND ElectionID = @ElectionID
                                            AND PositionID = @PositionID AND IsActive = 1";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            {
                conn.Open();
                SqlTransaction tx = null;
                try
                {
                    tx = conn.BeginTransaction();

                    // Acquire the same first lock as close/archive to serialize the cutoff.
                    // Keep the existing validation, committed event and privacy-safe logging intact.
                    using (SqlCommand cmd = new SqlCommand(@"SELECT ElectionID FROM dbo.Elections
                        WITH (UPDLOCK, HOLDLOCK) WHERE ElectionID=@ElectionID", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@ElectionID", electionId);
                        cmd.ExecuteScalar();
                    }

                    int studentActive;
                    using (SqlCommand cmd = new SqlCommand(studentSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@StudentID", studentId);
                        object value = cmd.ExecuteScalar();
                        if (value == null || value == DBNull.Value)
                        {
                            tx.Rollback();
                            return VoteResult.StudentInactive;
                        }
                        studentActive = Convert.ToInt32(value);
                    }
                    if (studentActive != 1)
                    {
                        tx.Rollback();
                        return VoteResult.StudentInactive;
                    }

                    using (SqlCommand cmd = new SqlCommand(votedSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@StudentID", studentId);
                        cmd.Parameters.AddWithValue("@ElectionID", electionId);
                        int count = Convert.ToInt32(cmd.ExecuteScalar());
                        if (count > 0)
                        {
                            tx.Rollback();
                            return VoteResult.AlreadyVoted;
                        }
                    }

                    string storedStatus;
                    bool electionActive;
                    DateTime start;
                    DateTime end;
                    using (SqlCommand cmd = new SqlCommand(electionSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@ElectionID", electionId);
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                tx.Rollback();
                                return VoteResult.ElectionNotOpen;
                            }
                            storedStatus = reader.GetString(reader.GetOrdinal("Status"));
                            electionActive = reader.GetBoolean(reader.GetOrdinal("IsActive"));
                            start = reader.GetDateTime(reader.GetOrdinal("StartDateTime"));
                            end = reader.GetDateTime(reader.GetOrdinal("EndDateTime"));
                            reader.Close();
                        }
                    }

                    DateTime now = DateTime.Now;
                    if (!electionActive || !string.Equals(storedStatus, ElectionService.StatusOpen, StringComparison.OrdinalIgnoreCase)
                        || now < start || now > end)
                    {
                        tx.Rollback();
                        return VoteResult.ElectionNotOpen;
                    }

                    if (archivesInstalled && !ElectionArchiveService.IsEligible(studentId, electionId, conn, tx))
                    {
                        tx.Rollback();
                        return VoteResult.StudentInactive;
                    }

                    Dictionary<int, int> allowedPositions = new Dictionary<int, int>();
                    using (SqlCommand cmd = new SqlCommand(positionsSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@ElectionID", electionId);
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                allowedPositions.Add(reader.GetInt32(0), reader.GetInt32(1));
                            }
                        }
                    }

                    int selectionCount = 0;
                    foreach (KeyValuePair<int, List<int>> entry in ballot)
                    {
                        List<int> selected = entry.Value ?? new List<int>();
                        int maxVotes;
                        if (!allowedPositions.TryGetValue(entry.Key, out maxVotes))
                        {
                            tx.Rollback();
                            return VoteResult.InvalidCandidate;
                        }
                        List<int> unique = new List<int>();
                        foreach (int candidateId in selected)
                        {
                            if (!unique.Contains(candidateId))
                            {
                                unique.Add(candidateId);
                            }
                        }

                        if (unique.Count > maxVotes)
                        {
                            tx.Rollback();
                            return VoteResult.InvalidCount;
                        }
                        selectionCount += unique.Count;

                        foreach (int candidateId in unique)
                        {
                            int valid;
                            using (SqlCommand cmd = new SqlCommand(candidateSql, conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@CandidateID", candidateId);
                                cmd.Parameters.AddWithValue("@ElectionID", electionId);
                                cmd.Parameters.AddWithValue("@PositionID", entry.Key);
                                valid = Convert.ToInt32(cmd.ExecuteScalar());
                            }
                            if (valid != 1)
                            {
                                tx.Rollback();
                                return VoteResult.InvalidCandidate;
                            }
                        }
                    }

                    if (selectionCount == 0)
                    {
                        tx.Rollback();
                        return VoteResult.InvalidCount;
                    }

                    // Validation may have waited for a database lock across the deadline.
                    // Check again immediately before accepting/persisting the ballot.
                    if (DateTime.Now > end)
                    {
                        tx.Rollback();
                        return VoteResult.ElectionNotOpen;
                    }

                    int voteId;
                    using (SqlCommand cmd = new SqlCommand(
                        "INSERT INTO dbo.Votes (StudentID, ElectionID) VALUES (@StudentID, @ElectionID); SELECT SCOPE_IDENTITY();",
                        conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@StudentID", studentId);
                        cmd.Parameters.AddWithValue("@ElectionID", electionId);
                        voteId = Convert.ToInt32(cmd.ExecuteScalar());
                    }

                    using (SqlCommand cmd = new SqlCommand(
                        "INSERT INTO dbo.VoteDetails (VoteID, PositionID, CandidateID) VALUES (@VoteID, @PositionID, @CandidateID)",
                        conn, tx))
                    {
                        cmd.Parameters.Add("@VoteID", SqlDbType.Int);
                        cmd.Parameters.Add("@PositionID", SqlDbType.Int);
                        cmd.Parameters.Add("@CandidateID", SqlDbType.Int);

                        foreach (KeyValuePair<int, List<int>> entry in ballot)
                        {
                            // Omitted, empty or null selections are skips, not persisted choices.
                            if (entry.Value == null) continue;
                            List<int> unique = new List<int>();
                            foreach (int candidateId in entry.Value)
                            {
                                if (!unique.Contains(candidateId))
                                {
                                    unique.Add(candidateId);
                                }
                            }
                            foreach (int candidateId in unique)
                            {
                                cmd.Parameters["@VoteID"].Value = voteId;
                                cmd.Parameters["@PositionID"].Value = entry.Key;
                                cmd.Parameters["@CandidateID"].Value = candidateId;
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }

                    tx.Commit();
                }
                catch (SqlException ex)
                {
                    if (tx != null)
                    {
                        try { tx.Rollback(); } catch (Exception) { }
                    }
                    if (ex.Number == 2601 || ex.Number == 2627)
                    {
                        return VoteResult.AlreadyVoted;
                    }
                    return VoteResult.Error;
                }
                catch (Exception)
                {
                    if (tx != null)
                    {
                        try { tx.Rollback(); } catch (Exception) { }
                    }
                    return VoteResult.Error;
                }
            }

            // Only a committed transaction can reach here. Notify subscribers
            // after closing the connection, outside the database failure handlers.
            OnVoteSubmitted();
            return VoteResult.Success;
        }

        private static void OnVoteSubmitted()
        {
            VoteSubmittedEventHandler subscribers = VoteSubmitted;
            if (subscribers == null)
            {
                return;
            }

            foreach (VoteSubmittedEventHandler subscriber in subscribers.GetInvocationList())
            {
                try
                {
                    subscriber(null, EventArgs.Empty);
                }
                catch (Exception)
                {
                    
                    try
                    {
                        System.Diagnostics.Trace.TraceWarning("A VoteSubmitted subscriber failed after commit. The saved ballot is unaffected.");
                    }
                    catch (Exception) {  }
                }
            }
        }

        private static void RecordVotingActivity(object sender, EventArgs e)
        {
            string directory = HostingEnvironment.MapPath("~/App_Data")
                ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data");

            // Date only: no precise time, student/election/vote IDs, session/IP,
            // candidate selections, or ballot contents that could identify a vote.
            string entry = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                + " UTC | VoteSubmitted | A ballot was saved successfully." + Environment.NewLine;
            lock (ActivityLogLock)
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, "VotingActivity.log"), entry);
            }
        }

        
        public static List<ReviewItem> GetReviewItems(int electionId, Dictionary<int, List<int>> ballot)
        {
            List<ReviewItem> items = new List<ReviewItem>();
            if (ballot == null || ballot.Count == 0)
            {
                return items;
            }

            List<Candidate> candidates = ElectionService.GetCandidates(electionId, true);
            List<Position> positions = ElectionService.GetElectionPositions(electionId);

            Dictionary<int, Candidate> byId = new Dictionary<int, Candidate>();
            foreach (Candidate candidate in candidates)
            {
                if (!byId.ContainsKey(candidate.CandidateID))
                {
                    byId[candidate.CandidateID] = candidate;
                }
            }

            Dictionary<int, Position> positionById = new Dictionary<int, Position>();
            foreach (Position position in positions)
            {
                if (!positionById.ContainsKey(position.PositionID))
                {
                    positionById[position.PositionID] = position;
                }
            }

            foreach (KeyValuePair<int, List<int>> entry in ballot)
            {
                Position position;
                if (!positionById.TryGetValue(entry.Key, out position)) continue;
                string positionName = position.PositionName;
                int maxVotes = position.MaxVotes;

                if (entry.Value != null)
                {
                    HashSet<int> seen = new HashSet<int>();
                    foreach (int candidateId in entry.Value)
                    {
                        Candidate candidate;
                        if (!seen.Add(candidateId) || !byId.TryGetValue(candidateId, out candidate)
                            || candidate.ElectionID != electionId || candidate.PositionID != entry.Key)
                        {
                            continue;
                        }
                        ReviewItem item = new ReviewItem();
                        item.PositionID = entry.Key;
                        item.MaxVotes = maxVotes;
                        item.CandidateID = candidateId;
                        item.CandidateName = candidate.CandidateName;
                        item.PartyName = candidate.PartyName;
                        item.PositionName = positionName;
                        items.Add(item);
                    }
                }
            }
            return items;
        }
    }
}
