using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Web;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class ManageCandidates : System.Web.UI.Page
    {
        protected Label lblFormTitle;
        protected Label lblMessage;
        protected DropDownList ddlElection;
        protected DropDownList ddlPosition;
        protected DropDownList ddlStudent;
        protected TextBox txtName;
        protected TextBox txtProgram;
        protected TextBox txtYearLevel;
        protected TextBox txtParty;
        protected TextBox txtPlatform;
        protected FileUpload fuPhoto;
        protected CheckBox chkActive;
        protected HiddenField hdnCandidateID;
        protected Button btnSaveCandidate;
        protected Button btnCancelEdit;
        protected GridView gvCandidates;

        // Presentation only: the original commands, validation and persistence
        // below remain authoritative. This cache lasts for this request only.
        private DataTable candidateRows;
        protected bool IsCandidateModalOpen { get; private set; }
        protected int CandidateCount { get; private set; }
        protected int RepresentedPositionCount { get; private set; }
        protected int PartyCount { get; private set; }
        protected int EnabledCandidateCount { get; private set; }

        protected override void OnPreRender(EventArgs e)
        {
            // Bind after commands so row actions, metrics and photos reflect the
            // same data, including validation/edit postbacks. Never mutate data.
            BindGrid();
            base.OnPreRender(e);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            if (!IsPostBack)
            {
                LoadDropdowns();
                BindGrid();
            }
        }

        protected void btnSaveCandidate_Click(object sender, EventArgs e)
        {
            IsCandidateModalOpen = true;
            int electionId = 0;
            int positionId = 0;
            int.TryParse(GetDropDownValue(ddlElection), out electionId);
            int.TryParse(GetDropDownValue(ddlPosition), out positionId);

            string candidateName = txtName.Text.Trim();

            if (electionId <= 0)
            {
                ShowError("Please select an election.");
                return;
            }
            if (positionId <= 0)
            {
                ShowError("Please select a position.");
                return;
            }
            if (string.IsNullOrEmpty(candidateName))
            {
                ShowError("Please enter the candidate name.");
                return;
            }

            int existingId = 0;
            int.TryParse(hdnCandidateID.Value, out existingId);

            Candidate originalCandidate = existingId > 0 ? CandidateService.GetById(existingId) : null;
            if (ElectionArchiveService.IsArchived(electionId)
                || (originalCandidate != null && ElectionArchiveService.IsArchived(originalCandidate.ElectionID)))
            {
                ShowError("Archived candidates are read-only. Create a new candidate record for a new election.");
                return;
            }

            string linkedStudentId = GetSelectedStudentId(electionId, existingId);
            if (!string.IsNullOrEmpty(linkedStudentId)
                && CandidateService.IsStudentAlreadyCandidate(electionId, linkedStudentId, existingId))
            {
                ShowError("This student is already a candidate in the selected election.");
                return;
            }

            try
            {
                string photoPath = null;
                if (fuPhoto.HasFile)
                {
                    photoPath = SavePhoto(fuPhoto);
                    if (photoPath == null)
                    {
                        ShowError("The photo could not be saved. Please use a JPG, PNG, GIF or BMP file under 5 MB.");
                        return;
                    }
                }

                Candidate candidate = new Candidate();
                candidate.ElectionID = electionId;
                candidate.PositionID = positionId;
                candidate.StudentID = string.IsNullOrEmpty(linkedStudentId) ? null : linkedStudentId;
                candidate.CandidateName = candidateName;
                candidate.Program = txtProgram.Text.Trim();
                candidate.YearLevel = txtYearLevel.Text.Trim();
                candidate.PartyName = txtParty.Text.Trim();
                candidate.Platform = txtPlatform.Text.Trim();
                candidate.PhotoPath = photoPath;
                candidate.IsActive = chkActive.Checked;
                candidate.SortOrder = 0;

                bool saved;
                if (existingId > 0)
                {
                    Candidate current = CandidateService.GetById(existingId);
                    if (current == null)
                    {
                        ShowError("Candidate not found.");
                        return;
                    }
                    if (photoPath == null)
                    {
                        candidate.PhotoPath = current.PhotoPath;
                    }
                    candidate.CandidateID = existingId;
                    saved = CandidateService.Update(candidate);
                    if (saved)
                    {
                        ShowSuccess("Candidate updated successfully.");
                    }
                }
                else
                {
                    saved = CandidateService.Insert(candidate);
                    if (saved)
                    {
                        ShowSuccess("Candidate added successfully.");
                    }
                }

                if (!saved)
                {
                    ShowError("The candidate was not saved. Closed or archived elections are read-only.");
                    return;
                }

                ResetForm();
                BindGrid();
                IsCandidateModalOpen = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                ShowError("Something went wrong. Please try again.");
            }
        }

        protected void gvCandidates_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandArgument == null || string.IsNullOrEmpty(e.CommandArgument.ToString()))
            {
                return;
            }

            int candidateId;
            if (!int.TryParse(e.CommandArgument.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out candidateId))
            {
                return;
            }

            Candidate candidate = CandidateService.GetById(candidateId);
            if (candidate == null)
            {
                ShowError("Candidate not found.");
                return;
            }

            if (string.Equals(e.CommandName, "EditRow", StringComparison.OrdinalIgnoreCase))
            {
                IsCandidateModalOpen = true;
                hdnCandidateID.Value = candidateId.ToString(CultureInfo.InvariantCulture);
                SetDropDownSelection(ddlElection, candidate.ElectionID.ToString(CultureInfo.InvariantCulture));
                SetDropDownSelection(ddlPosition, candidate.PositionID.ToString(CultureInfo.InvariantCulture));
                ddlStudent.ClearSelection();
                if (!string.IsNullOrEmpty(candidate.StudentID))
                {
                    SetDropDownSelection(ddlStudent, candidate.StudentID);
                }

                txtName.Text = candidate.CandidateName;
                txtProgram.Text = candidate.Program ?? string.Empty;
                txtYearLevel.Text = candidate.YearLevel ?? string.Empty;
                txtParty.Text = candidate.PartyName ?? string.Empty;
                txtPlatform.Text = candidate.Platform ?? string.Empty;
                chkActive.Checked = candidate.IsActive;

                lblFormTitle.Text = "Edit Candidate #" + candidateId.ToString(CultureInfo.InvariantCulture);
                btnSaveCandidate.Text = "Save Changes";
                btnCancelEdit.Visible = true;
                lblMessage.Visible = false;
                return;
            }

            if (string.Equals(e.CommandName, "Toggle", StringComparison.OrdinalIgnoreCase))
            {
                bool newState = !candidate.IsActive;
                if (CandidateService.SetActive(candidateId, newState))
                {
                    ShowSuccess(newState ? "Candidate enabled." : "Candidate deactivated.");
                }
                else
                {
                    ShowError("Could not update the candidate. Closed or archived elections are read-only.");
                }
                BindGrid();
            }
        }

        protected void btnCancelEdit_Click(object sender, EventArgs e)
        {
            ResetForm();
        }

        private void LoadDropdowns()
        {
            ddlElection.DataSource = CandidateService.GetElectionsForDropdown();
            ddlElection.DataTextField = "Display";
            ddlElection.DataValueField = "ElectionID";
            ddlElection.DataBind();

            ddlPosition.DataSource = CandidateService.GetPositionsForDropdown(true);
            ddlPosition.DataTextField = "PositionName";
            ddlPosition.DataValueField = "PositionID";
            ddlPosition.DataBind();

            List<Student> students = StudentService.GetAll();
            DataTable studentTable = new DataTable();
            studentTable.Columns.Add("StudentID", typeof(string));
            studentTable.Columns.Add("Display", typeof(string));
            foreach (Student student in students)
            {
                if (!student.IsActive)
                {
                    continue;
                }
                DataRow row = studentTable.NewRow();
                row["StudentID"] = student.StudentID;
                row["Display"] = student.StudentID + " - " + student.FullName;
                studentTable.Rows.Add(row);
            }
            ddlStudent.DataSource = studentTable;
            ddlStudent.DataTextField = "Display";
            ddlStudent.DataValueField = "StudentID";
            ddlStudent.DataBind();
            ddlStudent.Items.Insert(0, new ListItem("-- Select student (optional) --", ""));
        }

        private string GetDropDownValue(DropDownList ddl)
        {
            return ddl.SelectedItem == null ? string.Empty : ddl.SelectedValue;
        }

        private void SetDropDownSelection(DropDownList ddl, string value)
        {
            foreach (ListItem item in ddl.Items)
            {
                if (string.Equals(item.Value, value, StringComparison.Ordinal))
                {
                    item.Selected = true;
                }
                else
                {
                    item.Selected = false;
                }
            }
        }

        private string GetSelectedStudentId(int electionId, int excludeId)
        {
            string selected = GetDropDownValue(ddlStudent);
            if (string.IsNullOrEmpty(selected))
            {
                return null;
            }
            return selected;
        }

        private string SavePhoto(FileUpload upload)
        {
            if (upload.PostedFile == null || upload.PostedFile.ContentLength <= 0)
            {
                return null;
            }

            if (upload.PostedFile.ContentLength > 5 * 1024 * 1024)
            {
                return null;
            }

            string extension = Path.GetExtension(upload.FileName);
            if (string.IsNullOrEmpty(extension))
            {
                return null;
            }

            string ext = extension.ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".gif" && ext != ".bmp")
            {
                return null;
            }

            string directory = Server.MapPath("~/Uploads");
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string fileName = Guid.NewGuid().ToString("N") + ext;
            string fullPath = Path.Combine(directory, fileName);
            upload.SaveAs(fullPath);
            return "~/Uploads/" + fileName;
        }

        private void ResetForm()
        {
            hdnCandidateID.Value = "0";
            ddlElection.SelectedIndex = 0;
            ddlPosition.SelectedIndex = 0;
            ddlStudent.SelectedIndex = 0;
            txtName.Text = string.Empty;
            txtProgram.Text = string.Empty;
            txtYearLevel.Text = string.Empty;
            txtParty.Text = string.Empty;
            txtPlatform.Text = string.Empty;
            chkActive.Checked = true;
            lblFormTitle.Text = "Add Candidate";
            btnSaveCandidate.Text = "Save Candidate";
            btnCancelEdit.Visible = false;
        }

        private void BindGrid()
        {
            gvCandidates.DataSource = GetAdminGridTable();
            gvCandidates.DataBind();
        }

        private DataTable GetAdminGridTable()
        {
            if (candidateRows != null) return candidateRows;
            DataTable source = CandidateService.GetAdminGrid();
            DataTable table = new DataTable();
            foreach (DataColumn column in source.Columns)
            {
                table.Columns.Add(column.ColumnName, column.DataType);
            }
            table.Columns.Add("ToggleText", typeof(string));
            table.Columns.Add("CanEdit", typeof(bool));
            table.Columns.Add("PhotoUrl", typeof(string));
            table.Columns.Add("Platform", typeof(string));
            table.Columns.Add("PositionID", typeof(int));
            table.Columns.Add("PartyClass", typeof(string));
            Dictionary<int, bool> editableElections = new Dictionary<int, bool>();
            Dictionary<string, int> parties = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            HashSet<int> positions = new HashSet<int>();

            foreach (DataRow row in source.Rows)
            {
                DataRow newRow = table.NewRow();
                foreach (DataColumn column in source.Columns)
                {
                    newRow[column.ColumnName] = row[column.ColumnName];
                }
                bool isActive = string.Equals(Convert.ToString(row["Status"]), "Active", StringComparison.OrdinalIgnoreCase);
                if (isActive) EnabledCandidateCount++;
                newRow["ToggleText"] = isActive ? "Deactivate" : "Enable";
                int electionId = (int)row["ElectionID"];
                bool editable;
                if (!editableElections.TryGetValue(electionId, out editable))
                {
                    editable = !ElectionArchiveService.IsArchived(electionId);
                    editableElections.Add(electionId, editable);
                }
                newRow["CanEdit"] = editable;

                // Existing record details/photo support, read through the existing
                // service rather than adding fields or changing its list scope.
                Candidate details = CandidateService.GetById((int)row["CandidateID"]);
                newRow["PhotoUrl"] = PhotoUrl(details == null ? null : details.PhotoPath);
                newRow["Platform"] = details == null ? string.Empty : details.Platform ?? string.Empty;
                newRow["PositionID"] = details == null ? 0 : details.PositionID;
                if (details != null) positions.Add(details.PositionID);

                string party = Convert.ToString(row["PartyName"]).Trim();
                int partyIndex = 0;
                if (party.Length > 0 && !parties.TryGetValue(party, out partyIndex))
                {
                    partyIndex = parties.Count;
                    parties.Add(party, partyIndex);
                }
                // Colors distinguish actual recorded affiliations only. Missing
                // party data is never reclassified as Independent/accredited.
                newRow["PartyClass"] = party.Length == 0 || string.Equals(party, "Independent", StringComparison.OrdinalIgnoreCase)
                    ? "candidate-party-neutral" : partyIndex % 2 == 0 ? string.Empty : "candidate-party-gold";
                table.Rows.Add(newRow);
            }
            CandidateCount = table.Rows.Count;
            RepresentedPositionCount = positions.Count;
            PartyCount = parties.Count;
            candidateRows = table;
            return table;
        }

        protected string TextOrMissing(object value, string fallback)
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(text) ? fallback : text;
        }

        private string PhotoUrl(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string path = value.Trim().Replace('\\', '/');
            if (path.StartsWith("Uploads/", StringComparison.OrdinalIgnoreCase)) path = "~/" + path;
            if (!path.StartsWith("~/", StringComparison.Ordinal) || path.Contains("..")) return string.Empty;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension != ".jpg" && extension != ".jpeg" && extension != ".png" && extension != ".gif" && extension != ".bmp") return string.Empty;
            return ResolveUrl(path);
        }

        protected string Icon(string name)
        {
            // Only static names from this page/PositionIcon are used here.
            return "<svg class=\"candidate-icon\" aria-hidden=\"true\" focusable=\"false\"><use href=\"../Content/CandidateIcons.svg#" + name + "\"></use></svg>";
        }

        protected string PositionIcon(object value)
        {
            string name = Convert.ToString(value).Trim();
            return Icon(string.Equals(name, "President", StringComparison.OrdinalIgnoreCase) ? "star"
                : string.Equals(name, "Vice President", StringComparison.OrdinalIgnoreCase) ? "medal" : "ballot");
        }

        protected string StatusClass(object value)
        {
            return string.Equals(Convert.ToString(value), "Active", StringComparison.OrdinalIgnoreCase)
                ? "candidate-status-active" : "candidate-status-inactive";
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
    }
}
