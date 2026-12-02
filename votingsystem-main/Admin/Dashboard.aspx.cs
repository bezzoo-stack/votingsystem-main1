using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.UI.WebControls;
using System.Web.UI.HtmlControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class Dashboard : System.Web.UI.Page
    {
        protected Label lblAdminHeader;
        protected Label lblTotalStudents;
        protected Label lblVotedCount;
        protected Label lblNotVotedCount;
        protected Label lblElectionCount;
        protected Label lblOpenElectionCount;
        protected Label lblCandidateCount;
        protected Label lblPositionCount;
        protected Panel pnlNoElection;
        protected Label lblLatestTitle;
        protected Label lblLatestStatus;
        protected Label lblLatestPeriod;
        protected Label lblLatestRule;
        protected HtmlGenericControl spnLatestStatus;
        protected Label lblProgressElection;
        protected Label lblProgTotal;
        protected Label lblProgVoted;
        
        protected Label lblProgNotVoted;
        protected Label lblVotingPercentage;
        protected Label lblEligibilitySource;
        protected HtmlGenericControl progressVoting;
        protected Repeater rptAcademicUnits;
        protected Label lblAcademicUnitSource;
        protected HtmlButton btnLiveTally;
        protected HtmlGenericControl liveTallyAction;
        protected bool AcademicUnitsAvailable { get; private set; }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            SecurityHelper.PreventCaching(Context);
            // Resolve once so cards and progress cannot use different elections/cohorts.
            Election current = ElectionService.GetVotingElection();
            ElectionParticipation participation = AdminService.GetElectionParticipation(current == null ? 0 : current.ElectionID);
            BindVotingParticipation(current, participation);
            lblAdminHeader.Text = SecurityHelper.CurrentAdminName(Context);
            LoadStats(current);
            BindAcademicUnits(current, participation);
            BindLiveTally(current);
        }

        private static bool IsLiveTallyAvailable(Election election)
        {
            return ElectionService.CanVote(election)
                && !ElectionArchiveService.IsArchived(election.ElectionID);
        }

        private void BindLiveTally(Election election)
        {
            bool available = IsLiveTallyAvailable(election);
            btnLiveTally.Disabled = !available;
            btnLiveTally.Attributes["aria-disabled"] = available ? "false" : "true";
            string tooltip = available ? "View current election standings" : "No Active Election";
            btnLiveTally.Attributes["title"] = tooltip;
            liveTallyAction.Attributes["title"] = tooltip;
        }

        protected void btnLiveTally_ServerClick(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            // Recheck at click time: a previously displayed button may be stale.
            Election current = ElectionService.GetVotingElection();
            if (!IsLiveTallyAvailable(current))
            {
                BindLiveTally(current);
                return;
            }
            Response.Redirect("~/Admin/Results.aspx?electionId="
                + current.ElectionID.ToString(CultureInfo.InvariantCulture), true);
        }

        private void BindAcademicUnits(Election current, ElectionParticipation participation)
        {
            try
            {
                AcademicUnitTurnout turnout = AcademicUnitTurnoutService.GetForElection(current, participation);
                AcademicUnitsAvailable = turnout.IsAvailable;
                lblAcademicUnitSource.Text = System.Web.HttpUtility.HtmlEncode(turnout.Message);
                rptAcademicUnits.DataSource = turnout.Units;
                rptAcademicUnits.DataBind();
            }
            catch (Exception ex)
            {
                // A missing optional breakdown must not hide the original stats.
                System.Diagnostics.Trace.TraceError(ex.ToString());
                AcademicUnitsAvailable = false;
                lblAcademicUnitSource.Text = "Program turnout is unavailable. Please reload the page or contact the administrator. Existing Voting Progress calculations are unchanged.";
                rptAcademicUnits.DataSource = null;
                rptAcademicUnits.DataBind();
            }
        }

        private void BindVotingParticipation(Election current, ElectionParticipation participation)
        {
            string total = participation.TotalEligible.ToString(CultureInfo.InvariantCulture);
            string voted = participation.Voted.ToString(CultureInfo.InvariantCulture);
            string notVoted = participation.NotYetVoted.ToString(CultureInfo.InvariantCulture);
            string percentageText = participation.Percentage.ToString("0.#", CultureInfo.InvariantCulture) + "%";

            lblProgressElection.Text = current == null ? "No active election." : System.Web.HttpUtility.HtmlEncode(current.ElectionTitle);
            lblProgTotal.Text = total;
            lblProgVoted.Text = lblVotedCount.Text = voted;
            lblProgNotVoted.Text = lblNotVotedCount.Text = notVoted;
            lblVotingPercentage.Text = percentageText;
            progressVoting.Style["width"] = percentageText;
            lblEligibilitySource.Text = current == null ? "No active election; participation is unavailable."
                : participation.UsesCapturedEligibility ? "Using the eligible-student snapshot captured at first Open."
                : "No captured roster: using currently active students, consistent with current voting eligibility. This is not historical turnout.";
        }

        private void LoadStats(Election current)
        {
            int totalStudents = AdminService.CountTotalStudents();

            List<Election> elections = ElectionService.GetAll();
            int openElections = 0;
            foreach (Election election in elections)
            {
                if (string.Equals(ElectionService.EffectiveStatus(election), ElectionService.StatusOpen, StringComparison.OrdinalIgnoreCase))
                {
                    openElections++;
                }
            }

            lblTotalStudents.Text = totalStudents.ToString(CultureInfo.InvariantCulture);
            lblElectionCount.Text = elections.Count.ToString(CultureInfo.InvariantCulture);
            lblOpenElectionCount.Text = openElections.ToString(CultureInfo.InvariantCulture);
            lblCandidateCount.Text = AdminService.CountTotalCandidates().ToString(CultureInfo.InvariantCulture);
            lblPositionCount.Text = AdminService.CountTotalPositions().ToString(CultureInfo.InvariantCulture);

            Election latest = current;
            if (latest == null)
            {
                pnlNoElection.Visible = true;
                return;
            }

            lblLatestTitle.Text = latest.ElectionTitle;
            string status = ElectionService.EffectiveStatus(latest);
            lblLatestStatus.Text = status;
            spnLatestStatus.Attributes["class"] = "badge " + StatusBadgeClass(status);
            lblLatestPeriod.Text = latest.StartDateTime.ToString("MM/dd/yyyy HH:mm", CultureInfo.InvariantCulture)
                + " to "
                + latest.EndDateTime.ToString("MM/dd/yyyy HH:mm", CultureInfo.InvariantCulture);
            lblLatestRule.Text = latest.ResultReleaseRule;
        }

        private string StatusBadgeClass(string status)
        {
            switch (status)
            {
                case ElectionService.StatusOpen:
                    return "badge-open";
                case ElectionService.StatusClosed:
                    return "badge-closed";
                case ElectionService.StatusUpcoming:
                    return "badge-upcoming";
                default:
                    return "badge-draft";
            }
        }
    }
}
