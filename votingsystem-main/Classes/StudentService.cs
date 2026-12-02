using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace STIVotingSystem.Classes
{
    public enum DeleteStudentResult
    {
        Success,
        NotFound,
        HasVotingRecords,
        HasRelatedRecords,
        Error
    }

    public static class StudentService
    {
        public static bool Authenticate(string studentId, string password, out Student student)
        {
            student = GetById(studentId);
            if (student == null)
            {
                return false;
            }

            // Credentials are verified here; the IsActive check is enforced by the
            // caller so it can show a dedicated "account not activated" message.
            return PasswordHelper.VerifyPassword(password, student.PasswordHash);
        }

        public static Student GetById(string studentId)
        {
            const string sql = @"SELECT StudentID, FullName, PasswordHash, Program, YearLevel, Email, IsActive
                                 FROM dbo.Students
                                 WHERE StudentID = @StudentID";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@StudentID", studentId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }
                    return ReadStudent(reader);
                }
            }
        }

        public static List<Student> GetAll()
        {
            List<Student> list = new List<Student>();
            const string sql = @"SELECT StudentID, FullName, PasswordHash, Program, YearLevel, Email, IsActive
                                 FROM dbo.Students
                                 ORDER BY FullName";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadStudent(reader));
                    }
                }
            }
            return list;
        }

        public static int CountAll()
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>("SELECT COUNT(*) FROM dbo.Students", 0);
        }

        public static int CountActive()
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.Students WHERE IsActive = 1", 0);
        }

        public static bool Insert(Student student, string plainPassword)
        {
            if (student == null || string.IsNullOrWhiteSpace(student.StudentID)
                || string.IsNullOrWhiteSpace(student.FullName) || string.IsNullOrWhiteSpace(plainPassword))
            {
                return false;
            }

            const string sql = @"INSERT INTO dbo.Students (StudentID, FullName, PasswordHash, Program, YearLevel, Email, IsActive)
                                 VALUES (@StudentID, @FullName, @PasswordHash, @Program, @YearLevel, @Email, @IsActive)";

            try
            {
                // A deleted cutoff identity must not be reassigned to a different person.
                // The roster deliberately has no FK to today's registry, so history survives deletion.
                if (ElectionArchiveService.IsInstalled() && DatabaseHelper.ExecuteScalarOrDefault<int>(
                    "SELECT COUNT(*) FROM dbo.ElectionEligibleStudents WHERE StudentID=@StudentID", 0,
                    DatabaseHelper.Parameter("@StudentID", student.StudentID)) > 0)
                    return false;

                DatabaseHelper.ExecuteNonQuery(sql,
                    DatabaseHelper.Parameter("@StudentID", student.StudentID),
                    DatabaseHelper.Parameter("@FullName", student.FullName),
                    DatabaseHelper.Parameter("@PasswordHash", PasswordHelper.HashPassword(plainPassword)),
                    DatabaseHelper.Parameter("@Program", student.Program),
                    DatabaseHelper.Parameter("@YearLevel", student.YearLevel),
                    DatabaseHelper.Parameter("@Email", student.Email),
                    DatabaseHelper.Parameter("@IsActive", student.IsActive));
                return true;
            }
            catch (SqlException)
            {
                return false;
            }
        }

        public static bool Update(Student student, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(student.StudentID))
            {
                return false;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(newPassword))
                {
                    const string sql = @"UPDATE dbo.Students
                                         SET FullName = @FullName, Program = @Program, YearLevel = @YearLevel,
                                             Email = @Email, IsActive = @IsActive
                                         WHERE StudentID = @StudentID";
                    DatabaseHelper.ExecuteNonQuery(sql,
                        DatabaseHelper.Parameter("@FullName", student.FullName),
                        DatabaseHelper.Parameter("@Program", student.Program),
                        DatabaseHelper.Parameter("@YearLevel", student.YearLevel),
                        DatabaseHelper.Parameter("@Email", student.Email),
                        DatabaseHelper.Parameter("@IsActive", student.IsActive),
                        DatabaseHelper.Parameter("@StudentID", student.StudentID));
                }
                else
                {
                    const string sql = @"UPDATE dbo.Students
                                         SET FullName = @FullName, PasswordHash = @PasswordHash,
                                             Program = @Program, YearLevel = @YearLevel,
                                             Email = @Email, IsActive = @IsActive
                                         WHERE StudentID = @StudentID";
                    DatabaseHelper.ExecuteNonQuery(sql,
                        DatabaseHelper.Parameter("@FullName", student.FullName),
                        DatabaseHelper.Parameter("@PasswordHash", PasswordHelper.HashPassword(newPassword)),
                        DatabaseHelper.Parameter("@Program", student.Program),
                        DatabaseHelper.Parameter("@YearLevel", student.YearLevel),
                        DatabaseHelper.Parameter("@Email", student.Email),
                        DatabaseHelper.Parameter("@IsActive", student.IsActive),
                        DatabaseHelper.Parameter("@StudentID", student.StudentID));
                }
                return true;
            }
            catch (SqlException)
            {
                return false;
            }
        }

        public static bool Exists(string studentId)
        {
            return DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.Students WHERE StudentID = @StudentID", 0,
                DatabaseHelper.Parameter("@StudentID", studentId)) > 0;
        }

                public static DeleteStudentResult Delete(string studentId)
        {
            if (string.IsNullOrWhiteSpace(studentId))
            {
                return DeleteStudentResult.NotFound;
            }

            const string votesSql = @"SELECT COUNT(*) FROM dbo.Votes WHERE StudentID = @StudentID";
            const string candidateSql = @"SELECT COUNT(*) FROM dbo.Candidates WHERE StudentID = @StudentID";
            // Compatibility only: existing databases retain this unused table.
            // Login and voting do not read or write it; newer databases may omit it.
            const string deleteLegacyRecordsSql = @"IF OBJECT_ID(N'dbo.OTPRecords', N'U') IS NOT NULL
                                                    DELETE FROM dbo.OTPRecords WHERE StudentID = @StudentID";
            const string deleteStudentSql = @"DELETE FROM dbo.Students WHERE StudentID = @StudentID";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            {
                conn.Open();
                SqlTransaction tx = null;
                try
                {
                    tx = conn.BeginTransaction();

                    int voteCount;
                    using (SqlCommand cmd = new SqlCommand(votesSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@StudentID", studentId);
                        voteCount = Convert.ToInt32(cmd.ExecuteScalar());
                    }
                    if (voteCount > 0)
                    {
                        tx.Rollback();
                        return DeleteStudentResult.HasVotingRecords;
                    }

                    int candidateCount;
                    using (SqlCommand cmd = new SqlCommand(candidateSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@StudentID", studentId);
                        candidateCount = Convert.ToInt32(cmd.ExecuteScalar());
                    }
                    if (candidateCount > 0)
                    {
                        tx.Rollback();
                        return DeleteStudentResult.HasRelatedRecords;
                    }

                    using (SqlCommand cmd = new SqlCommand(deleteLegacyRecordsSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@StudentID", studentId);
                        cmd.ExecuteNonQuery();
                    }

                    int affected;
                    using (SqlCommand cmd = new SqlCommand(deleteStudentSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@StudentID", studentId);
                        affected = cmd.ExecuteNonQuery();
                    }

                    if (affected == 0)
                    {
                        tx.Rollback();
                        return DeleteStudentResult.NotFound;
                    }

                    tx.Commit();
                    return DeleteStudentResult.Success;
                }
                catch (SqlException ex)
                {
                    if (tx != null)
                    {
                        try { tx.Rollback(); } catch (Exception) { }
                    }
                    // 547 = foreign key violation: an unexpected dependent row still exists.
                    if (ex.Number == 547)
                    {
                        return DeleteStudentResult.HasRelatedRecords;
                    }
                    return DeleteStudentResult.Error;
                }
                catch (Exception)
                {
                    if (tx != null)
                    {
                        try { tx.Rollback(); } catch (Exception) { }
                    }
                    return DeleteStudentResult.Error;
                }
            }
        }

        public static List<Student> GetAvailableForCandidacy(int electionId)
        {
            List<Student> list = new List<Student>();
            const string sql = @"SELECT s.StudentID, s.FullName, s.PasswordHash, s.Program, s.YearLevel, s.Email, s.IsActive
                                 FROM dbo.Students s
                                 WHERE s.IsActive = 1
                                   AND NOT EXISTS (
                                        SELECT 1 FROM dbo.Candidates c
                                        WHERE c.StudentID = s.StudentID AND c.ElectionID = @ElectionID)
                                 ORDER BY s.FullName";

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@ElectionID", electionId);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadStudent(reader));
                    }
                }
            }
            return list;
        }

        private static Student ReadStudent(SqlDataReader reader)
        {
            Student student = new Student();
            student.StudentID = GetReaderString(reader, "StudentID");
            student.FullName = GetReaderString(reader, "FullName");
            student.PasswordHash = GetReaderString(reader, "PasswordHash");
            student.Program = GetReaderStringOrNull(reader, "Program");
            student.YearLevel = GetReaderStringOrNull(reader, "YearLevel");
            student.Email = GetReaderStringOrNull(reader, "Email");
            student.IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"));
            return student;
        }

        private static string GetReaderString(SqlDataReader reader, string column)
        {
            return reader.IsDBNull(reader.GetOrdinal(column))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal(column));
        }

        private static string GetReaderStringOrNull(SqlDataReader reader, string column)
        {
            return reader.IsDBNull(reader.GetOrdinal(column))
                ? null
                : reader.GetString(reader.GetOrdinal(column));
        }
    }
}
