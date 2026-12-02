using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.StudentPages
{
    public partial class Information : System.Web.UI.Page
    {
        protected Label lblInfoName;
        protected Label lblInfoID;
        protected Label lblInfoProgram;
        protected Label lblInfoYearLevel;
        protected Label lblInfoEmail;
        protected Label lblMessage;
        protected Label lblVotingStatus;
        protected Label lblElectionStatus;
        protected Label lblVotingReminder;
        protected Button btnContinue;
        protected Button btnLogout;
        protected HyperLink lnkVotingDashboard;

        private Election _selectedElection;

        protected override void OnPreRender(EventArgs e)
        {
            // Bind Continue to the election actually displayed in this response,
            // not a replacement election selected while an old form was open.
            ViewState["DisplayedElectionID"] = _selectedElection == null ? 0 : _selectedElection.ElectionID;
            base.OnPreRender(e);
        }

        protected override void OnInit(EventArgs e)
        {
            SecurityHelper.BindStudentViewState(this);
            base.OnInit(e);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireStudent(Context);
            SecurityHelper.PreventCaching(Context);

            SetStatus(lblVotingStatus, "Unavailable", "student-status");
            SetStatus(lblElectionStatus, "Unavailable", "student-status");
            lblVotingReminder.Text = "Voting information is unavailable. Please check with the election administrator.";
            lblMessage.Visible = false;
            SetContinueState(false, "Voting Unavailable");
            lnkVotingDashboard.Visible = false;
            lblInfoName.Text = string.Empty;
            lblInfoID.Text = string.Empty;
            lblInfoProgram.Text = string.Empty;
            lblInfoYearLevel.Text = string.Empty;
            lblInfoEmail.Text = string.Empty;

            // Only the authenticated session supplies the student identity.
            string studentId = SecurityHelper.CurrentStudentID(Context);
            Student student;
            try
            {
                student = StudentService.GetById(studentId);
            }
            catch (SqlException ex)
            {
                ShowDataError("Student information could not be loaded. Please contact the administrator.", ex);
                return;
            }
            catch (ConfigurationErrorsException ex)
            {
                lblVotingReminder.Text = "Voting information is unavailable. Please check with the election administrator.";
                ShowDataError("The database connection is not configured. Please contact the administrator.", ex);
                return;
            }

            if (student == null || !student.IsActive)
            {
                ShowDataError("Your active student account could not be found. Please contact the administrator.", null);
                return;
            }

            lblInfoName.Text = Server.HtmlEncode(student.FullName);
            lblInfoID.Text = Server.HtmlEncode(student.StudentID);
            lblInfoProgram.Text = Server.HtmlEncode(student.Program);
            lblInfoYearLevel.Text = Server.HtmlEncode(student.YearLevel);
            lblInfoEmail.Text = Server.HtmlEncode(student.Email);
#if DEBUG
            if (TryRunDebugValidationTest()) return;
#endif
            LoadVotingStatus(studentId);
        }

#if DEBUG
        private bool TryRunDebugValidationTest()
        {
            // Reuse the verified local Debug/IIS Express pause policy; never test on POST.
            if (!System.Diagnostics.Debugger.IsAttached
                || IsPostBack || !string.Equals(Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase)
                || ElectionArchiveService.AutomaticArchivingEnabled)
                return false;

            // Break on the next line AFTER this assignment, then edit only this local in Locals.
            // No query string, form field, cookie, session value or public endpoint activates a test.
            string validationScenario = null;
            if (string.IsNullOrEmpty(validationScenario)) return false;

            string testStudentId = "DEBUG-VALIDATION-ONLY";
            Dictionary<int, List<int>> testBallot = new Dictionary<int, List<int>>();
            switch (validationScenario)
            {
                case "null-ballot":
                    testBallot = null;
                    break;
                case "empty-ballot":
                    break;
                case "blank-student-id":
                    testStudentId = "   ";
                    break;
                default:
                    return false;
            }

            try
            {
                // Real voting validator on the normal request thread, never CastVote or session data.
                VotingService.ValidateVoteArguments(testStudentId, testBallot);
            }
            catch (ArgumentException)
            {
                // Also catches ArgumentNullException. Details stay in Visual Studio, not the response/log.
                lblMessage.Text = "Development validation test completed. No vote was submitted. Refresh to continue normally.";
                lblMessage.CssClass = "message message-info";
                lblMessage.Visible = true;
                return true;
            }
            return false;
        }
#endif

        private void LoadVotingStatus(string studentId)
        {
            SetContinueState(false, "Voting Unavailable");
            lnkVotingDashboard.Visible = false;
            string unavailableMessage = "Election data could not be loaded. Please contact the administrator.";
            try
            {
                // Use the same election selection and effective dates as the voting dashboard.
                Election election = SecurityHelper.GetSelectedVotingElection(Context);
                _selectedElection = election;
                if (election == null)
                {
                    ShowDataError("No active election is configured. Voting status cannot be determined.", null);
                    return;
                }

                lblElectionStatus.ToolTip = election.ElectionTitle;
                string status = ElectionService.EffectiveStatus(election);
                switch (status)
                {
                    case ElectionService.StatusOpen:
                        SetStatus(lblElectionStatus, "Open", "student-status student-status-confirmed");
                        lblVotingReminder.Text = "Review your choices carefully. You may submit only one ballot per election.";
                        break;
                    case ElectionService.StatusUpcoming:
                        SetStatus(lblElectionStatus, "Upcoming", "student-status student-status-pending");
                        lblVotingReminder.Text = "Voting has not started yet.";
                        break;
                    case ElectionService.StatusClosed:
                        SetStatus(lblElectionStatus, "Closed", "student-status");
                        lblVotingReminder.Text = "Voting is currently closed.";
                        break;
                    default:
                        // A draft/unknown status is not evidence of an upcoming or closed election.
                        ShowDataError("The current election has no published voting status. Please check with the election administrator.", null);
                        break;
                }

                unavailableMessage = "Your voting record could not be checked. Please contact the administrator.";
                bool hasVoted = VotingService.HasVoted(studentId, election.ElectionID);
                SetStatus(lblVotingStatus, hasVoted ? "Voted" : "Not Yet Voted",
                    hasVoted ? "student-status student-status-confirmed" : "student-status student-status-pending");
                if (hasVoted)
                {
                    lblVotingReminder.Text = "Your ballot has been submitted. You cannot vote again in this election.";
                }
                bool eligible = ElectionArchiveService.IsEligible(studentId, election.ElectionID);
                bool canContinue = ElectionService.CanVote(election) && !hasVoted && eligible;
                if (!eligible && !hasVoted)
                    lblVotingReminder.Text = "You are not on this election's voter list captured at first Open. Please contact the administrator.";
                string buttonText = hasVoted ? "Already Voted"
                    : status == ElectionService.StatusClosed ? "Voting Closed"
                    : status == ElectionService.StatusUpcoming ? "Voting Not Started"
                    : canContinue ? "Continue to Voting \u2192" : "Voting Unavailable";
                SetContinueState(canContinue, buttonText);
                if (!btnContinue.Enabled)
                {
                    SecurityHelper.ClearVotingAccess(Context);
                }
                lnkVotingDashboard.Visible = btnContinue.Enabled
                    && SecurityHelper.HasVotingAccess(Context, election.ElectionID);
            }
            catch (SqlException ex)
            {
                lblVotingReminder.Text = "Voting information is unavailable. Please check with the election administrator.";
                ShowDataError(unavailableMessage, ex);
            }
            catch (ConfigurationErrorsException ex)
            {
                lblVotingReminder.Text = "Voting information is unavailable. Please check with the election administrator.";
                ShowDataError("The database connection is not configured. Please contact the administrator.", ex);
            }
        }

        private void SetContinueState(bool enabled, string text)
        {
            // Enabled emits the actual disabled HTML attribute; CSS is only the
            // visual indication, never the access-control mechanism.
            btnContinue.Enabled = enabled;
            btnContinue.Text = text;
            btnContinue.Attributes["aria-disabled"] = enabled ? "false" : "true";
        }

        private static void SetStatus(Label label, string text, string cssClass)
        {
            label.Text = text;
            label.CssClass = cssClass;
        }

        private void ShowDataError(string message, Exception exception)
        {
            SetContinueState(false, "Voting Unavailable");
            lnkVotingDashboard.Visible = false;
            SecurityHelper.ClearVotingAccess(Context);
            lblMessage.Text = Server.HtmlEncode(message);
            lblMessage.CssClass = "message message-info";
            lblMessage.Visible = true;
            if (exception != null)
            {
                Trace.Warn("Student Information", message, exception);
            }
        }

        protected void btnContinue_Click(object sender, EventArgs e)
        {
            SecurityHelper.RequireStudent(Context);
            // Page_Load has already checked the active student account. Never
            // revive a control it disabled, even for a manually forged postback.
            if (!btnContinue.Enabled || _selectedElection == null)
            {
                return;
            }
            // Re-read status/voting records instead of trusting the rendered
            // button or a stale form submitted after an election closes.
            LoadVotingStatus(SecurityHelper.CurrentStudentID(Context));
            if (!btnContinue.Enabled || _selectedElection == null)
            {
                return;
            }
            if (!object.Equals(ViewState["DisplayedElectionID"], _selectedElection.ElectionID))
            {
                SecurityHelper.ClearVotingAccess(Context);
                lnkVotingDashboard.Visible = false;
                lblMessage.Text = "The selected election has changed. Review its status, then click Continue to Voting again.";
                lblMessage.CssClass = "message message-info";
                lblMessage.Visible = true;
                return;
            }
            try
            {
                if (!SecurityHelper.GrantVotingAccess(Context, _selectedElection.ElectionID))
                {
                    LoadVotingStatus(SecurityHelper.CurrentStudentID(Context));
                    if (btnContinue.Enabled)
                    {
                        ShowDataError("Your voting eligibility or the selected election has changed. Reload Student Information before continuing.", null);
                    }
                    return;
                }
                Response.Redirect("~/Student/Dashboard.aspx", true);
            }
            catch (SqlException ex)
            {
                ShowDataError("Your voting eligibility could not be checked. Please try again later.", ex);
            }
            catch (ConfigurationErrorsException ex)
            {
                ShowDataError("The database connection is not configured. Please contact the administrator.", ex);
            }
        }

        protected void btnLogout_Click(object sender, EventArgs e)
        {
            SecurityHelper.EndSession(Context);
            Response.Redirect("~/Default.aspx?login=1", true);
        }
    }
}
