using System;
using System.Data;
using System.Data.SqlClient;

namespace STIVotingSystem.Classes
{
    
    public static class CandidateService
    {
        public static bool Insert(Candidate candidate)
        {
            if (!CanEditElection(candidate.ElectionID)) return false;
            const string sql = @"INSERT INTO dbo.Candidates (ElectionID, PositionID, StudentID, CandidateName,
                                    Program, YearLevel, PartyName, Platform, PhotoPath, IsActive, SortOrder)
                                 VALUES (@ElectionID, @PositionID, @StudentID, @CandidateName,
                                    @Program, @YearLevel, @PartyName, @Platform, @PhotoPath, @IsActive, @SortOrder)";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql,
                    DatabaseHelper.Parameter("@ElectionID", candidate.ElectionID),
                    DatabaseHelper.Parameter("@PositionID", candidate.PositionID),
                    DatabaseHelper.Parameter("@StudentID", candidate.StudentID),
                    DatabaseHelper.Parameter("@CandidateName", candidate.CandidateName),
                    DatabaseHelper.Parameter("@Program", candidate.Program),
                    DatabaseHelper.Parameter("@YearLevel", candidate.YearLevel),
                    DatabaseHelper.Parameter("@PartyName", candidate.PartyName),
                    DatabaseHelper.Parameter("@Platform", candidate.Platform),
                    DatabaseHelper.Parameter("@PhotoPath", candidate.PhotoPath),
                    DatabaseHelper.Parameter("@IsActive", candidate.IsActive),
                    DatabaseHelper.Parameter("@SortOrder", candidate.SortOrder));
                return true;
            }
            catch (SqlException)
            {
                return false;
            }
        }

        public static bool Update(Candidate candidate)
        {
            Candidate original = GetById(candidate.CandidateID);
            if (original == null || !CanEditElection(original.ElectionID) || !CanEditElection(candidate.ElectionID))
                return false;
            const string sql = @"UPDATE dbo.Candidates
                                 SET ElectionID = @ElectionID, PositionID = @PositionID, StudentID = @StudentID,
                                     CandidateName = @CandidateName, Program = @Program, YearLevel = @YearLevel,
                                     PartyName = @PartyName, Platform = @Platform, PhotoPath = @PhotoPath,
                                     IsActive = @IsActive, SortOrder = @SortOrder
                                 WHERE CandidateID = @CandidateID";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql,
                    DatabaseHelper.Parameter("@ElectionID", candidate.ElectionID),
                    DatabaseHelper.Parameter("@PositionID", candidate.PositionID),
                    DatabaseHelper.Parameter("@StudentID", candidate.StudentID),
                    DatabaseHelper.Parameter("@CandidateName", candidate.CandidateName),
                    DatabaseHelper.Parameter("@Program", candidate.Program),
                    DatabaseHelper.Parameter("@YearLevel", candidate.YearLevel),
                    DatabaseHelper.Parameter("@PartyName", candidate.PartyName),
                    DatabaseHelper.Parameter("@Platform", candidate.Platform),
                    DatabaseHelper.Parameter("@PhotoPath", candidate.PhotoPath),
                    DatabaseHelper.Parameter("@IsActive", candidate.IsActive),
                    DatabaseHelper.Parameter("@SortOrder", candidate.SortOrder),
                    DatabaseHelper.Parameter("@CandidateID", candidate.CandidateID));
                return true;
            }
            catch (SqlException)
            {
                return false;
            }
        }

        public static bool SetActive(int candidateId, bool isActive)
        {
            Candidate original = GetById(candidateId);
            if (original == null || !CanEditElection(original.ElectionID)) return false;
            const string sql = @"UPDATE dbo.Candidates SET IsActive = @IsActive WHERE CandidateID = @CandidateID";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql,
                    DatabaseHelper.Parameter("@IsActive", isActive),
                    DatabaseHelper.Parameter("@CandidateID", candidateId));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// True when the student already runs for another candidate in the same election.
        /// Pass the candidate being edited in excludeCandidateId to allow re-saving it.
        /// </summary>
        public static bool IsStudentAlreadyCandidate(int electionId, string studentId, int excludeCandidateId)
        {
            if (string.IsNullOrWhiteSpace(studentId))
            {
                return false;
            }
            return DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.Candidates WHERE ElectionID = @ElectionID AND StudentID = @StudentID AND CandidateID <> @CandidateID",
                0,
                DatabaseHelper.Parameter("@ElectionID", electionId),
                DatabaseHelper.Parameter("@StudentID", studentId),
                DatabaseHelper.Parameter("@CandidateID", excludeCandidateId)) > 0;
        }

        public static Candidate GetById(int candidateId)
        {
            const string sql = @"SELECT c.CandidateID, c.ElectionID, c.PositionID, p.PositionName,
                                        c.CandidateName, c.StudentID, c.Program, c.YearLevel,
                                        c.PartyName, c.Platform, c.PhotoPath, c.IsActive, c.SortOrder
                                 FROM dbo.Candidates c
                                 INNER JOIN dbo.Positions p ON p.PositionID = c.PositionID
                                 WHERE c.CandidateID = @CandidateID";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@CandidateID", candidateId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }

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
            }
        }

        public static DataTable GetAdminGrid()
        {
            const string sql = @"SELECT c.CandidateID, c.ElectionID, e.ElectionTitle, p.PositionName,
                                        c.CandidateName, c.PartyName, c.Program, c.YearLevel,
                                        c.StudentID, CASE WHEN c.IsActive = 1 THEN 'Active' ELSE 'Inactive' END AS Status
                                 FROM dbo.Candidates c
                                 INNER JOIN dbo.Elections e ON e.ElectionID = c.ElectionID
                                 INNER JOIN dbo.Positions p ON p.PositionID = c.PositionID
                                 WHERE 1=1 {VISIBLE}
                                 ORDER BY e.ElectionID DESC, p.SortOrder, c.SortOrder";
            return DatabaseHelper.GetDataTable(sql.Replace("{VISIBLE}", ElectionArchiveDeletionService.ExcludeDeleted("e.ElectionID")));
        }

        public static DataTable GetElectionsForDropdown()
        {
            return DatabaseHelper.GetDataTable(
                "SELECT ElectionID, ElectionTitle + ' (' + Status + ')' AS Display FROM dbo.Elections WHERE 1=1"
                + ElectionArchiveDeletionService.ExcludeDeleted("dbo.Elections.ElectionID") + " ORDER BY ElectionID DESC");
        }

        private static bool CanEditElection(int electionId)
        {
            if (!ElectionArchiveService.IsInstalled()) return true;
            // Reconcile first so late edits cannot change the data awaiting a snapshot.
            ElectionArchiveService.ArchiveElection(electionId);
            // Pausing snapshots does not make a finished election editable.
            Election election = ElectionService.GetById(electionId);
            return election != null
                && !string.Equals(election.Status, ElectionService.StatusClosed, StringComparison.OrdinalIgnoreCase)
                && election.EndDateTime >= DateTime.Now
                && !ElectionArchiveService.IsArchived(electionId);
        }

        public static DataTable GetPositionsForDropdown(bool activeOnly)
        {
            string filter = activeOnly ? " WHERE IsActive = 1" : string.Empty;
            return DatabaseHelper.GetDataTable(
                "SELECT PositionID, PositionName FROM dbo.Positions" + filter + " ORDER BY SortOrder, PositionName");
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
