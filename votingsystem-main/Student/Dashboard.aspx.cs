using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.UI.WebControls;
using System.Web.UI;
using System.Web.UI.HtmlControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.StudentPages
{
    /// <summary>Renders one selectable candidate option inside a position block.</summary>
    public class BallotOption
    {
        public string InputType { get; set; }
        public string GroupName { get; set; }
        public int CandidateID { get; set; }
        public string CandidateName { get; set; }
        public string Meta { get; set; }
        public bool IsSelected { get; set; }
    }

    public partial class Dashboard : System.Web.UI.Page
    {
        protected Label lblStudentHeader;
        protected Label lblElectionTitle;
        protected Label lblElectionStatus;
        protected Label lblVotingStatus;
        protected Label lblMessage;
        protected Panel pnlNoElection;
        protected Panel pnlAlreadyVoted;
        protected Panel pnlVotingForm;
        protected Repeater rptPositions;
        protected Button btnReview;
        protected Button btnBackToLogin;
        protected HtmlGenericControl spnStatus;

        private List<Candidate> _candidates;
        private Election _authorizedElection;

        protected override void OnInit(EventArgs e)
        {
            _authorizedElection = SecurityHelper.RequireVotingAccess(Context);
            SecurityHelper.BindStudentViewState(this, _authorizedElection.ElectionID);
            base.OnInit(e);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireStudent(Context);
            SecurityHelper.PreventCaching(Context);

            LoadElection();
        }

        private void LoadElection()
        {
            pnlNoElection.Visible = false;
            pnlAlreadyVoted.Visible = false;
            pnlVotingForm.Visible = false;
            string studentId = SecurityHelper.CurrentStudentID(Context);
            lblStudentHeader.Text = Server.HtmlEncode(SecurityHelper.CurrentStudentName(Context) + " (" + studentId + ")");
            Student student = StudentService.GetById(studentId);
            if (student == null || !student.IsActive)
            {
                ShowMessage("Your account is not active. Please contact the administrator.");
                return;
            }

            Election election = _authorizedElection;
            if (election == null)
            {
                Session["CurrentElectionID"] = null;
                pnlNoElection.Visible = true;
                pnlAlreadyVoted.Visible = false;
                pnlVotingForm.Visible = false;
                return;
            }

            lblElectionTitle.Text = Server.HtmlEncode(election.ElectionTitle);

            string status = ElectionService.EffectiveStatus(election);
            lblElectionStatus.Text = status;
            spnStatus.Attributes["class"] = "badge " + StatusBadgeClass(status);

            if (VotingService.HasVoted(studentId, election.ElectionID))
            {
                pnlAlreadyVoted.Visible = true;
                pnlVotingForm.Visible = false;
                lblVotingStatus.Text = "You have already submitted your vote.";
                return;
            }

            if (!ElectionService.CanVote(election))
            {
                lblVotingStatus.Text = "Voting is not open for this election. Please check back during the voting period.";
                return;
            }

            pnlVotingForm.Visible = true;
            lblVotingStatus.Text = "You have not voted yet. Every position is optional; select at least one candidate overall, then review your vote.";

            _candidates = ElectionService.GetCandidates(election.ElectionID, true);
            List<Position> positions = ElectionService.GetElectionPositions(election.ElectionID);

            rptPositions.DataSource = positions;
            rptPositions.DataBind();
        }

        protected void rptPositions_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (e.Item.ItemType != ListItemType.Item && e.Item.ItemType != ListItemType.AlternatingItem)
            {
                return;
            }

            Position position = e.Item.DataItem as Position;
            Repeater rptCandidates = (Repeater)e.Item.FindControl("rptCandidates");
            if (position == null || rptCandidates == null || _candidates == null)
            {
                return;
            }

            List<BallotOption> options = new List<BallotOption>();
            foreach (Candidate candidate in _candidates)
            {
                if (candidate.PositionID != position.PositionID)
                {
                    continue;
                }

                BallotOption option = new BallotOption();
                option.InputType = position.AllowsMultiple ? "checkbox" : "radio";
                option.GroupName = "sel_" + position.PositionID.ToString(CultureInfo.InvariantCulture);
                option.CandidateID = candidate.CandidateID;
                option.CandidateName = candidate.CandidateName;
                option.Meta = BuildMeta(candidate);
                List<int> selected;
                if (IsPostBack)
                    selected = ReadSelectedIds(position.PositionID, null);
                else
                {
                    Dictionary<int, List<int>> pending = SecurityHelper.GetBallot(Context);
                    if (pending == null || !pending.TryGetValue(position.PositionID, out selected) || selected == null)
                        selected = new List<int>();
                }
                option.IsSelected = selected.Contains(candidate.CandidateID);
                options.Add(option);
            }

            rptCandidates.DataSource = options;
            rptCandidates.DataBind();
        }

        protected string MaxVotesHint(int maxVotes)
        {
            if (maxVotes <= 1)
            {
                return "Optional: select up to 1 candidate, or leave this position skipped.";
            }
            return "Optional: select up to " + maxVotes.ToString(CultureInfo.InvariantCulture) + " candidates, or skip this position.";
        }

        private string BuildMeta(Candidate candidate)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(candidate.PartyName))
            {
                parts.Add(candidate.PartyName);
            }
            if (!string.IsNullOrWhiteSpace(candidate.Program))
            {
                parts.Add(candidate.Program);
            }
            if (!string.IsNullOrWhiteSpace(candidate.YearLevel))
            {
                parts.Add(candidate.YearLevel);
            }
            return string.Join(" · ", parts.ToArray());
        }

        protected void btnReview_Click(object sender, EventArgs e)
        {
            string studentId = SecurityHelper.CurrentStudentID(Context);
            int electionId = GetCurrentElectionId();
            if (electionId <= 0)
            {
                Response.Redirect("~/Student/Dashboard.aspx", true);
                return;
            }

            Election election = ElectionService.GetById(electionId);
            if (election == null)
            {
                ShowMessage("Something went wrong. Please try again.");
                return;
            }

            if (VotingService.HasVoted(studentId, electionId))
            {
                ShowMessage("You have already submitted your vote.");
                return;
            }

            List<Position> positions = ElectionService.GetElectionPositions(electionId);
            _candidates = ElectionService.GetCandidates(electionId, true);
            Dictionary<int, List<int>> ballot = new Dictionary<int, List<int>>();
            List<string> errors = new List<string>();

            foreach (Position position in positions)
            {
                ballot[position.PositionID] = ReadSelectedIds(position.PositionID, errors);
            }
            foreach (string key in Request.Form.AllKeys)
            {
                if (key == null || !key.StartsWith("sel_", StringComparison.Ordinal)) continue;
                int positionId;
                if (!int.TryParse(key.Substring(4), NumberStyles.None, CultureInfo.InvariantCulture, out positionId)
                    || !ballot.ContainsKey(positionId))
                    errors.Add("One of the selected positions does not belong to this election.");
            }

            List<string> deepErrors = VotingService.ValidateBallot(electionId, election, positions, ballot);
            foreach (string error in deepErrors)
            {
                if (!errors.Contains(error))
                {
                    errors.Add(error);
                }
            }

            if (errors.Count > 0)
            {
                List<string> encoded = new List<string>();
                foreach (string error in errors) encoded.Add(Server.HtmlEncode(error));
                ShowMessage(string.Join("<br />", encoded.ToArray()));
                return;
            }

            SecurityHelper.SetBallot(Context, ballot);
            Response.Redirect("~/Student/Review.aspx", true);
        }

        protected void btnBackToLogin_Click(object sender, EventArgs e)
        {
            SecurityHelper.EndSession(Context);
            Response.Redirect("~/Default.aspx?login=1");
        }

        private int GetCurrentElectionId()
        {
            object value = Session["CurrentElectionID"];
            int id;
            if (value == null || !int.TryParse(value.ToString(), out id))
            {
                return 0;
            }
            return id;
        }

        private List<int> ReadSelectedIds(int positionId, List<string> errors)
        {
            List<int> ids = new List<int>();
            string[] values = Request.Form.GetValues("sel_" + positionId.ToString(CultureInfo.InvariantCulture));
            if (values == null) return ids;
            foreach (string value in values)
            {
                int id;
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id) || id <= 0)
                {
                    if (errors != null) errors.Add("One of your candidate selections is invalid.");
                }
                else if (!ids.Contains(id)) ids.Add(id);
            }
            return ids;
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

        private void ShowMessage(string message)
        {
            lblMessage.Text = message;
            lblMessage.CssClass = "message message-error";
            lblMessage.Visible = true;
        }
    }
}
