<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Dashboard.aspx.cs" Inherits="STIVotingSystem.StudentPages.Dashboard" %>
<%@ Register Src="~/Controls/SiteHeader.ascx" TagPrefix="uc" TagName="SiteHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Voting Dashboard | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
    <script src="../Content/PartialVoting.js?v=20261120-1" defer></script>
</head>
<body class="student-portal">
    <form id="form1" runat="server">
        <div class="container">

            <uc:SiteHeader runat="server" />

            <nav class="pill-nav">
                <a href="Information.aspx" class="pill">Student Information</a>
                <a href="Dashboard.aspx" class="pill active">Voting Dashboard</a>
                <a href="Logout.aspx" class="pill">Log out</a>
            </nav>

            <div class="card">
                <div class="card-title"><asp:Label ID="lblStudentHeader" runat="server" /></div>

                <div class="meta-box">
                    <strong>Election:</strong> <asp:Label ID="lblElectionTitle" runat="server" /><br />
                    <strong>Election status:</strong> <span class="badge" id="spnStatus" runat="server"><asp:Label ID="lblElectionStatus" runat="server" /></span><br />
                    <strong>Your voting status:</strong> <asp:Label ID="lblVotingStatus" runat="server" />
                </div>

                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />

                <asp:Panel ID="pnlNoElection" runat="server" CssClass="message message-info" Visible="false">
                    No election is currently configured. Please check back later.
                </asp:Panel>

                <asp:Panel ID="pnlAlreadyVoted" runat="server" CssClass="message message-info" Visible="false">
                    You have already submitted your vote. You may not vote again.<br />
                    <asp:Button ID="btnBackToLogin" runat="server" Text="Return to Login" CssClass="btn section-gap" OnClick="btnBackToLogin_Click" />
                </asp:Panel>

                <asp:Panel ID="pnlVotingForm" runat="server">
                    <p class="muted">You may skip any position. Select at least one candidate across the entire ballot. Skipped positions receive no votes.</p>
                    <div id="ballotClientMessage" class="message message-error" role="alert" hidden style="display:none"></div>
                    <asp:Repeater ID="rptPositions" runat="server" OnItemDataBound="rptPositions_ItemDataBound">
                        <ItemTemplate>
                            <div class="position-block" data-ballot-position="true" data-max-votes='<%# Eval("MaxVotes") %>' data-position-name='<%#: Eval("PositionName") %>'>
                                <h3><%#: Eval("PositionName") %></h3>
                                <div class="hint"><%# MaxVotesHint((int)Eval("MaxVotes")) %></div>
                                <asp:Repeater ID="rptCandidates" runat="server">
                                    <ItemTemplate>
                                        <div class="candidate-option">
                                            <label>
                                                <input type='<%# Eval("InputType") %>'
                                                       name='<%# Eval("GroupName") %>'
                                                       value='<%# Eval("CandidateID") %>' <%# (bool)Eval("IsSelected") ? "checked=\"checked\"" : "" %> />
                                                <span class="cand-name"><%#: Eval("CandidateName") %></span>
                                                <span class="cand-meta"><%#: Eval("Meta") %></span>
                                            </label>
                                        </div>
                                    </ItemTemplate>
                                </asp:Repeater>
                                <button type="button" class="btn btn-secondary btn-sm" data-clear-position="true">Skip / Clear Selection</button>
                            </div>
                        </ItemTemplate>
                    </asp:Repeater>

                    <div class="form-actions">
                        <asp:Button ID="btnReview" runat="server" Text="Review My Vote" CssClass="btn btn-lg btn-block"
                                    OnClick="btnReview_Click" />
                    </div>
                </asp:Panel>
            </div>
        </div>
    </form>
</body>
</html>
