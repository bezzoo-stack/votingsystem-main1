using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ClosedXML.Excel;

const string SourceFileName = "Students_Master (1).xls";
const string OutputFileName = "Student_Master_with_logins.xlsx";

string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
string sourcePath = Path.Combine(downloads, SourceFileName);
string outputPath = Path.Combine(downloads, OutputFileName);

if (args.Length > 0 && string.Equals(args[0], "--import", StringComparison.OrdinalIgnoreCase))
{
    StudentImporter.Import(outputPath);
    return;
}

if (!File.Exists(sourcePath))
{
    Console.WriteLine($"Source file not found: {sourcePath}");
    return;
}

string inputPath = sourcePath;
string? tempXlsx = null;

if (!string.Equals(Path.GetExtension(sourcePath), ".xlsx", StringComparison.OrdinalIgnoreCase))
{
    tempXlsx = Path.Combine(Path.GetTempPath(), $"student_master_{Guid.NewGuid():N}.xlsx");
    ConvertXlsToXlsx(sourcePath, tempXlsx);
    inputPath = tempXlsx;
}

try
{
    var usedPasswords = new HashSet<string>(StringComparer.Ordinal);
    var samples = new List<string[]>();
    int studentsUpdated = 0;

    using (var wb = new XLWorkbook(inputPath))
    {
        Console.WriteLine("Source: " + sourcePath);
        Console.WriteLine("Sheets:");
        foreach (var sheet in wb.Worksheets)
            Console.WriteLine("  - " + sheet.Name);

        foreach (var ws in wb.Worksheets)
        {
            var used = ws.RangeUsed();
            if (used is null)
            {
                Console.WriteLine($"\n[{ws.Name}] skipped: empty sheet");
                continue;
            }

            int firstCol = used.FirstColumn().ColumnNumber();
            int lastCol = used.LastColumn().ColumnNumber();
            int lastRow = used.LastRow().RowNumber();
            int headerRow = FindHeaderRow(ws, used);

            int idCol = FindColumn(ws, headerRow, firstCol, lastCol, IsStudentIdHeader);
            if (idCol == 0)
            {
                Console.WriteLine($"\n[{ws.Name}] skipped: no Student ID column");
                continue;
            }

            int loginCol = FindColumn(ws, headerRow, firstCol, lastCol, IsLoginHeader);
            if (loginCol == 0)
            {
                ws.Column(idCol).InsertColumnsAfter(1);
                loginCol = idCol + 1;
                SetNewHeader(ws, headerRow, idCol, loginCol, "Login");
            }

            int passwordCol = FindColumn(ws, headerRow, firstCol, lastCol, IsPasswordHeader);
            if (passwordCol == 0)
            {
                ws.Column(loginCol).InsertColumnsAfter(1);
                passwordCol = loginCol + 1;
                SetNewHeader(ws, headerRow, idCol, passwordCol, "Password");
            }

            int nameCol = FindColumn(ws, headerRow, firstCol, lastCol, h => Normalize(h) == "name");
            if (nameCol == 0) nameCol = firstCol;

            int sheetStudents = 0;
            for (int r = headerRow + 1; r <= lastRow; r++)
            {
                var idCell = ws.Cell(r, idCol);
                string studentId = idCell.GetFormattedString().Trim();
                if (string.IsNullOrWhiteSpace(studentId))
                    continue;

                var loginCell = ws.Cell(r, loginCol);
                var passwordCell = ws.Cell(r, passwordCol);

                loginCell.Style = idCell.Style;
                passwordCell.Style = idCell.Style;
                loginCell.Style.NumberFormat.Format = "@";
                passwordCell.Style.NumberFormat.Format = "@";

                loginCell.Value = studentId;
                string password = GeneratePassword(usedPasswords);
                passwordCell.Value = password;

                studentsUpdated++;
                sheetStudents++;

                if (samples.Count < 3)
                {
                    samples.Add(new[]
                    {
                        ws.Name,
                        ws.Cell(r, nameCol).GetFormattedString(),
                        studentId,
                        studentId,
                        password
                    });
                }
            }

            Console.WriteLine($"\n[{ws.Name}] updated {sheetStudents} student(s); Login={ws.Column(loginCol).ColumnLetter()}, Password={ws.Column(passwordCol).ColumnLetter()}");
        }

        wb.SaveAs(outputPath);
    }

    Console.WriteLine($"\nSaved: {outputPath}");
    Console.WriteLine($"Students updated: {studentsUpdated}");

    using var verifyWb = new XLWorkbook(outputPath);
    var allLogins = new HashSet<string>(StringComparer.Ordinal);
    var allPasswords = new HashSet<string>(StringComparer.Ordinal);
    int verifiedStudents = 0;
    int blankLogins = 0;
    int blankPasswords = 0;
    int duplicateLogins = 0;
    int duplicatePasswords = 0;
    int loginMismatches = 0;

    foreach (var ws in verifyWb.Worksheets)
    {
        var used = ws.RangeUsed();
        if (used is null) continue;

        int firstCol = used.FirstColumn().ColumnNumber();
        int lastCol = used.LastColumn().ColumnNumber();
        int lastRow = used.LastRow().RowNumber();
        int headerRow = FindHeaderRow(ws, used);
        int idCol = FindColumn(ws, headerRow, firstCol, lastCol, IsStudentIdHeader);
        int loginCol = FindColumn(ws, headerRow, firstCol, lastCol, IsLoginHeader);
        int passwordCol = FindColumn(ws, headerRow, firstCol, lastCol, IsPasswordHeader);

        if (idCol == 0 || loginCol == 0 || passwordCol == 0)
        {
            Console.WriteLine($"Verification warning: [{ws.Name}] missing ID/Login/Password column");
            continue;
        }

        int sheetStudents = 0;
        for (int r = headerRow + 1; r <= lastRow; r++)
        {
            string studentId = ws.Cell(r, idCol).GetFormattedString().Trim();
            if (string.IsNullOrWhiteSpace(studentId)) continue;

            string login = ws.Cell(r, loginCol).GetFormattedString().Trim();
            string password = ws.Cell(r, passwordCol).GetFormattedString().Trim();

            verifiedStudents++;
            sheetStudents++;

            if (string.IsNullOrWhiteSpace(login)) blankLogins++;
            if (string.IsNullOrWhiteSpace(password)) blankPasswords++;
            if (login != studentId) loginMismatches++;
            if (!string.IsNullOrWhiteSpace(login) && !allLogins.Add(login)) duplicateLogins++;
            if (!string.IsNullOrWhiteSpace(password) && !allPasswords.Add(password)) duplicatePasswords++;
        }

        Console.WriteLine($"Verified [{ws.Name}]: {sheetStudents} student(s)");
    }

    Console.WriteLine();
    Console.WriteLine("=== Verification summary ===");
    Console.WriteLine($"Students: {verifiedStudents}");
    Console.WriteLine($"Blank logins: {blankLogins}");
    Console.WriteLine($"Blank passwords: {blankPasswords}");
    Console.WriteLine($"Duplicate logins: {duplicateLogins}");
    Console.WriteLine($"Duplicate passwords: {duplicatePasswords}");
    Console.WriteLine($"Login/Student ID mismatches: {loginMismatches}");

    if (blankLogins > 0 || blankPasswords > 0 || duplicateLogins > 0 || duplicatePasswords > 0 || loginMismatches > 0)
        Console.WriteLine("RESULT: CHECK FAILED");
    else
        Console.WriteLine("RESULT: PASS - all logins and passwords are present and unique");

    Console.WriteLine();
    Console.WriteLine("=== 3 sample rows ===");
    Console.WriteLine("Sheet | Name | Student ID | Login | Password");
    foreach (var row in samples)
        Console.WriteLine(string.Join(" | ", row));
}
finally
{
    if (tempXlsx is not null && File.Exists(tempXlsx))
        File.Delete(tempXlsx);
}

