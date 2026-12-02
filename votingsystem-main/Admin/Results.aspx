<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Results.aspx.cs" Inherits="STIVotingSystem.Admin.Results" %>
<%@ Register Src="~/Controls/AdminSidebar.ascx" TagPrefix="uc" TagName="AdminSidebar" %>
<%@ Register Src="~/Controls/AdminHeader.ascx" TagPrefix="uc" TagName="AdminHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Election Results | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
    <link href="../Content/Admin.css?v=20261201-sidebar-1" rel="stylesheet" />
    <link href="../Content/AdminTheme.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/AdminHeader.css?v=20261126-1" rel="stylesheet" />
    <link href="../Content/Results.css?v=20261126-compact-1" rel="stylesheet" />
</head>
<body class="admin-portal admin-results">
    <form id="form1" runat="server">
        <div class="admin-layout">

            <uc:AdminSidebar runat="server" />

            <main class="admin-main">
            <uc:AdminHeader runat="server" SearchMode="results" SearchSubject="results" SearchId="adminQuickSearch" HelpId="adminHeaderHelp"
                HelpText="Select an election and choose View Results first. Quick search filters its displayed candidates, parties, positions, and summary entries without recalculating vote totals or shares. The gold header always identifies the system current election, not a historical election selected below." />
            <div class="card">
                <div class="page-head">
                    <h1 class="page-title">Election Results</h1>
                    <a href="Results.aspx" id="lnkRefreshResults" class="btn btn-secondary btn-sm">Refresh</a>
                </div>

                <div class="filter-bar admin-surface">
                    <div class="filter-field">
                        <label for="ddlElection">Select Election</label>
                        <asp:DropDownList ID="ddlElection" runat="server" AppendDataBoundItems="true" CssClass="form-control">
                            <asp:ListItem Value="0" Text="-- Select an election --" />
                        </asp:DropDownList>
                    </div>
                    <asp:Button ID="btnViewResults" runat="server" Text="View Results" CssClass="btn"
                                OnClick="btnViewResults_Click" />
                </div>

                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />

                <asp:Panel ID="pnlResults" runat="server" Visible="false">
                    <div class="results-election-summary">
                        <span class="badge" id="spnStatus" runat="server"><asp:Label ID="lblStatus" runat="server" /></span>
                        <h2 class="featured-election-title"><asp:Label ID="lblElectionTitle" runat="server" /></h2>
                        <p class="page-description"><%: SelectedElectionPeriod %></p>
                        <p class="eligibility-note"><%: ParticipationNote %></p>
                    </div>

                    <section class="results-statistics" aria-label="Selected election participation">
                        <article class="result-stat position-metric">
                            <div class="result-stat-head"><h2>Total Ballots Counted</h2><%= ResultIcon("ballot") %></div>
                            <strong><asp:Label ID="lblTotalVotes" runat="server" /></strong>
                            <p>Recorded ballots</p>
                        </article>
                        <article class="result-stat position-metric">
                            <div class="result-stat-head"><h2>Voter Turnout</h2><%= ResultIcon("users") %></div>
                            <strong class="<%: ParticipationValueClass %>"><%: TurnoutText %></strong>
                            <div class="result-turnout-track" aria-hidden="true"><span style="width: <%: TurnoutWidth %>%"></span></div>
                        </article>
                        <article class="result-stat position-metric">
                            <div class="result-stat-head"><h2>Eligible Voters</h2><%= ResultIcon("badge") %></div>
                            <strong class="<%: ParticipationValueClass %>"><%: EligibleText %></strong>
                            <p><%: EligibleText == "Unavailable" ? "Roster unavailable" : "Captured roster" %></p>
                        </article>
                        <article class="result-stat position-metric">
                            <div class="result-stat-head"><h2>Did Not Vote</h2><%= ResultIcon("user") %></div>
                            <strong class="<%: ParticipationValueClass %>"><%: NotVotedText %></strong>
                            <p><%: NotVotedText == "Unavailable" ? "Roster unavailable" : "No recorded ballot" %></p>
                        </article>
                    </section>

                    <div class="results-position-list">
                    <asp:Repeater ID="rptPositions" runat="server" OnItemDataBound="rptPositions_ItemDataBound">
                        <ItemTemplate>
                            <section class="position-block result-position" data-position-id="<%# Eval("PositionID") %>">
                                <div class="result-position-head">
                                    <span class="result-position-number"><%# Container.ItemIndex + 1 %></span>
                                    <div class="result-position-heading"><h3><%#: Eval("PositionName") %></h3><p class="dashboard-current-election"><%#: Eval("SelectionNote") %></p></div>
                                    <span class="summary-total result-position-total">Total: <b><%# Eval("TotalText") %></b> votes</span>
                                </div>
                                <div class="result-candidates">
                                    <asp:Repeater ID="rptCandidateRows" runat="server">
                                        <ItemTemplate>
                                            <article class='result-candidate <%# Eval("HighlightClass") %>' data-candidate-id='<%# Eval("CandidateID") %>' data-votes='<%# Eval("VoteCount") %>'>
                                                <div class="result-candidate-main">
                                                    <span class="result-photo" aria-hidden="true"><span><%#: Eval("Initials") %></span><img src="<%#: Eval("PhotoUrl") %>" alt="" loading="lazy" <%# string.IsNullOrEmpty(Convert.ToString(Eval("PhotoUrl"))) ? "hidden" : "" %> /></span>
                                                    <div class="result-identity"><div class="result-name-line"><h4 class="summary-name"><%#: Eval("CandidateName") %></h4><span class="badge result-outcome" <%# string.IsNullOrEmpty(Convert.ToString(Eval("ResultLabel"))) ? "hidden" : "" %>><%#: Eval("ResultLabel") %></span></div><p class="dashboard-current-election result-party"><%#: PartyDisplay(Eval("PartyName")) %></p></div>
                                                    <div class="result-vote-metrics position-metric"><strong><%# Eval("PercentText") %>%</strong><span class="turnout-caption"><%# Eval("VotesText") %> <%# Convert.ToInt32(Eval("VoteCount")) == 1 ? "vote" : "votes" %></span></div>
                                                </div>
                                                <div class="result-vote-track" aria-hidden="true"><span style="width: <%# Eval("PercentText") %>%"></span></div>
                                            </article>
                                        </ItemTemplate>
                                    </asp:Repeater>
                                </div>
                            </section>
                        </ItemTemplate>
                    </asp:Repeater>
                    </div>

                    <asp:Panel ID="pnlSummary" runat="server" CssClass="results-summary" Visible="false">
                        <div class="summary-head">
                            <h2 class="summary-title"><asp:Label ID="lblSummaryTitle" runat="server" /></h2>
                            <asp:Label ID="lblSummaryNote" runat="server" CssClass="summary-note" />
                        </div>

                        <asp:Panel ID="pnlSummaryEmpty" runat="server" CssClass="summary-empty" Visible="false">
                            <asp:Label ID="lblSummaryEmpty" runat="server" />
                        </asp:Panel>

                        <asp:Repeater ID="rptSummary" runat="server" OnItemDataBound="rptSummary_ItemDataBound">
                            <ItemTemplate>
                                <div class="summary-group">
                                    <div class="summary-group-head">
                                        <span class="summary-position"><%#: Eval("PositionName") %></span>
                                        <span class="summary-total"><%# Eval("TotalText") %></span>
                                    </div>
                                    <asp:Repeater ID="rptSummaryLeaders" runat="server">
                                        <ItemTemplate>
                                            <div class="summary-item">
                                                <div class="summary-person">
                                                    <span class="summary-name"><%#: Eval("CandidateName") %></span>
                                                    <span class="summary-party"><%#: PartyDisplay(Eval("PartyName")) %></span>
                                                </div>
                                                <div class="summary-metrics">
                                                    <span class="summary-votes"><%# Eval("VotesText") %><span class="summary-votes-unit"><%# Eval("VotesUnit") %></span></span>
                                                    <span class="summary-pct"><%# Eval("PercentText") %></span>
                                                    <span class="badge <%# Eval("ResultClass") %>"><%# Eval("ResultLabel") %></span>
                                                </div>
                                            </div>
                                        </ItemTemplate>
                                    </asp:Repeater>
                                    <p class="summary-tie"><%# Eval("TieNote") %></p>
                                </div>
                            </ItemTemplate>
                        </asp:Repeater>
                    </asp:Panel>
                </asp:Panel>
            </div>
            </main>
        </div>
    </form>
    <script src="../Content/Results.js?v=20261126-results-1" defer></script>
</body>
</html>
