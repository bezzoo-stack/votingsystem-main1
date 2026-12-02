// SELECT-only verification of the actual database and Manage Positions binding.
// Compile outside the site and use a copy of Web.config as the executable config.
using System;
using System.Data;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

internal static class ManagePositionsReadOnlyTests
{
    private static int checks;
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Check(bool value, string label)
    {
        if (!value) throw new Exception("FAIL: " + label);
        checks++;
        Console.WriteLine("PASS: " + label);
    }

    private static int Scalar(string sql, int electionId)
    {
        return Convert.ToInt32(DatabaseHelper.ExecuteScalar(sql, DatabaseHelper.Parameter("@ID", electionId)));
    }

    private static string Hash(DataTable table)
    {
        table.TableName = "Verification";
        table.Locale = CultureInfo.InvariantCulture;
        using (StringWriter writer = new StringWriter(CultureInfo.InvariantCulture))
        using (SHA256 sha = SHA256.Create())
        {
            table.WriteXml(writer, XmlWriteMode.WriteSchema, false);
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(writer.ToString())));
        }
    }

    private static string Fingerprint()
    {
        StringBuilder result = new StringBuilder();
        DataTable tables = DatabaseHelper.GetDataTable("SELECT name FROM sys.tables WHERE schema_id=SCHEMA_ID('dbo') AND is_ms_shipped=0 ORDER BY name");
        foreach (DataRow row in tables.Rows)
        {
            string name = Convert.ToString(row["name"]);
            DataTable keys = DatabaseHelper.GetDataTable(@"SELECT c.name FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
                JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
                WHERE i.is_primary_key=1 AND i.object_id=OBJECT_ID(@Name) ORDER BY ic.key_ordinal",
                DatabaseHelper.Parameter("@Name", "dbo." + name));
            StringBuilder order = new StringBuilder();
            foreach (DataRow key in keys.Rows)
            {
                if (order.Length > 0) order.Append(',');
                order.Append('[').Append(Convert.ToString(key["name"]).Replace("]", "]]" )).Append(']');
            }
            if (order.Length == 0) throw new Exception("Cannot fingerprint a table without a primary key.");
            DataTable contents = DatabaseHelper.GetDataTable("SELECT * FROM dbo.[" + name.Replace("]", "]]") + "] ORDER BY " + order);
            result.Append(name).Append(':').Append(Hash(contents)).Append('\n');
        }
        result.Append(Hash(DatabaseHelper.GetDataTable(@"SELECT s.name AS SchemaName,o.name AS ObjectName,
            o.type_desc,o.modify_date,m.definition FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
            LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id WHERE o.is_ms_shipped=0
            ORDER BY s.name,o.name,o.type_desc")));
        return result.ToString();
    }

    private static object Value(object page, string name)
    {
        return page.GetType().GetProperty(name, InstanceMembers).GetValue(page, null);
    }

    private static int Main()
    {
        string before = null;
        int exitCode = 0;
        try
        {
            before = Fingerprint();
            STIVotingSystem.Admin.ManagePositions page = new STIVotingSystem.Admin.ManagePositions();
            Repeater repeater = new Repeater();
            page.GetType().GetField("rptPositions", InstanceMembers).SetValue(page, repeater);
            page.GetType().GetMethod("BindPositions", InstanceMembers).Invoke(page, null);
            Election election = ElectionService.GetVotingElection();
            int id = election == null ? 0 : election.ElectionID;
            int seats = Scalar("SELECT COUNT(*) FROM dbo.Positions WHERE IsActive=1", id);
            int filed = Scalar("SELECT COUNT(*) FROM dbo.Candidates WHERE ElectionID=@ID", id);
            bool captured = Scalar("SELECT CASE WHEN COL_LENGTH('dbo.Elections','EligibilityCapturedAt') IS NULL THEN 0 ELSE 1 END", id) == 1
                && Scalar("SELECT COUNT(*) FROM dbo.Elections WHERE ElectionID=@ID AND EligibilityCapturedAt IS NOT NULL", id) == 1;
            int eligible = election == null ? 0 : Scalar(captured
                ? "SELECT COUNT(*) FROM dbo.ElectionEligibleStudents WHERE ElectionID=@ID"
                : "SELECT COUNT(*) FROM dbo.Students WHERE IsActive=1", id);
            Check((int)Value(page, "ActivePositionCount") == seats, "Configured Seats matches independent SQL count of active positions");
            Check((int)Value(page, "CandidateCount") == filed, "Filed Candidates matches all filings for the current election only");
            Check((int)Value(page, "ElectorateCount") == eligible, "Target Electorate matches the captured roster or active-student fallback");
            Check((string)Value(page, "ElectionCaption") == (election == null ? "No active election" : election.ElectionTitle), "Election label uses the real database title, not an inferred academic year");
            DataTable rows = (DataTable)repeater.DataSource;
            Check(rows.Rows.Count == Scalar("SELECT COUNT(*) FROM dbo.Positions", id), "Cards preserve every position including disabled records");
            foreach (DataRow row in rows.Rows)
            {
                int positionId = (int)row["PositionID"];
                Position position = ElectionService.GetPositionById(positionId);
                Check((string)row["PositionName"] == position.PositionName && (int)row["MaxVotes"] == position.MaxVotes
                    && (int)row["SortOrder"] == position.SortOrder && (bool)row["IsActive"] == position.IsActive
                    && (string)row["Active"] == (position.IsActive ? "Active" : "Disabled")
                    && (string)row["ToggleText"] == (position.IsActive ? "Disable" : "Enable")
                    && (int)row["CandidateCount"] == Scalar("SELECT COUNT(*) FROM dbo.Candidates WHERE ElectionID=@ID AND PositionID=" + positionId.ToString(CultureInfo.InvariantCulture), id),
                    "Card #" + positionId + " name, quota, order, status, action and filings agree with SQL");
            }
            Console.WriteLine("Current election #{0}: Configured Seats={1}; Filed Candidates={2}; Target Electorate={3}; CapturedRoster={4}", id, seats, filed, eligible, captured);
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); exitCode = 1; }
        finally
        {
            if (before != null)
            {
                try { Check(before == Fingerprint(), "All actual database table and schema fingerprints are unchanged"); }
                catch (Exception ex) { Console.Error.WriteLine(ex); exitCode = 1; }
            }
        }
        Console.WriteLine("Completed {0} SELECT-only checks.", checks);
        return exitCode;
    }
}
