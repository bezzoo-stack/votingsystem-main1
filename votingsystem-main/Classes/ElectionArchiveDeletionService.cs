using System;
using System.Data;
using System.Data.SqlClient;
using System.Web;

namespace STIVotingSystem.Classes
{
    public enum ArchiveDeletionResult
    {
        Deleted = 0,
        AlreadyDeleted = 1,
        NotClosedArchive = 2,
        Unauthorized = 3,
        ReauthenticationRequired = 4,
        NotInstalled = 5
    }

    /// <summary>
    /// Hides archives by appending an audit record. Never changes election,
    /// snapshot, candidate, electorate, vote or ballot rows.
    /// </summary>
    public static class ElectionArchiveDeletionService
    {
        public static bool IsInstalled()
        {
            const string key = "ElectionArchiveDeletions.Installed";
            HttpContext context = HttpContext.Current;
            if (context != null && context.Items[key] != null) return (bool)context.Items[key];
            bool installed = DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT CASE WHEN OBJECT_ID('dbo.ElectionArchiveDeletions','U') IS NOT NULL THEN 1 ELSE 0 END", 0) == 1;
            if (context != null) context.Items[key] = installed;
            return installed;
        }

        // Call only with fixed, source-controlled SQL column names, never request data.
        internal static string ExcludeDeleted(string electionIdColumn)
        {
            return IsInstalled() ? " AND NOT EXISTS (SELECT 1 FROM dbo.ElectionArchiveDeletions deletion WHERE deletion.ElectionID="
                + electionIdColumn + ")" : string.Empty;
        }

        public static bool IsDeleted(int electionId)
        {
            return electionId > 0 && IsInstalled() && DatabaseHelper.ExecuteScalarOrDefault<int>(
                "SELECT COUNT(*) FROM dbo.ElectionArchiveDeletions WHERE ElectionID=@ID", 0,
                DatabaseHelper.Parameter("@ID", electionId)) > 0;
        }

        public static ArchiveDeletionResult SoftDelete(int electionId, HttpContext context)
        {
            if (!SecurityHelper.IsAdminLoggedIn(context)
                || !string.Equals(context.Session[SecurityHelper.AdminLoggedIn] as string, "true", StringComparison.Ordinal))
                return ArchiveDeletionResult.Unauthorized;
            object identity = context.Session[SecurityHelper.AdminID];
            string username = context.Session[SecurityHelper.AdminUsername] as string;
            if (!(identity is int) || (int)identity <= 0 || string.IsNullOrEmpty(username))
                return ArchiveDeletionResult.ReauthenticationRequired;
            if (electionId <= 0) return ArchiveDeletionResult.NotClosedArchive;
            if (!IsInstalled()) return ArchiveDeletionResult.NotInstalled;

            using (SqlConnection conn = DatabaseHelper.CreateConnection())
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable))
                using (SqlCommand cmd = new SqlCommand(@"
                    -- Same first election lock as voting/open/close/archive.
                    DECLARE @Status nvarchar(40), @Username nvarchar(100), @Name nvarchar(300);
                    SELECT @Status=Status FROM dbo.Elections WITH (UPDLOCK,HOLDLOCK) WHERE ElectionID=@ID;
                    IF @Status IS NULL OR @Status<>'Closed' OR NOT EXISTS
                        (SELECT 1 FROM dbo.ElectionArchives WHERE ElectionID=@ID AND FinalStatus='Closed')
                    BEGIN SELECT 2; RETURN; END;

                    -- Never trust a posted name, a display name, or an obsolete/disabled admin session.
                    SELECT @Username=Username,@Name=FullName FROM dbo.Admins WITH (HOLDLOCK)
                        WHERE AdminID=@AdminID AND Username=@SessionUsername AND IsActive=1;
                    IF @Username IS NULL BEGIN SELECT 4; RETURN; END;
                    IF EXISTS (SELECT 1 FROM dbo.ElectionArchiveDeletions WITH (UPDLOCK,HOLDLOCK) WHERE ElectionID=@ID)
                    BEGIN SELECT 1; RETURN; END;

                    INSERT dbo.ElectionArchiveDeletions
                        (ElectionID,DeletedByAdminID,DeletedByUsername,DeletedByName)
                    VALUES (@ID,@AdminID,@Username,@Name);
                    SELECT 0;", conn, tx))
                {
                    cmd.Parameters.Add("@ID", SqlDbType.Int).Value = electionId;
                    cmd.Parameters.Add("@AdminID", SqlDbType.Int).Value = (int)identity;
                    cmd.Parameters.Add("@SessionUsername", SqlDbType.NVarChar, 100).Value = username;
                    ArchiveDeletionResult result = (ArchiveDeletionResult)Convert.ToInt32(cmd.ExecuteScalar());
                    tx.Commit();
                    return result;
                }
            }
        }
    }
}
