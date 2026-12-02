using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class ManageElections : System.Web.UI.Page
    {
        protected Label lblFormTitle;
        protected Label lblMessage;
        protected TextBox txtTitle;
        protected TextBox txtStart;
        protected TextBox txtEnd;
        protected DropDownList ddlResultRule;
        protected HiddenField hdnElectionID;
        protected Button btnSaveElection;
        protected Button btnCancelEdit;
        protected GridView gvElections;

        // Presentation state only; validation and election operations remain unchanged.
        protected bool IsElectionModalOpen { get; private set; }

        protected Election FeaturedElection { get; private set; }
        protected ElectionParticipation FeaturedParticipation { get; private set; }
        protected string FeaturedPercentage
        {
            get { return FeaturedParticipation == null ? "0" : FeaturedParticipation.Percentage.ToString("0.#", CultureInfo.InvariantCulture); }
        }

        protected override void OnPreRender(EventArgs e)
        {
            // Read after postback actions so Open/Close and Refresh display the same current state.
            Election current = ElectionService.GetVotingElection();
            FeaturedElection = current != null && ElectionService.CanVote(current)
                && !ElectionArchiveService.IsArchived(current.ElectionID) ? current : null;
            FeaturedParticipation = AdminService.GetElectionParticipation(FeaturedElection == null ? 0 : FeaturedElection.ElectionID);
            base.OnPreRender(e);
        }

        protected string ElectionStatusClass(object status)
        {
            switch (Convert.ToString(status, CultureInfo.InvariantCulture))
            {
                case ElectionService.StatusOpen: return "election-status-open";
                case ElectionService.StatusUpcoming: return "election-status-upcoming";
                case ElectionService.StatusClosed: return "election-status-closed";
                case "Closed (Archived)": return "election-status-archived";
                default: return "election-status-draft";
            }
        }

        protected override void OnInit(EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            SecurityHelper.PreventCaching(Context);
            ViewStateUserKey = Session.SessionID;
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

        protected void btnSaveElection_Click(object sender, EventArgs e)
        {
            IsElectionModalOpen = true;
            string title = txtTitle.Text.Trim();

            if (string.IsNullOrEmpty(title))
            {
                ShowError("Please enter an election title.");
                return;
            }

            DateTime start;
            DateTime end;
            if (!DateTime.TryParse(txtStart.Text, CultureInfo.InvariantCulture, DateTimeStyles.None, out start))
            {
                ShowError("Please enter a valid start date and time.");
                return;
            }
            if (!DateTime.TryParse(txtEnd.Text, CultureInfo.InvariantCulture, DateTimeStyles.None, out end))
            {
                ShowError("Please enter a valid end date and time.");
                return;
            }
            if (end <= start)
            {
                ShowError("The end date/time must be later than the start date/time.");
                return;
            }

            Election election = new Election();
            election.ElectionTitle = title;
            election.StartDateTime = start;
            election.EndDateTime = end;
            election.ResultReleaseRule = ddlResultRule.SelectedValue;
            election.Status = ElectionService.StatusDraft;

            int electionId = 0;
            int.TryParse(hdnElectionID.Value, out electionId);

            try
            {
                if (electionId > 0)
                {
                    election.ElectionID = electionId;
                    if (!ElectionService.UpdateElection(election))
                    {
                        ShowError("The election was not updated. Closed or archived elections are read-only.");
                        return;
                    }
                    ShowSuccess("Election updated successfully.");
                }
                else
                {
                    ElectionService.CreateElection(election);
                    ShowSuccess("Election created successfully.");
                }

                ResetForm();
                BindGrid();
                IsElectionModalOpen = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                ShowError("Something went wrong. Please try again.");
            }
        }

        protected void gvElections_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandArgument == null || string.IsNullOrEmpty(e.CommandArgument.ToString()))
            {
                return;
            }

            int electionId;
            if (!int.TryParse(e.CommandArgument.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out electionId))
            {
                return;
            }

            string command = e.CommandName.ToLowerInvariant();
            if (command == "editrow")
            {
                LoadForEdit(electionId);
                return;
            }

            if (command == "open")
            {
                if (ElectionService.SetStatus(electionId, ElectionService.StatusOpen))
                {
                    ShowSuccess(ElectionArchiveService.IsInstalled()
                        ? "Election opened. The eligible-student list is frozen at first Open; voting follows the configured period."
                        : "Election opened. Voting is allowed inside the configured period. Archive migration is not installed.");
                }
                else
                {
                    ShowError("Could not open the election. Finished or archived elections cannot be reopened.");
                }
            }
            else if (command == "close")
            {
                if (ElectionService.SetStatus(electionId, ElectionService.StatusClosed))
                {
                    ShowSuccess(ElectionArchiveService.IsInstalled()
                        ? "Election closed and archived. Voting is disabled and the saved archive is read-only."
                        : "Election closed. Voting is disabled. Install the archive migration to preserve an archive.");
                }
                else
                {
                    ShowError("Could not close the election.");
                }
            }

            BindGrid();
        }

        protected void btnCancelEdit_Click(object sender, EventArgs e)
        {
            ResetForm();
        }

        private void LoadForEdit(int electionId)
        {
            Election election = ElectionService.GetById(electionId);
            if (election == null)
            {
                ShowError("Election not found.");
                return;
            }

            if (ElectionArchiveService.IsArchived(electionId))
            {
                ShowError("Archived elections are read-only. Use View Archive to see the saved records.");
                return;
            }

            hdnElectionID.Value = electionId.ToString(CultureInfo.InvariantCulture);
            txtTitle.Text = election.ElectionTitle;
            txtStart.Text = election.StartDateTime.ToString("yyyy-MM-ddTHH:mm");
            txtEnd.Text = election.EndDateTime.ToString("yyyy-MM-ddTHH:mm");
            ddlResultRule.SelectedValue = election.ResultReleaseRule;
            lblFormTitle.Text = "Edit Election #" + electionId.ToString(CultureInfo.InvariantCulture);
            btnSaveElection.Text = "Save Changes";
            btnCancelEdit.Visible = true;
            lblMessage.Visible = false;
            IsElectionModalOpen = true;
        }

        private void ResetForm()
        {
            hdnElectionID.Value = "0";
            txtTitle.Text = string.Empty;
            txtStart.Text = string.Empty;
            txtEnd.Text = string.Empty;
            ddlResultRule.SelectedIndex = 0;
            lblFormTitle.Text = "Create Election";
            btnSaveElection.Text = "Create Election";
            btnCancelEdit.Visible = false;
        }

        private void BindGrid()
        {
            List<Election> elections = ElectionService.GetAll();
            DataTable table = new DataTable();
            table.Columns.Add("ElectionID", typeof(int));
            table.Columns.Add("ElectionTitle", typeof(string));
            table.Columns.Add("StartDateTime", typeof(string));
            table.Columns.Add("EndDateTime", typeof(string));
            table.Columns.Add("Rule", typeof(string));
            table.Columns.Add("Effective", typeof(string));
            table.Columns.Add("Archived", typeof(bool));

            foreach (Election election in elections)
            {
                DataRow row = table.NewRow();
                row["ElectionID"] = election.ElectionID;
                row["ElectionTitle"] = election.ElectionTitle;
                row["StartDateTime"] = election.StartDateTime.ToString("MM/dd/yyyy HH:mm", CultureInfo.InvariantCulture);
                row["EndDateTime"] = election.EndDateTime.ToString("MM/dd/yyyy HH:mm", CultureInfo.InvariantCulture);
                row["Rule"] = election.ResultReleaseRule;
                bool archived = ElectionArchiveService.IsArchived(election.ElectionID);
                row["Archived"] = archived;
                row["Effective"] = archived ? "Closed (Archived)" : ElectionService.EffectiveStatus(election);
                table.Rows.Add(row);
            }

            gvElections.DataSource = table;
            gvElections.DataBind();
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
