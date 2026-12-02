using System.Data.SqlClient;
using System.Security.Cryptography;
using ClosedXML.Excel;

public static class StudentImporter
{
    private const int Iterations = 20000;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const string ConnectionString = "Data Source=localhost;Initial Catalog=STIVotingSystem;Integrated Security=True";

    public static void Import(string path)
    {
        if (!File.Exists(path))
        {
            Console.WriteLine($"Workbook not found: {path}");
            return;
        }

        int total = 0;
        int imported = 0;
        int blankIds = 0;
        int blankPasswords = 0;
        int blankNames = 0;
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var duplicateIds = new HashSet<string>(StringComparer.Ordinal);

        using var conn = new SqlConnection(ConnectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
MERGE dbo.Students AS target
USING (SELECT @id AS StudentID) AS source
ON target.StudentID = source.StudentID
WHEN MATCHED THEN UPDATE SET FullName = @name, PasswordHash = @hash, Program = @program, YearLevel = @level, IsActive = 1
WHEN NOT MATCHED THEN INSERT (StudentID, FullName, PasswordHash, Program, YearLevel, Email, IsActive)
VALUES (@id, @name, @hash, @program, @level, NULL, 1);";
        cmd.Parameters.Add("@id", System.Data.SqlDbType.NVarChar, 40);
        cmd.Parameters.Add("@name", System.Data.SqlDbType.NVarChar, 300);
        cmd.Parameters.Add("@hash", System.Data.SqlDbType.NVarChar, 500);
        cmd.Parameters.Add("@program", System.Data.SqlDbType.NVarChar, 200);
        cmd.Parameters.Add("@level", System.Data.SqlDbType.NVarChar, 40);

        using var rng = RandomNumberGenerator.Create();
        using var wb = new XLWorkbook(path);

        foreach (var ws in wb.Worksheets)
        {
            var used = ws.RangeUsed();
            if (used is null)
            {
                Console.WriteLine($"[{ws.Name}] skipped: empty sheet");
                continue;
            }

            int firstCol = used.FirstColumn().ColumnNumber();
            int lastCol = used.LastColumn().ColumnNumber();
            int lastRow = used.LastRow().RowNumber();
            int headerRow = FindHeaderRow(ws, used);

            int idCol = FindColumn(ws, headerRow, firstCol, lastCol, IsStudentIdHeader);
            int nameCol = FindColumn(ws, headerRow, firstCol, lastCol, h => Normalize(h) == "name");
            int programCol = FindColumn(ws, headerRow, firstCol, lastCol, h => Normalize(h) == "program");
            int levelCol = FindColumn(ws, headerRow, firstCol, lastCol, h => Normalize(h) == "level");
            int passwordCol = FindColumn(ws, headerRow, firstCol, lastCol, IsPasswordHeader);

            if (idCol == 0 || passwordCol == 0)
            {
                Console.WriteLine($"[{ws.Name}] skipped: missing Student ID or Password column");
                continue;
            }

            int sheetCount = 0;
            for (int r = headerRow + 1; r <= lastRow; r++)
            {
                string id = ws.Cell(r, idCol).GetFormattedString().Trim();
                if (string.IsNullOrWhiteSpace(id))
                {
                    blankIds++;
                    continue;
                }

                string password = ws.Cell(r, passwordCol).GetFormattedString().Trim();
                if (string.IsNullOrEmpty(password))
                {
                    blankPasswords++;
                    continue;
                }

                string name = nameCol > 0 ? ws.Cell(r, nameCol).GetFormattedString().Trim() : "";
                if (string.IsNullOrWhiteSpace(name))
                {
                    blankNames++;
                    name = id;
                }

                string program = programCol > 0 ? ws.Cell(r, programCol).GetFormattedString().Trim() : "";
                string level = levelCol > 0 ? ws.Cell(r, levelCol).GetFormattedString().Trim() : "";

                total++;
                if (!seenIds.Add(id))
                    duplicateIds.Add(id);

                cmd.Parameters["@id"].Value = id;
                cmd.Parameters["@name"].Value = name;
                cmd.Parameters["@hash"].Value = HashPassword(password, rng);
                cmd.Parameters["@program"].Value = string.IsNullOrWhiteSpace(program) ? DBNull.Value : program;
                cmd.Parameters["@level"].Value = string.IsNullOrWhiteSpace(level) ? DBNull.Value : level;
                cmd.ExecuteNonQuery();

                imported++;
                sheetCount++;
            }

            Console.WriteLine($"[{ws.Name}] imported {sheetCount} student(s)");
        }

        tx.Commit();

        Console.WriteLine();
        Console.WriteLine("=== Import summary ===");
        Console.WriteLine($"Rows processed: {total}");
        Console.WriteLine($"Imported/updated: {imported}");
        Console.WriteLine($"Blank IDs skipped: {blankIds}");
        Console.WriteLine($"Blank passwords skipped: {blankPasswords}");
        Console.WriteLine($"Blank names filled with ID: {blankNames}");
        Console.WriteLine($"Duplicate Student IDs: {duplicateIds.Count}");
        if (duplicateIds.Count > 0)
            Console.WriteLine("Duplicate IDs: " + string.Join(", ", duplicateIds));
    }

    private static string HashPassword(string password, RandomNumberGenerator rng)
    {
        byte[] salt = new byte[SaltSize];
        rng.GetBytes(salt);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static int FindHeaderRow(IXLWorksheet ws, IXLRange used)
    {
        int firstRow = used.FirstRow().RowNumber();
        int lastRow = Math.Min(used.LastRow().RowNumber(), firstRow + 20);
        int firstCol = used.FirstColumn().ColumnNumber();
        int lastCol = used.LastColumn().ColumnNumber();

        for (int r = firstRow; r <= lastRow; r++)
            for (int c = firstCol; c <= lastCol; c++)
                if (IsStudentIdHeader(ws.Cell(r, c).GetFormattedString()))
                    return r;

        return firstRow;
    }

    private static int FindColumn(IXLWorksheet ws, int headerRow, int firstCol, int lastCol, Func<string, bool> matches)
    {
        for (int c = firstCol; c <= lastCol; c++)
            if (matches(ws.Cell(headerRow, c).GetFormattedString()))
                return c;

        return 0;
    }

    private static bool IsStudentIdHeader(string value)
    {
        string h = Normalize(value);
        return h is "studentno" or "studentnumber" or "studentid" or "studentidno"
            or "idnumber" or "studno" or "studentno."
            || (h.StartsWith("student") && (h.Contains("id") || h.Contains("no")));
    }

    private static bool IsPasswordHeader(string value)
    {
        string h = Normalize(value);
        return h is "password" or "passwd" or "pwd" or "pass";
    }

    private static string Normalize(string value)
    {
        return new string(value
            .Trim()
            .ToLowerInvariant()
            .Where(char.IsLetterOrDigit)
            .ToArray());
    }
}
