using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class ElectionArchives : System.Web.UI.Page
    {
        protected Label lblMessage, lblTitle, lblElectionID, lblPeriod, lblStatus, lblRule,
            lblClosed, lblArchived, lblCutoff, lblHistoryNote, lblEligible, lblVoted,
            lblNotVoted, lblParticipation, lblNonVotersUnavailable, lblNoResults;
        protected Label lblAutomaticArchiving;
        protected Label lblStart, lblEnd, lblClosedBy, lblCloseReason;
        protected string ParticipationWidth { get; private set; }
        protected Panel pnlList, pnlDetails;
        protected GridView gvArchives, gvVoters, gvNonVoters;
        protected Repeater rptResults;
        protected Label lblDeleteMessage, lblDeleteElectionTitle;
        protected Button btnCancelDelete, btnConfirmDelete;
        protected bool IsDeleteModalOpen { get; private set; }
        protected bool ArchiveDeletionEnabled { get { return ElectionArchiveDeletionService.IsInstalled(); } }
        private int PendingDeleteElectionID
        {
            get { return ViewState["PendingDeleteElectionID"] == null ? 0 : (int)ViewState["PendingDeleteElectionID"]; }
            set { ViewState["PendingDeleteElectionID"] = value; }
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
            try
            {
                lblAutomaticArchiving.Visible = !ElectionArchiveService.AutomaticArchivingEnabled;
                if (!ElectionArchiveService.IsInstalled())
                {
                    ShowMessage("Election Archives is not activated. Ask the administrator to review and apply Database_Scripts/AddElectionArchives.sql. No database changes are applied by this page.");
                    return;
                }
                // Retry explicitly here: do not silently show a stale archive list after a failure.
                ElectionArchiveService.ReconcileExpiredElections();
                string requested = Request.QueryString["electionId"];
                if (requested == null)
                {
                    // Keep the original row command arguments in ViewState on postback.
                    // Rebinding before events could target a different row after a concurrent deletion.
                    if (!IsPostBack) BindArchives();
                    pnlList.Visible = true;
                    return;
                }
                int electionId;
                if (!int.TryParse(requested, NumberStyles.None, CultureInfo.InvariantCulture, out electionId) || electionId <= 0)
                {
                    Response.StatusCode = 400;
                    ShowMessage("Invalid election archive ID.");
                    return;
                }
                DataTable archive = ElectionArchiveService.GetById(electionId);
                if (archive.Rows.Count == 0)
                {
                    Response.StatusCode = 404;
                    ShowMessage("Election archive not found.");
                    return;
                }
                LoadDetails(archive.Rows[0], electionId);
            }
            catch (Exception)
            {
                pnlList.Visible = pnlDetails.Visible = false;
                ShowMessage("Election archives could not be loaded. Please retry or contact the administrator. Existing records have not been reset.");
                System.Diagnostics.Trace.TraceWarning("Admin election archive loading failed.");
            }
        }

        private void BindArchives()
        {
            gvArchives.DataSource = ElectionArchiveService.GetAll();
            gvArchives.DataBind();
            pnlList.Visible = true;
            pnlDetails.Visible = false;
        }

        protected void gvArchives_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            if (!string.Equals(e.CommandName, "RequestDelete", StringComparison.Ordinal)) return;
            PendingDeleteElectionID = 0;
            lblDeleteMessage.Visible = false;
            int electionId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument, CultureInfo.InvariantCulture),
                NumberStyles.None, CultureInfo.InvariantCulture, out electionId) || electionId <= 0)
            {
                ShowActionMessage("Invalid election archive selection.", true);
                return;
            }
            try
            {
                if (!ArchiveDeletionEnabled)
                {
                    ShowActionMessage("Archive deletion is unavailable until the approved soft-deletion migration is installed.", true);
                    return;
                }
                DataTable archive = ElectionArchiveService.GetById(electionId);
                Election election = ElectionService.GetById(electionId);
                if (archive.Rows.Count == 0 || election == null
                    || !string.Equals(election.Status, ElectionService.StatusClosed, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(Convert.ToString(archive.Rows[0]["FinalStatus"]), ElectionService.StatusClosed, StringComparison.OrdinalIgnoreCase))
                {
                    BindArchives();
                    ShowActionMessage("Only closed, archived elections can be deleted. This archive may already have been deleted.", true);
                    return;
                }
                PendingDeleteElectionID = electionId;
                lblDeleteElectionTitle.Text = Server.HtmlEncode(Convert.ToString(archive.Rows[0]["ElectionTitle"]));
                IsDeleteModalOpen = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                ShowActionMessage("The deletion confirmation could not be loaded. Please refresh and try again.", true);
            }
        }

        protected void btnCancelDelete_Click(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            PendingDeleteElectionID = 0;
            lblDeleteMessage.Visible = false;
            IsDeleteModalOpen = false;
            try { BindArchives(); }
            catch (Exception) { ShowActionMessage("The archive list could not be refreshed. Please try again.", true); }
        }

        protected void btnConfirmDelete_Click(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            if (PendingDeleteElectionID <= 0)
            {
                ShowActionMessage("Select an archive and confirm its deletion first.", true);
                return;
            }
            IsDeleteModalOpen = true;
            try
            {
                ArchiveDeletionResult result = ElectionArchiveDeletionService.SoftDelete(PendingDeleteElectionID, Context);
                if (result == ArchiveDeletionResult.Deleted || result == ArchiveDeletionResult.AlreadyDeleted)
                {
                    PendingDeleteElectionID = 0;
                    IsDeleteModalOpen = false;
                    lblDeleteMessage.Visible = false;
                    ShowActionMessage(result == ArchiveDeletionResult.Deleted
                        ? "Election archive deleted from visible lists. Historical voting records and the deletion audit have been preserved."
                        : "This election archive was already deleted. Historical voting records remain preserved.", false);
                    BindArchives();
                    return;
                }
                lblDeleteMessage.Text = result == ArchiveDeletionResult.ReauthenticationRequired || result == ArchiveDeletionResult.Unauthorized
                    ? "Please sign out and sign in again with an active administrator account before deleting an archive."
                    : result == ArchiveDeletionResult.NotInstalled
                        ? "The approved archive soft-deletion migration is not installed. No records were changed."
                        : "This election is not a closed archive and cannot be deleted. No records were changed.";
                lblDeleteMessage.Visible = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                if (PendingDeleteElectionID == 0)
                {
                    ShowActionMessage("The deletion was recorded, but the archive list could not be refreshed. Please refresh the page.", true);
                }
                else
                {
                    lblDeleteMessage.Text = "The deletion could not be completed. Please refresh and try again.";
                    lblDeleteMessage.Visible = true;
                }
            }
        }

        private void ShowActionMessage(string text, bool isError)
        {
            ShowMessage(text);
            lblMessage.CssClass = isError ? "message message-error" : "message message-success";
        }

        private void LoadDetails(DataRow row, int electionId)
        {
            lblTitle.Text = Server.HtmlEncode(Convert.ToString(row["ElectionTitle"]));
            lblElectionID.Text = electionId.ToString(CultureInfo.InvariantCulture);
            lblPeriod.Text = DateText(row["StartDateTime"]) + " to " + DateText(row["EndDateTime"]);
            lblStatus.Text = StatusBadge(row["OriginalStatus"]) + " <span aria-hidden=\"true\">&rarr;</span> " + StatusBadge(row["FinalStatus"]);
            lblRule.Text = Server.HtmlEncode(Convert.ToString(row["ResultReleaseRule"]));
            lblClosed.Text = DateText(row["ClosedAt"]);
            lblStart.Text = DateText(row["StartDateTime"]);
            lblEnd.Text = DateText(row["EndDateTime"]);
            lblClosedBy.Text = Server.HtmlEncode(row["ClosedBy"] == DBNull.Value ? "Unavailable" : Convert.ToString(row["ClosedBy"]));
            lblCloseReason.Text = Server.HtmlEncode(Convert.ToString(row["CloseReason"]));
            lblArchived.Text = DateText(row["ArchivedAtUtc"]);
            lblCutoff.Text = DateText(row["EligibilityCapturedAt"]);
            lblHistoryNote.Text = Server.HtmlEncode(Convert.ToString(row["HistoryNote"]));
            lblEligible.Text = CountText(row["TotalEligible"]);
            lblVoted.Text = CountText(row["TotalVoted"]);
            lblNotVoted.Text = CountText(row["TotalNotVoted"]);
            lblParticipation.Text = row["ParticipationPercentage"] == DBNull.Value ? "Unavailable"
                : Convert.ToDecimal(row["ParticipationPercentage"]).ToString("0.00", CultureInfo.InvariantCulture) + "%";
            ParticipationWidth = row["ParticipationPercentage"] == DBNull.Value ? "0"
                : Math.Max(0m, Math.Min(100m, Convert.ToDecimal(row["ParticipationPercentage"]))).ToString("0.00", CultureInfo.InvariantCulture);
            gvVoters.DataSource = ElectionArchiveService.GetParticipation(electionId, true);
            gvVoters.DataBind();
            bool complete = row["TotalEligible"] != DBNull.Value;
            gvNonVoters.Visible = complete;
            lblNonVotersUnavailable.Visible = !complete;
            if (complete)
            {
                gvNonVoters.DataSource = ElectionArchiveService.GetParticipation(electionId, false);
                gvNonVoters.DataBind();
            }

            DataTable results = ElectionArchiveService.GetResults(electionId);
            Dictionary<int, ResultGroup> byPosition = new Dictionary<int, ResultGroup>();
            List<ResultGroup> groups = new List<ResultGroup>();
            foreach (DataRow result in results.Rows)
            {
                int positionId = (int)result["PositionID"];
                ResultGroup group;
                if (!byPosition.TryGetValue(positionId, out group))
                {
                    group = new ResultGroup { PositionID = positionId, PositionName = Convert.ToString(result["PositionName"]), Rows = results.Clone() };
                    byPosition.Add(positionId, group);
                    groups.Add(group);
                }
                group.Rows.ImportRow(result);
            }
            foreach (ResultGroup group in groups) AddResultPresentation(group);
            rptResults.DataSource = groups;
            rptResults.DataBind();
            lblNoResults.Visible = groups.Count == 0;
            pnlDetails.Visible = true;
        }

        protected void rptResults_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (e.Item.ItemType != ListItemType.Item && e.Item.ItemType != ListItemType.AlternatingItem) return;
            ResultGroup group = (ResultGroup)e.Item.DataItem;
            GridView grid = (GridView)e.Item.FindControl("gvPositionResults");
            grid.DataSource = group.Rows;
            grid.DataBind();
        }

        public sealed class ResultGroup
        {
            public int PositionID { get; set; }
            public string PositionName { get; set; }
            public string TotalText { get; set; }
            public DataTable Rows { get; set; }
        }

        private static void AddResultPresentation(ResultGroup group)
        {
            foreach (string name in new[] { "Initials", "PercentText", "VotesText", "ResultLabel", "HighlightClass" })
                group.Rows.Columns.Add(name, typeof(string));
            int total = 0, highest = 0;
            foreach (DataRow row in group.Rows.Rows)
            {
                int votes = Convert.ToInt32(row["VoteCount"]);
                total += votes;
                highest = Math.Max(highest, votes);
            }
            group.TotalText = total.ToString("N0", CultureInfo.InvariantCulture);
            foreach (DataRow row in group.Rows.Rows)
            {
                int votes = Convert.ToInt32(row["VoteCount"]);
                string[] words = Convert.ToString(row["CandidateName"]).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                row["Initials"] = words.Length == 0 ? "?" : (StringInfo.GetNextTextElement(words[0])
                    + (words.Length > 1 ? StringInfo.GetNextTextElement(words[words.Length - 1]) : string.Empty)).ToUpperInvariant();
                double percent = total > 0 ? (votes / (double)total) * 100 : 0;
                row["PercentText"] = percent.ToString("0.0", CultureInfo.InvariantCulture);
                row["VotesText"] = votes.ToString("N0", CultureInfo.InvariantCulture);
                // Display the sealed archive outcome; never award seats or infer a
                // different winner from today's election/position configuration.
                string outcome = Convert.ToString(row["Outcome"]);
                row["ResultLabel"] = votes > 0 && (outcome == "Winner" || outcome == "Tie") ? outcome : string.Empty;
                row["HighlightClass"] = highest > 0 && votes == highest ? "result-candidate-leading" : string.Empty;
            }
        }

        protected string ArchiveIcon(string name)
        {
            // Static symbol names only; existing Results icon library and strokes.
            return "<svg class=\"result-icon\" aria-hidden=\"true\" focusable=\"false\"><use href=\"../Content/PositionIcons.svg#" + name + "\"></use></svg>";
        }

        private string StatusBadge(object value)
        {
            string status = Convert.ToString(value);
            string css = status == "Open" ? "badge-open" : status == "Closed" ? "badge-closed"
                : status == "Upcoming" ? "badge-upcoming" : "badge-draft";
            return "<span class=\"badge " + css + "\">" + Server.HtmlEncode(status) + "</span>";
        }

        protected string PartyDisplay(object value)
        {
            string party = Convert.ToString(value);
            return string.IsNullOrWhiteSpace(party) ? "—" : party;
        }

        private static string DateText(object value)
        {
            return value == DBNull.Value ? "Unavailable" : ((DateTime)value).ToString("MMM dd, yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string CountText(object value)
        {
            return value == DBNull.Value ? "Unavailable" : Convert.ToInt32(value).ToString(CultureInfo.InvariantCulture);
        }

        private void ShowMessage(string text)
        {
            lblMessage.Text = Server.HtmlEncode(text);
            lblMessage.Visible = true;
        }
    }
}
