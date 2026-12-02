using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Web.UI.WebControls;
using System.Web.UI.HtmlControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class Results : System.Web.UI.Page
    {
        protected DropDownList ddlElection;
        protected Button btnViewResults;
        protected Label lblMessage;
        protected Panel pnlResults;
        protected Label lblElectionTitle;
        protected Label lblStatus;
        protected Label lblTotalVotes;
        protected HtmlGenericControl spnStatus;
        protected Repeater rptPositions;
        protected Panel pnlSummary;
        protected Label lblSummaryTitle;
        protected Label lblSummaryNote;
        protected Panel pnlSummaryEmpty;
        protected Label lblSummaryEmpty;
        protected Repeater rptSummary;

        private DataTable _results;
        private readonly Dictionary<int, string> _candidateLabels = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _candidatePhotos = new Dictionary<int, string>();
        private readonly Dictionary<int, int> _selectionLimits = new Dictionary<int, int>();
        protected string SelectedElectionPeriod { get; private set; }
        protected string ParticipationNote { get; private set; }
        protected string TurnoutText { get; private set; }
        protected string EligibleText { get; private set; }
        protected string NotVotedText { get; private set; }
        protected string TurnoutWidth { get; private set; }
        protected string ParticipationValueClass { get; private set; }
        //COLLECTIONS AND GENERICS: Dito naka-declare ang collections para sa results.
        // Dictionary<int, List<DataRow>>: PositionID ang key, list ng candidate-result rows ang value.
        // Nested generics ito dahil may generic List<DataRow> sa loob ng generic Dictionary.
        // Galing sa database ang rows; nirerebuild ang groups sa bawat loaded election.
        private readonly Dictionary<int, List<DataRow>> _resultsByPosition = new Dictionary<int, List<DataRow>>();
        // List<int>: collection ng integer PositionIDs para mapanatili ang SQL display order.
        // Hiwalay ang list dahil hindi guaranteed ang enumeration order ng Dictionary.
        private readonly List<int> _positionOrder = new List<int>();
        private sealed class PositionSummary
        {
            public string PositionName { get; set; }
            public string TotalText { get; set; }
            public string TieNote { get; set; }
            public DataTable Leaders { get; set; }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireAdmin(Context);
            if (!IsPostBack)
            {
                LoadElectionDropdown();
                LoadRequestedElection();
            }
        }

        private void LoadRequestedElection()
        {
            string requested = Request.QueryString["electionId"];
            if (string.IsNullOrEmpty(requested)) return;

            int electionId;
            if (!int.TryParse(requested, NumberStyles.None, CultureInfo.InvariantCulture, out electionId)
                || electionId <= 0)
            {
                ShowMessage("Please select an election.", true);
                return;
            }

            ListItem selected = ddlElection.Items.FindByValue(electionId.ToString(CultureInfo.InvariantCulture));
            if (selected == null)
            {
                ShowMessage("Election not found.", true);
                return;
            }

            ddlElection.ClearSelection();
            selected.Selected = true;
            // Reuse the same queries, visibility rules and presentation as View Results.
            btnViewResults_Click(this, EventArgs.Empty);
        }

        protected void btnViewResults_Click(object sender, EventArgs e)
        {
            // Do not retain old rendered results when a stale selection was soft-deleted.
            pnlResults.Visible = pnlSummary.Visible = false;
            int electionId = 0;
            int.TryParse(ddlElection.SelectedValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out electionId);
            if (electionId <= 0)
            {
                ShowMessage("Please select an election.", true);
                return;
            }

            Election election = ElectionService.GetById(electionId);
            if (election == null)
            {
                ShowMessage("Election not found.", true);
                return;
            }

            string effective = ElectionService.EffectiveStatus(election);
            bool isClosed = string.Equals(effective, ElectionService.StatusClosed, StringComparison.OrdinalIgnoreCase);
            bool releaseAfterClose = string.Equals(election.ResultReleaseRule, "AfterClose",
                StringComparison.OrdinalIgnoreCase);

            LoadResults(election, effective);

            // AfterClose keeps official results (winners) hidden until the election ends,
            // but the commission may still watch provisional standings while voting is live.
            if (releaseAfterClose && !isClosed)
            {
                ShowMessage("Voting is still ongoing. Official results will be released after the election closes; "
                    + "the standings below are provisional.", false);
            }
        }

        private void LoadResults(Election election, string effective)
        {
            _results = ElectionService.GetResults(election.ElectionID);
            // I-group nang isang beses para magamit ulit sa candidate display at summary.
            GroupResultsByPosition(_results);

            lblElectionTitle.Text = Server.HtmlEncode(election.ElectionTitle);
            lblStatus.Text = effective;
            spnStatus.Attributes["class"] = "badge " + StatusBadgeClass(effective);
            int totalBallots = AdminService.CountVotedForElection(election.ElectionID);
            lblTotalVotes.Text = totalBallots.ToString(CultureInfo.InvariantCulture);

            BindParticipation(election, totalBallots);
            LoadResultPresentation(election.ElectionID);
            // Use the existing summary's determination, not a new winner policy.
            _candidateLabels.Clear();
            BuildSummary(effective, totalBallots);
            DataTable positions = BuildPositionsTable();
            rptPositions.DataSource = positions;
            rptPositions.DataBind();

            pnlResults.Visible = true;
            lblMessage.Visible = false;
        }

        private void BuildSummary(string effective, int totalBallots)
        {
            bool isClosed = string.Equals(effective, ElectionService.StatusClosed, StringComparison.OrdinalIgnoreCase);

            lblSummaryTitle.Text = isClosed ? "Election Winners" : "Leading Candidates";
            lblSummaryNote.Text = isClosed
                ? "Final results based on the votes recorded for this election. Positions without votes are not shown."
                : "Voting is ongoing. These standings are provisional and no winner is declared until the election closes.";

            int electionId;
            if (int.TryParse(ddlElection.SelectedValue, out electionId) && ElectionArchiveService.IsArchived(electionId))
                lblSummaryNote.Text = "Read-only results from the saved election archive. View Election Archives for participation and historical-data notes.";

            // List<T>: bawat item ay summary ng isang position para sa results section.
            List<PositionSummary> summaries = new List<PositionSummary>();

            foreach (int positionId in _positionOrder)
            {
                // Direktang kunin ang candidate list gamit ang PositionID bilang dictionary key.
                List<DataRow> candidates = _resultsByPosition[positionId];
                DataRow positionRow = candidates[0];
                int positionTotal = 0;
                int highest = 0;

                foreach (DataRow row in candidates)
                {
                    int votes = Convert.ToInt32(row["VoteCount"]);
                    positionTotal += votes;
                    if (votes > highest)
                    {
                        highest = votes;
                    }
                }

                // position with no votes never produces a leader or a winner.
                if (highest <= 0)
                {
                    continue;
                }

                // List ang gamit dahil puwedeng higit sa isa ang may highest votes kapag tie.
                List<DataRow> leaders = new List<DataRow>();
                foreach (DataRow row in candidates)
                {
                    if (Convert.ToInt32(row["VoteCount"]) == highest)
                    {
                        leaders.Add(row);
                    }
                }

                // for tied candidates.
                leaders.Sort(delegate(DataRow left, DataRow right)
                {
                    return string.Compare(Convert.ToString(left["CandidateName"]),
                        Convert.ToString(right["CandidateName"]), StringComparison.CurrentCultureIgnoreCase);
                });

                bool isTie = leaders.Count > 1;
                string resultLabel = isClosed ? (isTie ? "Tie" : "Winner") : (isTie ? "Tied lead" : "Leading");
                string resultClass = isClosed ? (isTie ? "badge-tie" : "badge-winner") : "badge-leading";

                DataTable leaderTable = new DataTable();
                leaderTable.Columns.Add("CandidateName", typeof(string));
                leaderTable.Columns.Add("PartyName", typeof(string));
                leaderTable.Columns.Add("VotesText", typeof(string));
                leaderTable.Columns.Add("VotesUnit", typeof(string));
                leaderTable.Columns.Add("PercentText", typeof(string));
                leaderTable.Columns.Add("ResultLabel", typeof(string));
                leaderTable.Columns.Add("ResultClass", typeof(string));

                foreach (DataRow row in leaders)
                {
                    _candidateLabels[Convert.ToInt32(row["CandidateID"])] = resultLabel;
                    int votes = Convert.ToInt32(row["VoteCount"]);
                    double percent = positionTotal > 0 ? (votes * 100.0) / positionTotal : 0;

                    DataRow leader = leaderTable.NewRow();
                    leader["CandidateName"] = Convert.ToString(row["CandidateName"]);
                    leader["PartyName"] = row["PartyName"];
                    leader["VotesText"] = votes.ToString(CultureInfo.InvariantCulture);
                    leader["VotesUnit"] = votes == 1 ? " vote" : " votes";
                    leader["PercentText"] = percent.ToString("0.0", CultureInfo.InvariantCulture) + "%";
                    leader["ResultLabel"] = resultLabel;
                    leader["ResultClass"] = resultClass;
                    leaderTable.Rows.Add(leader);
                }

                PositionSummary summary = new PositionSummary();
                summary.PositionName = Convert.ToString(positionRow["PositionName"]);
                summary.TotalText = positionTotal.ToString(CultureInfo.InvariantCulture)
                    + (positionTotal == 1 ? " vote" : " votes");
                summary.TieNote = isTie
                    ? "Tie: " + leaders.Count.ToString(CultureInfo.InvariantCulture)
                        + " candidates share the highest vote count."
                    : string.Empty;
                summary.Leaders = leaderTable;
                summaries.Add(summary);
            }

            if (summaries.Count > 0)
            {
                pnlSummaryEmpty.Visible = false;
                rptSummary.Visible = true;
                rptSummary.DataSource = summaries;
                rptSummary.DataBind();
            }
            else
            {
                rptSummary.Visible = false;
                rptSummary.DataSource = null;
                rptSummary.DataBind();
                pnlSummaryEmpty.Visible = true;
                lblSummaryEmpty.Text = isClosed
                    ? (totalBallots > 0
                        ? "No winners can be declared. No position recorded any votes."
                        : "No election winners yet. No votes were recorded for this election.")
                    : "No leading candidates yet. Votes will appear here once students start voting.";
            }

            pnlSummary.Visible = true;
        }

        protected void rptSummary_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (e.Item.ItemType != ListItemType.Item && e.Item.ItemType != ListItemType.AlternatingItem)
            {
                return;
            }

            PositionSummary summary = e.Item.DataItem as PositionSummary;
            Repeater rptSummaryLeaders = (Repeater)e.Item.FindControl("rptSummaryLeaders");
            if (summary == null || rptSummaryLeaders == null)
            {
                return;
            }

            rptSummaryLeaders.DataSource = summary.Leaders;
            rptSummaryLeaders.DataBind();
        }

        private void GroupResultsByPosition(DataTable results)
        {
            // alisin ang dating groups/order para walang mahalong results ng previous election.
            _resultsByPosition.Clear();
            _positionOrder.Clear();
            foreach (DataRow row in results.Rows)
            {
                int positionId = Convert.ToInt32(row["PositionID"]);
                List<DataRow> candidates;
                // Kapag wala pang group ang position, gumawa ng list at i-register sa dictionary.
                if (!_resultsByPosition.TryGetValue(positionId, out candidates))
                {
                    candidates = new List<DataRow>();
                    _resultsByPosition.Add(positionId, candidates);
                    _positionOrder.Add(positionId);
                }
                // Ilagay ang candidate-result row sa list ng tamang position.
                candidates.Add(row);
            }
        }

        private DataTable BuildPositionsTable()
        {
            DataTable positions = new DataTable();
            positions.Columns.Add("PositionID", typeof(int));
            positions.Columns.Add("PositionName", typeof(string));
            positions.Columns.Add("TotalText", typeof(string));
            positions.Columns.Add("SelectionNote", typeof(string));

            foreach (int positionId in _positionOrder)
            {
                // Sundin ang saved order; kunin sa first row ang pangalan ng position.
                DataRow row = _resultsByPosition[positionId][0];
                DataRow newRow = positions.NewRow();
                newRow["PositionID"] = positionId;
                newRow["PositionName"] = Convert.ToString(row["PositionName"]);
                int total = 0;
                foreach (DataRow candidate in _resultsByPosition[positionId]) total += Convert.ToInt32(candidate["VoteCount"]);
                newRow["TotalText"] = total.ToString("N0", CultureInfo.InvariantCulture);
                int limit;
                newRow["SelectionNote"] = _selectionLimits.TryGetValue(positionId, out limit) && limit > 1
                    ? "Vote share · up to " + limit.ToString(CultureInfo.InvariantCulture) + " selections per ballot"
                    : "Share of votes recorded for this position";
                positions.Rows.Add(newRow);
            }
            return positions;
        }

        protected void rptPositions_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (e.Item.ItemType != ListItemType.Item && e.Item.ItemType != ListItemType.AlternatingItem)
            {
                return;
            }

            Repeater rptCandidateRows = (Repeater)e.Item.FindControl("rptCandidateRows");
            if (rptCandidateRows == null || _results == null)
            {
                return;
            }

            DataRowView view = e.Item.DataItem as DataRowView;
            if (view == null)
            {
                return;
            }

            int positionId = Convert.ToInt32(view["PositionID"]);

            DataTable filtered = _results.Clone();
            List<DataRow> candidates;
            // Kunin lang ang group ng position na ito; hindi na i-scan ang buong results table.
            if (_resultsByPosition.TryGetValue(positionId, out candidates))
            {
                foreach (DataRow row in candidates)
                {
                    filtered.Rows.Add(row.ItemArray);
                }
            }

            AddCandidatePresentation(filtered);
            rptCandidateRows.DataSource = filtered;
            rptCandidateRows.DataBind();
        }

        private void BindParticipation(Election election, int totalBallots)
        {
            SelectedElectionPeriod = election.StartDateTime.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture)
                + " – " + election.EndDateTime.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture);
            TurnoutText = EligibleText = NotVotedText = "Unavailable";
            TurnoutWidth = "0";
            ParticipationValueClass = "result-stat-unavailable";

            bool archived = ElectionArchiveService.IsArchived(election.ElectionID);
            ParticipationNote = archived ? "Read-only archived results. Historical eligibility is unavailable."
                : "Historical eligibility is unavailable; today's student registry is not substituted.";
            if (archived)
            {
                DataTable archive = ElectionArchiveService.GetById(election.ElectionID);
                if (archive.Rows.Count == 0) return;
                DataRow row = archive.Rows[0];
                // Keep sealed archive totals, including explicitly unknown eligibility.
                lblTotalVotes.Text = Convert.ToInt32(row["TotalVoted"]).ToString("N0", CultureInfo.InvariantCulture);
                if (row["EligibilityCapturedAt"] == DBNull.Value || row["TotalEligible"] == DBNull.Value
                    || row["TotalNotVoted"] == DBNull.Value || row["ParticipationPercentage"] == DBNull.Value) return;
                EligibleText = Convert.ToInt32(row["TotalEligible"]).ToString("N0", CultureInfo.InvariantCulture);
                NotVotedText = Convert.ToInt32(row["TotalNotVoted"]).ToString("N0", CultureInfo.InvariantCulture);
                double percent = Convert.ToDouble(row["ParticipationPercentage"], CultureInfo.InvariantCulture);
                TurnoutText = percent.ToString("0.0", CultureInfo.InvariantCulture) + "%";
                TurnoutWidth = Math.Max(0, Math.Min(100, percent)).ToString("0.0", CultureInfo.InvariantCulture);
                ParticipationNote = "Read-only archived results. Participation uses the saved eligibility roster and ballot totals.";
            }
            else
            {
                ElectionParticipation participation = AdminService.GetElectionParticipation(election.ElectionID);
                // The service's live fallback is useful on the dashboard, but cannot
                // establish historical eligibility here. Also reject incomplete cohorts.
                if (!participation.UsesCapturedEligibility || participation.Voted != totalBallots) return;
                EligibleText = participation.TotalEligible.ToString("N0", CultureInfo.InvariantCulture);
                NotVotedText = participation.NotYetVoted.ToString("N0", CultureInfo.InvariantCulture);
                TurnoutText = participation.Percentage.ToString("0.0", CultureInfo.InvariantCulture) + "%";
                TurnoutWidth = Math.Max(0, Math.Min(100, participation.Percentage)).ToString("0.0", CultureInfo.InvariantCulture);
                ParticipationNote = "Participation uses the eligibility roster captured for this election.";
            }
            ParticipationValueClass = string.Empty;
        }

        private void LoadResultPresentation(int electionId)
        {
            _candidatePhotos.Clear();
            _selectionLimits.Clear();
            // Photos only: archived names, parties, vote counts and outcomes stay
            // sourced from the original results snapshot, never today's candidate data.
            foreach (Candidate candidate in ElectionService.GetCandidates(electionId, false))
                _candidatePhotos[candidate.CandidateID] = ResultPhotoUrl(candidate.PhotoPath);
            // Selection limits were not captured in historical result snapshots.
            if (!ElectionArchiveService.IsArchived(electionId))
                foreach (Position position in ElectionService.GetElectionPositions(electionId))
                    _selectionLimits[position.PositionID] = position.MaxVotes;
        }

        private void AddCandidatePresentation(DataTable candidates)
        {
            foreach (string name in new[] { "Initials", "PhotoUrl", "PercentText", "VotesText", "ResultLabel", "HighlightClass" })
                candidates.Columns.Add(name, typeof(string));
            int total = 0;
            foreach (DataRow row in candidates.Rows) total += Convert.ToInt32(row["VoteCount"]);
            foreach (DataRow row in candidates.Rows)
            {
                int candidateId = Convert.ToInt32(row["CandidateID"]);
                int votes = Convert.ToInt32(row["VoteCount"]);
                string label, photo;
                _candidateLabels.TryGetValue(candidateId, out label);
                _candidatePhotos.TryGetValue(candidateId, out photo);
                row["Initials"] = CandidateInitials(Convert.ToString(row["CandidateName"]));
                row["PhotoUrl"] = photo ?? string.Empty;
                // Preserve the original table's percentage: votes / position votes,
                // not votes / ballots. Multiple selections do not invent abstentions.
                double percent = total > 0 ? (votes / (double)total) * 100 : 0;
                row["PercentText"] = percent.ToString("0.0", CultureInfo.InvariantCulture);
                row["VotesText"] = votes.ToString("N0", CultureInfo.InvariantCulture);
                row["ResultLabel"] = label == "Leading" ? "Leading Candidate" : label ?? string.Empty;
                row["HighlightClass"] = string.IsNullOrEmpty(label) ? string.Empty : "result-candidate-leading";
            }
        }

        private string ResultPhotoUrl(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string path = value.Trim().Replace('\\', '/');
            if (path.StartsWith("Uploads/", StringComparison.OrdinalIgnoreCase)) path = "~/" + path;
            if (!path.StartsWith("~/", StringComparison.Ordinal) || path.Contains("..")) return string.Empty;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension != ".jpg" && extension != ".jpeg" && extension != ".png" && extension != ".gif" && extension != ".bmp") return string.Empty;
            return ResolveUrl(path);
        }

        private static string CandidateInitials(string name)
        {
            string[] words = (name ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "?";
            return (StringInfo.GetNextTextElement(words[0])
                + (words.Length > 1 ? StringInfo.GetNextTextElement(words[words.Length - 1]) : string.Empty)).ToUpperInvariant();
        }

        protected string ResultIcon(string name)
        {
            // Static names only; reuse the existing icon library unchanged.
            return "<svg class=\"result-icon\" aria-hidden=\"true\" focusable=\"false\"><use href=\"../Content/PositionIcons.svg#" + name + "\"></use></svg>";
        }

        protected string PartyDisplay(object value)
        {
            if (value == null || value == DBNull.Value)
            {
                return "-";
            }
            string party = Convert.ToString(value);
            return string.IsNullOrWhiteSpace(party) ? "-" : party;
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

        private void LoadElectionDropdown()
        {
            ddlElection.DataSource = CandidateService.GetElectionsForDropdown();
            ddlElection.DataTextField = "Display";
            ddlElection.DataValueField = "ElectionID";
            ddlElection.DataBind();
            ddlElection.Items.Insert(0, new ListItem("-- Select an election --", "0"));
            ddlElection.SelectedIndex = 0;
        }

        private void ShowMessage(string message, bool isError)
        {
            lblMessage.Text = message;
            lblMessage.CssClass = isError ? "message message-error" : "message message-info";
            lblMessage.Visible = true;
        }
    }
}
