using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.StudentPages
{
    public partial class Review : System.Web.UI.Page
    {
        protected Label lblStudentHeader;
        protected Label lblElectionTitle;
        protected Label lblMessage;
        protected Panel pnlAlreadyVoted;
        protected Panel pnlReview;
        protected Repeater rptReview;
        protected Button btnBack;
        protected Button btnConfirmVote;
        protected Panel pnlPartialConfirmation;
        protected Button btnConfirmPartialVote;
        protected Button btnCancelPartialVote;

        private bool _reviewValid;
        private bool _hasSkipped;
        private string _signature;

        protected override void OnPreRender(EventArgs e)
        {
            if (_reviewValid) ViewState["ReviewedBallotSignature"] = _signature;
            base.OnPreRender(e);
        }

        protected override void OnInit(EventArgs e)
        {
            Election election = SecurityHelper.RequireVotingAccess(Context);
            SecurityHelper.BindStudentViewState(this, election.ElectionID);
            base.OnInit(e);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireStudent(Context);
            SecurityHelper.PreventCaching(Context);

            Dictionary<int, List<int>> ballot = SecurityHelper.GetBallot(Context);
            if (ballot == null || ballot.Count == 0)
            {
                Response.Redirect("~/Student/Dashboard.aspx", true);
                return;
            }

            int electionId = GetCurrentElectionId();
            string studentId = SecurityHelper.CurrentStudentID(Context);

            Election election = electionId > 0 ? ElectionService.GetById(electionId) : null;
            if (election == null)
            {
                Response.Redirect("~/Student/Dashboard.aspx", true);
                return;
            }

            lblStudentHeader.Text = Server.HtmlEncode(SecurityHelper.CurrentStudentName(Context) + " (" + studentId + ")");
            lblElectionTitle.Text = Server.HtmlEncode(election.ElectionTitle);

            if (VotingService.HasVoted(studentId, election.ElectionID))
            {
                pnlAlreadyVoted.Visible = true;
                pnlReview.Visible = false;
                return;
            }

            List<Position> positions = ElectionService.GetElectionPositions(election.ElectionID);
            List<string> errors = VotingService.ValidateBallot(election.ElectionID, election, positions, ballot);
            if (errors.Count > 0)
            {
                pnlReview.Visible = false;
                ShowError(string.Join(" ", errors.ToArray()));
                return;
            }
            List<ReviewItem> items = VotingService.GetReviewItems(election.ElectionID, ballot);
            if (items.Count == 0)
            {
                Response.Redirect("~/Student/Dashboard.aspx", true);
                return;
            }

            BindReview(items);
            List<Position> skipped = VotingService.GetSkippedPositions(positions, ballot);
            _hasSkipped = skipped.Count > 0;
            _signature = BallotSignature(election.ElectionID, positions, ballot);
            _reviewValid = true;
            btnConfirmVote.Visible = !pnlPartialConfirmation.Visible;
        }

        private void BindReview(List<ReviewItem> items)
        {
            List<ReviewDisplay> display = new List<ReviewDisplay>();
            foreach (ReviewItem item in items)
            {
                ReviewDisplay row = new ReviewDisplay();
                row.PositionName = item.PositionName;
                row.CandidateName = item.CandidateName;
                row.PartyNameText = string.IsNullOrEmpty(item.PartyName) ? "-" : item.PartyName;
                display.Add(row);
            }
            rptReview.DataSource = display;
            rptReview.DataBind();
        }

        protected void btnBack_Click(object sender, EventArgs e)
        {
            Response.Redirect("~/Student/Dashboard.aspx", true);
        }

        protected void btnConfirmVote_Click(object sender, EventArgs e)
        {
            if (!MatchesDisplayedBallot()) return;
            if (_hasSkipped)
            {
                // Real server-side confirmation: no ballot is saved by this first click.
                // This works without JavaScript and cannot be skipped by a direct button POST.
                ViewState["PendingPartialBallotSignature"] = _signature;
                pnlPartialConfirmation.Visible = true;
                btnConfirmVote.Visible = false;
                return;
            }
            SubmitVote();
        }

        protected void btnConfirmPartialVote_Click(object sender, EventArgs e)
        {
            if (!MatchesDisplayedBallot()) return;
            if (!_hasSkipped || !string.Equals(ViewState["PendingPartialBallotSignature"] as string,
                _signature, StringComparison.Ordinal))
            {
                ResetPartialConfirmation();
                ShowError("Please review and confirm the skipped positions before submitting.");
                return;
            }
            SubmitVote();
        }

        protected void btnCancelPartialVote_Click(object sender, EventArgs e)
        {
            ResetPartialConfirmation();
        }

        private void ResetPartialConfirmation()
        {
            ViewState.Remove("PendingPartialBallotSignature");
            pnlPartialConfirmation.Visible = false;
            btnConfirmVote.Visible = true;
        }

        private bool MatchesDisplayedBallot()
        {
            if (!_reviewValid) return false;
            if (!string.Equals(ViewState["ReviewedBallotSignature"] as string, _signature, StringComparison.Ordinal))
            {
                ResetPartialConfirmation();
                ShowError("Your ballot changed. Review your selections again before confirming.");
                return false;
            }
            return true;
        }

        private static string BallotSignature(int electionId, List<Position> positions, Dictionary<int, List<int>> ballot)
        {
            // Bind encrypted, session-protected ViewState to exactly the reviewed selections
            // and skipped positions, including when another browser tab changes the session ballot.
            StringBuilder value = new StringBuilder(electionId.ToString(CultureInfo.InvariantCulture));
            List<Position> ordered = new List<Position>(positions);
            ordered.Sort(delegate(Position left, Position right) { return left.PositionID.CompareTo(right.PositionID); });
            foreach (Position position in ordered)
            {
                value.Append('|').Append(position.PositionID).Append(':').Append(position.MaxVotes).Append('=');
                List<int> selected;
                List<int> unique = new List<int>();
                if (ballot.TryGetValue(position.PositionID, out selected) && selected != null)
                    foreach (int id in selected) if (!unique.Contains(id)) unique.Add(id);
                unique.Sort();
                foreach (int id in unique) value.Append(id).Append(',');
            }
            using (SHA256 sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value.ToString())));
        }

        private void SubmitVote()
        {
            string studentId = SecurityHelper.CurrentStudentID(Context);
            Dictionary<int, List<int>> ballot = SecurityHelper.GetBallot(Context);
            int electionId = GetCurrentElectionId();

            if (electionId <= 0 || ballot == null || ballot.Count == 0)
            {
                ShowError("Something went wrong. Please try again.");
                return;
            }

            VoteResult result = VotingService.CastVote(studentId, electionId, ballot);
            switch (result)
            {
                case VoteResult.Success:
                    SecurityHelper.SetBallot(Context, null);
                    Response.Redirect("~/Student/Success.aspx", true);
                    return;

                case VoteResult.AlreadyVoted:
                    ShowError("You have already submitted your vote.");
                    pnlAlreadyVoted.Visible = true;
                    pnlReview.Visible = false;
                    return;

                case VoteResult.ElectionNotOpen:
                    ShowError("The election is no longer open for voting.");
                    return;

                case VoteResult.InvalidCandidate:
                    ShowError("One of your selections is no longer valid. Please review your ballot.");
                    return;

                case VoteResult.InvalidCount:
                    ShowError("Your ballot does not meet the selection requirements. Please review your ballot.");
                    return;

                case VoteResult.StudentInactive:
                    ShowError("Your account is not active. Please contact the administrator.");
                    return;

                default:
                    ShowError("Something went wrong. Please try again.");
                    return;
            }
        }

        private int GetCurrentElectionId()
        {
            object value = Session["CurrentElectionID"];
            int id;
            if (value == null || !int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
            {
                return 0;
            }
            return id;
        }

        private void ShowError(string message)
        {
            lblMessage.Text = Server.HtmlEncode(message);
            lblMessage.CssClass = "message message-error";
            lblMessage.Visible = true;
        }

        private class ReviewDisplay
        {
            public string PositionName { get; set; }
            public string CandidateName { get; set; }
            public string PartyNameText { get; set; }
        }
    }
}
