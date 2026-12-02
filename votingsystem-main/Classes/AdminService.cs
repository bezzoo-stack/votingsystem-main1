using System;
using System.Data;
using System.Data.SqlClient;

namespace STIVotingSystem.Classes
{
    
    public static class AdminService
    {
        public static bool Authenticate(string username, string password, out AdminUser admin)
        {
            admin = null;
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                return false;
            }

            AdminUser match = GetByUsername(username);
            if (match == null || !match.IsActive)
            {
                return false;
            }

            if (!PasswordHelper.VerifyPassword(password, match.PasswordHash))
            {
                return false;
            }

            admin = match;
            return true;
        }

        public static AdminUser GetByUsername(string username)
        {
            const string sql = @"SELECT AdminID, Username, PasswordHash, FullName, IsActive
                                 FROM dbo.Admins
                                 WHERE Username = @Username";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@Username", username);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }

                    AdminUser admin = new AdminUser();
                    admin.AdminID = reader.GetInt32(reader.GetOrdinal("AdminID"));
                    admin.Username = reader.GetString(reader.GetOrdinal("Username"));
                    admin.PasswordHash = GetReaderString(reader, "PasswordHash");
                    admin.FullName = GetReaderString(reader, "FullName");
                    admin.IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"));
                    return admin;
                }
            }
        }

        public static int CountVotedForElection(int electionId)
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.Votes WHERE ElectionID = @ElectionID", 0,
                DatabaseHelper.Parameter("@ElectionID", electionId));
        }

        public static int CountDistinctVotersForElection(int electionId)
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(DISTINCT StudentID) FROM dbo.Votes WHERE ElectionID = @ElectionID", 0,
                DatabaseHelper.Parameter("@ElectionID", electionId));
        }

        /// <summary>Read-only participation for one election and one eligible cohort.</summary>
        public static ElectionParticipation GetElectionParticipation(int electionId)
        {
            if (electionId <= 0) return new ElectionParticipation();
            string sql = BuildParticipationSql(ElectionArchiveService.IsInstalled());
            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@ElectionID", electionId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    reader.Read();
                    return new ElectionParticipation
                    {
                        TotalEligible = reader.GetInt32(0),
                        Voted = reader.GetInt32(1),
                        UsesCapturedEligibility = reader.GetBoolean(2)
                    };
                }
            }
        }

        private static string BuildParticipationSql(bool snapshotsInstalled)
        {
            // A non-null cutoff, not a nonempty roster, identifies a captured snapshot.
            // An explicitly captured empty roster must remain empty.
            string eligible = snapshotsInstalled ? @"
                SELECT s.StudentID FROM dbo.ElectionEligibleStudents s
                JOIN dbo.Elections e ON e.ElectionID=s.ElectionID
                WHERE s.ElectionID=@ElectionID AND e.EligibilityCapturedAt IS NOT NULL
                UNION ALL
                SELECT s.StudentID FROM dbo.Students s WHERE s.IsActive=1
                AND EXISTS (SELECT 1 FROM dbo.Elections e WHERE e.ElectionID=@ElectionID
                            AND e.EligibilityCapturedAt IS NULL)" : @"
                SELECT s.StudentID FROM dbo.Students s WHERE s.IsActive=1
                AND EXISTS (SELECT 1 FROM dbo.Elections e WHERE e.ElectionID=@ElectionID)";
            string captured = snapshotsInstalled ? @"CASE WHEN EXISTS
                (SELECT 1 FROM dbo.Elections WHERE ElectionID=@ElectionID
                 AND EligibilityCapturedAt IS NOT NULL) THEN 1 ELSE 0 END" : "0";
            // DISTINCT counts a student once, independently of ballot details/seat count.
            // Joining to the same eligible cohort keeps the numerator/denominator consistent.
            return @"WITH Eligible AS (" + eligible + @")
                SELECT COUNT(*) AS TotalEligible, COUNT(v.StudentID) AS Voted,
                       CAST(" + captured + @" AS bit) AS UsesCapturedEligibility
                FROM Eligible s
                LEFT JOIN (SELECT DISTINCT StudentID FROM dbo.Votes WHERE ElectionID=@ElectionID) v
                    ON v.StudentID=s.StudentID";
        }

        public static int CountTotalStudents()
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>("SELECT COUNT(*) FROM dbo.Students", 0);
        }

        public static int CountTotalCandidates()
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>("SELECT COUNT(*) FROM dbo.Candidates WHERE IsActive = 1", 0);
        }

        public static int CountTotalPositions()
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>("SELECT COUNT(*) FROM dbo.Positions WHERE IsActive = 1", 0);
        }

        private static string GetReaderString(SqlDataReader reader, string column)
        {
            return reader.IsDBNull(reader.GetOrdinal(column))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal(column));
        }
    }

    public class ElectionParticipation
    {
        public int TotalEligible { get; internal set; }
        public int Voted { get; internal set; }
        public bool UsesCapturedEligibility { get; internal set; }
        public int NotYetVoted { get { return TotalEligible - Voted; } }
        public double Percentage { get { return TotalEligible == 0 ? 0 : Voted * 100.0 / TotalEligible; } }
    }
}