static void SetNewHeader(IXLWorksheet ws, int headerRow, int styleSourceCol, int newCol, string title)
{
    var source = ws.Cell(headerRow, styleSourceCol);
    var header = ws.Cell(headerRow, newCol);
    header.Style = source.Style;
    header.Value = title;
    ws.Column(newCol).Width = ws.Column(styleSourceCol).Width;
}

static int FindHeaderRow(IXLWorksheet ws, IXLRange used)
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

static int FindColumn(IXLWorksheet ws, int headerRow, int firstCol, int lastCol, Func<string, bool> matches)
{
    for (int c = firstCol; c <= lastCol; c++)
        if (matches(ws.Cell(headerRow, c).GetFormattedString()))
            return c;

    return 0;
}

static bool IsStudentIdHeader(string value)
{
    string h = Normalize(value);
    return h is "studentno" or "studentnumber" or "studentid" or "studentidno"
        or "idnumber" or "studno" or "studentno."
        || (h.StartsWith("student") && (h.Contains("id") || h.Contains("no")));
}

static bool IsLoginHeader(string value)
{
    string h = Normalize(value);
    return h is "login" or "username" or "userid" or "user" or "loginname" or "account";
}

static bool IsPasswordHeader(string value)
{
    string h = Normalize(value);
    return h is "password" or "passwd" or "pwd" or "pass";
}

static string Normalize(string value)
{
    return new string(value
        .Trim()
        .ToLowerInvariant()
        .Where(char.IsLetterOrDigit)
        .ToArray());
}

static string GeneratePassword(HashSet<string> usedPasswords)
{
    const string lower = "abcdefghijkmnpqrstuvwxyz";
    const string digits = "23456789";
    const string all = lower + digits;

    while (true)
    {
        char[] chars = new char[8];
        chars[0] = Pick(lower);
        chars[1] = Pick(digits);

        for (int i = 2; i < chars.Length; i++)
            chars[i] = Pick(all);

        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        string password = new(chars);
        if (usedPasswords.Add(password))
            return password;
    }

    static char Pick(string source) => source[RandomNumberGenerator.GetInt32(source.Length)];
}

static void ConvertXlsToXlsx(string source, string destination)
{
    object? excelObject = null;
    object? workbookObject = null;
    try
    {
        excelObject = Activator.CreateInstance(Type.GetTypeFromProgID("Excel.Application")
            ?? throw new InvalidOperationException("Microsoft Excel is required to convert the .xls file."));
        dynamic excel = excelObject;
        excel.Visible = false;
        excel.DisplayAlerts = false;

        workbookObject = excel.Workbooks.Open(source, ReadOnly: true);
        dynamic workbook = workbookObject;
        workbook.SaveAs(destination, 51);
        workbook.Close(false);
        workbookObject = null;

        excel.Quit();
        excelObject = null;
    }
    finally
    {
        if (workbookObject is not null) Marshal.ReleaseComObject(workbookObject);
        if (excelObject is not null) Marshal.ReleaseComObject(excelObject);
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }
}
