using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class ManageStudents : System.Web.UI.Page
    {
        private const int MaxImportRows = 1000;

        protected Label lblFormTitle;
        protected Label lblMessage;
        protected Label lblModalMessage;
        protected Label lblImportMessage;
        protected TextBox txtStudentID;
        protected TextBox txtFullName;
        protected TextBox txtPassword;
        protected TextBox txtProgram;
        protected TextBox txtYearLevel;
        protected TextBox txtEmail;
        protected CheckBox chkActive;
        protected HiddenField hdnStudentID;
        protected HiddenField hdnModalOpen;
        protected HiddenField hdnImportOpen;
        protected FileUpload fuImport;
        protected Button btnSaveStudent;
        protected Button btnCancelEdit;
        protected Button btnImport;
        protected GridView gvStudents;

        // Presentation totals use the same database snapshot as the registry.
        // ViewState retains them on validation/edit postbacks that do not rebind.
        protected int RegisteredStudentCount
        {
            get { return (int)(ViewState["RegisteredStudentCount"] ?? 0); }
            private set { ViewState["RegisteredStudentCount"] = value; }
        }

        protected int ActiveStudentCount
        {
            get { return (int)(ViewState["ActiveStudentCount"] ?? 0); }
            private set { ViewState["ActiveStudentCount"] = value; }
        }

        protected int InactiveStudentCount
        {
            get { return RegisteredStudentCount - ActiveStudentCount; }
        }

        protected string StudentShare(int count)
        {
            decimal share = RegisteredStudentCount == 0 ? 0m : 100m * count / RegisteredStudentCount;
            return share.ToString("0.#", CultureInfo.InvariantCulture);
        }

        protected override void OnInit(EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            ViewStateUserKey = Session.SessionID;
            SecurityHelper.PreventCaching(Context);
            base.OnInit(e);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            if (!IsPostBack)
            {
                BindGrid();
            }
        }

        protected void btnSaveStudent_Click(object sender, EventArgs e)
        {
            string editingId = hdnStudentID.Value;
            bool isEdit = !string.IsNullOrEmpty(editingId);
            string studentId = isEdit ? editingId : txtStudentID.Text.Trim();
            string fullName = txtFullName.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrEmpty(studentId))
            {
                ShowModalError("Please enter the Student ID.");
                return;
            }
            if (string.IsNullOrEmpty(fullName))
            {
                ShowModalError("Please enter the student's full name.");
                return;
            }
            if (!isEdit && string.IsNullOrEmpty(password))
            {
                ShowModalError("A password is required when adding a new student.");
                return;
            }
            if (!isEdit && StudentService.Exists(studentId))
            {
                ShowModalError("That Student ID is already registered.");
                return;
            }
            if (isEdit && !string.Equals(studentId, editingId, StringComparison.Ordinal)
                && StudentService.Exists(studentId))
            {
                ShowModalError("That Student ID is already registered.");
                return;
            }

            Student student = new Student();
            student.StudentID = studentId;
            student.FullName = fullName;
            student.Program = txtProgram.Text.Trim();
            student.YearLevel = txtYearLevel.Text.Trim();
            student.Email = txtEmail.Text.Trim();
            student.IsActive = chkActive.Checked;

            try
            {
                bool saved;
                if (isEdit)
                {
                    saved = StudentService.Update(student, password);
                    if (saved)
                    {
                        ShowSuccess("Student updated successfully.");
                    }
                }
                else
                {
                    saved = StudentService.Insert(student, password);
                    if (saved)
                    {
                        ShowSuccess("Student added successfully.");
                    }
                }

                if (!saved)
                {
                    ShowModalError("Something went wrong. The student was not saved.");
                    return;
                }

                ResetForm();
                CloseRegisterModal();
                BindGrid();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                ShowModalError("Something went wrong. Please try again.");
            }
        }

        protected void btnImport_Click(object sender, EventArgs e)
        {
            if (!fuImport.HasFile)
            {
                ShowImportError("Choose a CSV file to import.");
                return;
            }

            string fileName = Path.GetFileName(fuImport.FileName);
            if (!string.Equals(Path.GetExtension(fileName), ".csv", StringComparison.OrdinalIgnoreCase))
            {
                ShowImportError("Only .csv files are supported. Save the Excel workbook as CSV first.");
                return;
            }

            string content;
            try
            {
                using (Stream stream = fuImport.FileContent)
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    content = reader.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                ShowImportError("The file could not be read. Please try again.");
                return;
            }

            List<string[]> rows = ParseCsv(content);
            if (rows.Count == 0)
            {
                ShowImportError("The file is empty. Add at least one student row.");
                return;
            }

            int startIndex = 0;
            Dictionary<string, int> columns = null;
            if (LooksLikeHeader(rows[0]))
            {
                columns = MapColumns(rows[0]);
                startIndex = 1;
            }

            if (rows.Count - startIndex > MaxImportRows)
            {
                ShowImportError("The file has too many rows. Import at most " + MaxImportRows + " students per file.");
                return;
            }

            int imported = 0;
            int skipped = 0;
            int duplicates = 0;
            List<string> problems = new List<string>();

            for (int i = startIndex; i < rows.Count; i++)
            {
                string[] row = rows[i];
                if (IsBlankRow(row))
                {
                    continue;
                }

                int lineNumber = i + 1;
                string studentId = GetCell(row, columns, "studentid", 0);
                string fullName = GetCell(row, columns, "fullname", 1);
                string password = GetCell(row, columns, "password", 2);
                string program = GetCell(row, columns, "program", 3);
                string yearLevel = GetCell(row, columns, "yearlevel", 4);
                string email = GetCell(row, columns, "email", 5);
                string activeValue = GetCell(row, columns, "active", 6);

                if (string.IsNullOrEmpty(studentId) || string.IsNullOrEmpty(fullName) || string.IsNullOrEmpty(password))
                {
                    skipped++;
                    if (problems.Count < 5)
                    {
                        problems.Add("Row " + lineNumber + ": Student ID, Full Name and Password are required.");
                    }
                    continue;
                }

                if (StudentService.Exists(studentId))
                {
                    duplicates++;
                    if (problems.Count < 5)
                    {
                        problems.Add("Row " + lineNumber + ": Student ID " + studentId + " is already registered.");
                    }
                    continue;
                }

                Student student = new Student();
                student.StudentID = studentId;
                student.FullName = fullName;
                student.Program = program;
                student.YearLevel = yearLevel;
                student.Email = email;
                student.IsActive = ParseActive(activeValue);

                try
                {
                    if (StudentService.Insert(student, password))
                    {
                        imported++;
                    }
                    else
                    {
                        skipped++;
                        if (problems.Count < 5)
                        {
                            problems.Add("Row " + lineNumber + ": the student could not be saved.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError(ex.ToString());
                    skipped++;
                    if (problems.Count < 5)
                    {
                        problems.Add("Row " + lineNumber + ": the student could not be saved.");
                    }
                }
            }

            BindGrid();
            hdnImportOpen.Value = "1";

            StringBuilder summary = new StringBuilder();
            summary.Append(imported).Append(imported == 1 ? " student imported" : " students imported");
            summary.Append(", ").Append(duplicates).Append(" duplicate").Append(duplicates == 1 ? string.Empty : "s");
            summary.Append(", ").Append(skipped).Append(" skipped.");

            if (problems.Count > 0)
            {
                summary.Append(" ").Append(string.Join(" ", problems.ToArray()));
            }

            if (imported > 0)
            {
                lblImportMessage.CssClass = "message message-success";
            }
            else
            {
                lblImportMessage.CssClass = "message message-error";
            }
            lblImportMessage.Text = summary.ToString();
            lblImportMessage.Visible = true;
        }

        protected void gvStudents_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandArgument == null || string.IsNullOrEmpty(e.CommandArgument.ToString()))
            {
                return;
            }

            string studentId = e.CommandArgument.ToString();

            if (string.Equals(e.CommandName, "EditRow", StringComparison.OrdinalIgnoreCase))
            {
                StartEdit(studentId);
            }
            else if (string.Equals(e.CommandName, "DeleteRow", StringComparison.OrdinalIgnoreCase))
            {
                DeleteStudent(studentId);
            }
        }

        private void StartEdit(string studentId)
        {
            Student student = StudentService.GetById(studentId);
            if (student == null)
            {
                ShowError("Student not found.");
                return;
            }

            hdnStudentID.Value = student.StudentID;
            txtStudentID.Text = student.StudentID;
            txtFullName.Text = student.FullName;
            txtPassword.Text = string.Empty;
            txtProgram.Text = student.Program ?? string.Empty;
            txtYearLevel.Text = student.YearLevel ?? string.Empty;
            txtEmail.Text = student.Email ?? string.Empty;
            chkActive.Checked = student.IsActive;
            txtStudentID.Enabled = true;

            lblFormTitle.Text = "Edit Student " + student.StudentID;
            btnSaveStudent.Text = "Save Changes";
            btnCancelEdit.Visible = true;
            lblMessage.Visible = false;
            lblModalMessage.Visible = false;
            hdnModalOpen.Value = "1";
        }

        private void DeleteStudent(string studentId)
        {
            try
            {
                DeleteStudentResult result = StudentService.Delete(studentId);

                switch (result)
                {
                    case DeleteStudentResult.Success:
                        if (string.Equals(hdnStudentID.Value, studentId, StringComparison.Ordinal))
                        {
                            ResetForm();
                        }
                        ShowSuccess("Student deleted successfully.");
                        BindGrid();
                        break;
                    case DeleteStudentResult.HasVotingRecords:
                        ShowError("This student cannot be deleted because they already have voting records.");
                        break;
                    case DeleteStudentResult.HasRelatedRecords:
                        ShowError("This student cannot be deleted because they are linked to other records (for example, as a candidate).");
                        break;
                    case DeleteStudentResult.NotFound:
                        ShowError("Student not found.");
                        BindGrid();
                        break;
                    default:
                        ShowError("Unable to delete the student. Please try again.");
                        break;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                ShowError("Unable to delete the student. Please try again.");
            }
        }

        protected void btnCancelEdit_Click(object sender, EventArgs e)
        {
            ResetForm();
            CloseRegisterModal();
        }

        private void ResetForm()
        {
            hdnStudentID.Value = string.Empty;
            txtStudentID.Text = string.Empty;
            txtStudentID.Enabled = true;
            txtFullName.Text = string.Empty;
            txtPassword.Text = string.Empty;
            txtProgram.Text = string.Empty;
            txtYearLevel.Text = string.Empty;
            txtEmail.Text = string.Empty;
            chkActive.Checked = true;
            lblFormTitle.Text = "Register New Student";
            btnSaveStudent.Text = "Save Student";
            btnCancelEdit.Visible = true;
            lblModalMessage.Visible = false;
        }

        private void BindGrid()
        {
            Election latest = ElectionService.GetVotingElection();
            int electionId = latest == null ? -1 : latest.ElectionID;

            // COLLECTIONS AND GENERICS: Dito ginagamit ang List at Dictionary para sa students.
            List<Student> students = StudentService.GetAll();
            RegisteredStudentCount = students.Count;
            ActiveStudentCount = 0;
            
           
            Dictionary<string, bool> votingStatuses = VotingService.GetVotingStatusForElection(electionId);
            DataTable table = new DataTable();
            table.Columns.Add("StudentID", typeof(string));
            table.Columns.Add("FullName", typeof(string));
            table.Columns.Add("Program", typeof(string));
            table.Columns.Add("YearLevel", typeof(string));
            table.Columns.Add("Email", typeof(string));
            table.Columns.Add("Active", typeof(string));
            table.Columns.Add("Voted", typeof(string));

            foreach (Student student in students)
            {
                if (student.IsActive) { ActiveStudentCount++; }
                DataRow row = table.NewRow();
                row["StudentID"] = student.StudentID;
                row["FullName"] = student.FullName;
                row["Program"] = student.Program ?? "-";
                row["YearLevel"] = student.YearLevel ?? "-";
                row["Email"] = student.Email ?? "-";
                row["Active"] = student.IsActive ? "Yes" : "No";
                bool hasVoted;
               
                row["Voted"] = votingStatuses.TryGetValue(student.StudentID, out hasVoted) && hasVoted ? "Yes" : "No";
                table.Rows.Add(row);
            }

            gvStudents.DataSource = table;
            gvStudents.DataBind();
        }

        private void ShowError(string message)
        {
            lblMessage.Text = message;
            lblMessage.CssClass = "message message-error";
            lblMessage.Visible = true;
        }

        private void ShowSuccess(string message)
        {
            lblMessage.Text = message;
            lblMessage.CssClass = "message message-success";
            lblMessage.Visible = true;
        }

        private void ShowModalError(string message)
        {
            lblModalMessage.Text = message;
            lblModalMessage.CssClass = "message message-error";
            lblModalMessage.Visible = true;
            hdnModalOpen.Value = "1";
        }

        private void ShowImportError(string message)
        {
            lblImportMessage.Text = message;
            lblImportMessage.CssClass = "message message-error";
            lblImportMessage.Visible = true;
            hdnImportOpen.Value = "1";
        }

        private void CloseRegisterModal()
        {
            hdnModalOpen.Value = "0";
        }

        private static List<string[]> ParseCsv(string content)
        {
            List<string[]> rows = new List<string[]>();
            if (string.IsNullOrEmpty(content))
            {
                return rows;
            }

            if (content.Length > 0 && content[0] == '\uFEFF')
            {
                content = content.Substring(1);
            }

            List<string> fields = new List<string>();
            StringBuilder field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < content.Length; i++)
            {
                char c = content[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < content.Length && content[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                    continue;
                }

                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    fields.Add(field.ToString().Trim());
                    field.Length = 0;
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                    {
                        i++;
                    }

                    fields.Add(field.ToString().Trim());
                    field.Length = 0;
                    rows.Add(fields.ToArray());
                    fields.Clear();
                }
                else
                {
                    field.Append(c);
                }
            }

            fields.Add(field.ToString().Trim());
            rows.Add(fields.ToArray());

            // Drop trailing empty rows produced by the final line break.
            while (rows.Count > 0 && IsBlankRow(rows[rows.Count - 1]))
            {
                rows.RemoveAt(rows.Count - 1);
            }

            return rows;
        }

        private static bool IsBlankRow(string[] row)
        {
            if (row == null || row.Length == 0)
            {
                return true;
            }

            for (int i = 0; i < row.Length; i++)
            {
                if (!string.IsNullOrEmpty(row[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool LooksLikeHeader(string[] row)
        {
            if (row == null || row.Length == 0)
            {
                return false;
            }

            string first = NormalizeHeader(row[0]);
            return first == "studentid" || first == "id" || first == "studentnumber";
        }

        private static Dictionary<string, int> MapColumns(string[] header)
        {
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < header.Length; i++)
            {
                string key = NormalizeHeader(header[i]);
                if (string.IsNullOrEmpty(key) || map.ContainsKey(key))
                {
                    continue;
                }

                map.Add(key, i);

                if (key == "studentid" || key == "studentnumber")
                {
                    AddAlias(map, "studentid", i);
                    AddAlias(map, "id", i);
                }
                else if (key == "fullname" || key == "studentname" || key == "name")
                {
                    AddAlias(map, "fullname", i);
                }
                else if (key == "program" || key == "programcourse" || key == "course")
                {
                    AddAlias(map, "program", i);
                }
                else if (key == "yearlevel" || key == "year" || key == "level")
                {
                    AddAlias(map, "yearlevel", i);
                }
                else if (key == "email" || key == "emailaddress")
                {
                    AddAlias(map, "email", i);
                }
                else if (key == "active" || key == "isactive" || key == "status")
                {
                    AddAlias(map, "active", i);
                }
                else if (key == "password" || key == "passwordhash")
                {
                    AddAlias(map, "password", i);
                }
            }
            return map;
        }

        private static void AddAlias(Dictionary<string, int> map, string alias, int index)
        {
            if (!map.ContainsKey(alias))
            {
                map.Add(alias, index);
            }
        }

        private static string NormalizeHeader(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(char.ToLowerInvariant(c));
                }
            }
            return builder.ToString();
        }

        private static string GetCell(string[] row, Dictionary<string, int> columns, string headerKey, int fallbackIndex)
        {
            int index = fallbackIndex;
            if (columns != null)
            {
                if (columns.ContainsKey(headerKey))
                {
                    index = columns[headerKey];
                }
                else if (headerKey == "studentid" && columns.ContainsKey("id"))
                {
                    index = columns["id"];
                }
            }

            if (row == null || index < 0 || index >= row.Length)
            {
                return string.Empty;
            }
            return (row[index] ?? string.Empty).Trim();
        }

        private static bool ParseActive(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return true;
            }

            string normalized = value.Trim().ToLowerInvariant();
            if (normalized == "no" || normalized == "n" || normalized == "false"
                || normalized == "0" || normalized == "inactive")
            {
                return false;
            }
            return true;
        }
    }
}
