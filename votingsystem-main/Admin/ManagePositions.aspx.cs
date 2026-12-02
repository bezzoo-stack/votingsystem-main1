using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class ManagePositions : System.Web.UI.Page
    {
        protected Label lblFormTitle;
        protected Label lblMessage;
        protected TextBox txtPositionName;
        protected TextBox txtMaxVotes;
        protected TextBox txtSortOrder;
        protected CheckBox chkActive;
        protected HiddenField hdnPositionID;
        protected Button btnSavePosition;
        protected Button btnCancelEdit;
        protected Repeater rptPositions;

        protected string ElectionCaption { get; private set; }
        protected string EligibilityCaption { get; private set; }
        protected string ElectorateCaption { get; private set; }
        protected string SeatCaption { get; private set; }
        protected string CandidateCaption { get; private set; }
        protected int ActivePositionCount { get; private set; }
        protected int PositionCount { get; private set; }
        protected int CandidateCount { get; private set; }
        protected int ElectorateCount { get; private set; }

        // Presentation only: keep existing position operations and validation intact.
        protected bool IsPositionModalOpen { get; private set; }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
        }

        protected override void OnPreRender(EventArgs e)
        {
            // Refresh presentation after postback handlers, without changing voting rules.
            BindPositions();
            base.OnPreRender(e);
        }

        protected void btnSavePosition_Click(object sender, EventArgs e)
        {
            IsPositionModalOpen = true;
            string name = txtPositionName.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                ShowError("Please enter a position name.");
                return;
            }

            int maxVotes;
            if (!int.TryParse(txtMaxVotes.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxVotes))
            {
                ShowError("Please enter a valid maximum number of votes.");
                return;
            }
            if (maxVotes < 1)
            {
                ShowError("Maximum votes must be at least 1.");
                return;
            }
            if (maxVotes > 20)
            {
                ShowError("Maximum votes cannot exceed 20.");
                return;
            }

            int sortOrder = 0;
            int.TryParse(txtSortOrder.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out sortOrder);

            Position position = new Position();
            position.PositionName = name;
            position.MaxVotes = maxVotes;
            position.SortOrder = sortOrder;
            position.IsActive = chkActive.Checked;

            int positionId = 0;
            int.TryParse(hdnPositionID.Value, out positionId);

            try
            {
                if (positionId > 0)
                {
                    position.PositionID = positionId;
                    if (!ElectionService.UpdatePosition(position))
                    {
                        ShowError("Something went wrong. The position was not updated.");
                        return;
                    }
                    ShowSuccess("Position updated successfully.");
                }
                else
                {
                    ElectionService.CreatePosition(position);
                    ShowSuccess("Position created successfully.");
                }

                ResetForm();
                IsPositionModalOpen = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                ShowError("Something went wrong. Please try again.");
            }
        }

        protected void Positions_ItemCommand(object sender, RepeaterCommandEventArgs e)
        {
            if (e.CommandArgument == null || string.IsNullOrEmpty(e.CommandArgument.ToString()))
            {
                return;
            }

            int positionId;
            if (!int.TryParse(e.CommandArgument.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out positionId))
            {
                return;
            }

            if (string.Equals(e.CommandName, "EditRow", StringComparison.OrdinalIgnoreCase))
            {
                Position position = ElectionService.GetPositionById(positionId);
                if (position == null)
                {
                    ShowError("Position not found.");
                    return;
                }

                hdnPositionID.Value = positionId.ToString(CultureInfo.InvariantCulture);
                txtPositionName.Text = position.PositionName;
                txtMaxVotes.Text = position.MaxVotes.ToString(CultureInfo.InvariantCulture);
                txtSortOrder.Text = position.SortOrder.ToString(CultureInfo.InvariantCulture);
                chkActive.Checked = position.IsActive;
                lblFormTitle.Text = "Edit Position #" + positionId.ToString(CultureInfo.InvariantCulture);
                btnSavePosition.Text = "Save Changes";
                btnCancelEdit.Visible = true;
                lblMessage.Visible = false;
                IsPositionModalOpen = true;
                return;
            }

            if (string.Equals(e.CommandName, "Toggle", StringComparison.OrdinalIgnoreCase))
            {
                Position position = ElectionService.GetPositionById(positionId);
                if (position == null)
                {
                    ShowError("Position not found.");
                    return;
                }

                position.IsActive = !position.IsActive;
                if (ElectionService.UpdatePosition(position))
                {
                    ShowSuccess(position.IsActive ? "Position enabled." : "Position disabled.");
                }
                else
                {
                    ShowError("Could not update the position.");
                }
            }
        }

        protected void btnCancelEdit_Click(object sender, EventArgs e)
        {
            ResetForm();
        }

        private void ResetForm()
        {
            hdnPositionID.Value = "0";
            txtPositionName.Text = string.Empty;
            txtMaxVotes.Text = "1";
            txtSortOrder.Text = "0";
            chkActive.Checked = true;
            lblFormTitle.Text = "Add Position";
            btnSavePosition.Text = "Save Position";
            btnCancelEdit.Visible = false;
        }

        private void BindPositions()
        {
            List<Position> positions = ElectionService.GetAllPositions();
            Election election = ElectionService.GetVotingElection();
            ElectionParticipation participation = AdminService.GetElectionParticipation(election == null ? 0 : election.ElectionID);
            List<Candidate> candidates = election == null ? new List<Candidate>() : ElectionService.GetCandidates(election.ElectionID, false);
            ElectionCaption = election == null ? "No active election" : election.ElectionTitle;
            EligibilityCaption = election == null ? "No active election — eligibility unavailable" : participation.UsesCapturedEligibility
                ? "Students included in the captured eligibility roster for this election" : "All currently active students in the election-wide eligible voter roster";
            ElectorateCaption = election == null ? "No active election" : participation.UsesCapturedEligibility ? "Captured voter roster" : "Currently active students";
            ElectorateCount = participation.TotalEligible;
            PositionCount = positions.Count;
            ActivePositionCount = 0;
            CandidateCount = candidates.Count;
            bool singleSeat = true;
            DataTable table = new DataTable();
            table.Columns.Add("PositionID", typeof(int));
            table.Columns.Add("PositionName", typeof(string));
            table.Columns.Add("MaxVotes", typeof(int));
            table.Columns.Add("SortOrder", typeof(int));
            table.Columns.Add("Active", typeof(string));
            table.Columns.Add("ToggleText", typeof(string));
            table.Columns.Add("IsActive", typeof(bool));
            table.Columns.Add("Sequence", typeof(int));
            table.Columns.Add("CandidateCount", typeof(int));

            foreach (Position position in positions)
            {
                DataRow row = table.NewRow();
                row["PositionID"] = position.PositionID;
                row["PositionName"] = position.PositionName;
                row["MaxVotes"] = position.MaxVotes;
                row["SortOrder"] = position.SortOrder;
                row["Active"] = position.IsActive ? "Active" : "Disabled";
                row["ToggleText"] = position.IsActive ? "Disable" : "Enable";
                row["IsActive"] = position.IsActive;
                row["Sequence"] = table.Rows.Count + 1;
                int filed = 0;
                foreach (Candidate candidate in candidates) if (candidate.PositionID == position.PositionID) filed++;
                row["CandidateCount"] = filed;
                if (position.IsActive) { ActivePositionCount++; if (position.MaxVotes != 1) singleSeat = false; }
                table.Rows.Add(row);
            }

            SeatCaption = ActivePositionCount == 0 ? "No active ballot seats" : singleSeat ? "All single-seat voting" : "Multiple selections enabled";
            CandidateCaption = election == null ? "No active election" : "Current election filings";
            rptPositions.DataSource = table;
            rptPositions.DataBind();
        }

        protected string Icon(string name)
        {
            // Only static icon names from this page are passed here.
            return "<svg class=\"position-icon\" aria-hidden=\"true\" focusable=\"false\"><use href=\"../Content/PositionIcons.svg#" + name + "\"></use></svg>";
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
