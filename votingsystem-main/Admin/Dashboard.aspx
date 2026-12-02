<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Dashboard.aspx.cs" Inherits="STIVotingSystem.Admin.Dashboard" %>
<%@ Register Src="~/Controls/AdminSidebar.ascx" TagPrefix="uc" TagName="AdminSidebar" %>
<%@ Register Src="~/Controls/AdminHeader.ascx" TagPrefix="uc" TagName="AdminHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Admin Dashboard | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
    <link href="../Content/Admin.css?v=20261201-sidebar-1" rel="stylesheet" />
    <link href="../Content/AdminTheme.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/AdminHeader.css?v=20261126-1" rel="stylesheet" />
    <link href="../Content/Dashboard.css?v=20261127-compact-metrics-1" rel="stylesheet" />
</head>
<body class="admin-portal admin-dashboard-page">
    <form id="form1" runat="server">
        <div class="admin-layout admin-dashboard">

            <uc:AdminSidebar runat="server" />

            <main class="admin-main">
            <uc:AdminHeader runat="server" SearchMode="dashboard" SearchSubject="dashboard" SearchId="adminQuickSearch" HelpId="adminHeaderHelp"
                HelpText="Quick search filters the displayed statistics, Voting Progress, latest election details, and academic-unit turnout. Clear the field to restore all panels. Reload the page to update the existing database-backed totals." />
            <div class="card">
                <div class="page-head dashboard-welcome">
                    <span class="dashboard-welcome-icon" aria-hidden="true"><svg class="dashboard-icon" focusable="false"><use href="../Content/PositionIcons.svg#ballot"></use></svg></span>
                    <div class="page-head-text dashboard-welcome-text">
                        <h1 class="page-title">Dashboard</h1>
                        <p class="page-description">Welcome, <asp:Label ID="lblAdminHeader" runat="server" /><%: string.IsNullOrWhiteSpace(lblAdminHeader.Text) ? "System Administrator" : "" %></p>
                        <p class="page-description">STI Student Council Voting System</p>
                    </div>
                    <span id="liveTallyAction" runat="server" class="dashboard-live-tally-action">
                        <button id="btnLiveTally" runat="server" type="submit" class="btn btn-sm dashboard-live-tally" onserverclick="btnLiveTally_ServerClick" disabled="disabled" title="No Active Election">
                            <svg class="dashboard-icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M3 17l6-6 4 4 8-10M15 5h6v6" /></svg>
                            Live Tally
                        </button>
                    </span>
                </div>

                <div class="stat-grid">
                    <div class="stat-box">
                        <div class="stat-value"><asp:Label ID="lblTotalStudents" runat="server" /></div>
                        <div class="stat-label">Registered Students</div>
                    </div>
                    <div class="stat-box">
                        <div class="stat-value"><asp:Label ID="lblVotedCount" runat="server" /></div>
                        <div class="stat-label">Voted Students<br />(Current Election)</div>
                    </div>
                    <div class="stat-box">
                        <div class="stat-value"><asp:Label ID="lblNotVotedCount" runat="server" /></div>
                        <div class="stat-label">Not Yet Voted<br />(Current Election)</div>
                    </div>
                    <div class="stat-box">
                        <div class="stat-value"><asp:Label ID="lblElectionCount" runat="server" /></div>
                        <div class="stat-label">Elections</div>
                    </div>
                    <div class="stat-box">
                        <div class="stat-value"><asp:Label ID="lblOpenElectionCount" runat="server" /></div>
                        <div class="stat-label">Open Elections</div>
                    </div>
                    <div class="stat-box">
                        <div class="stat-value"><asp:Label ID="lblCandidateCount" runat="server" /></div>
                        <div class="stat-label">Active Candidates</div>
                    </div>
                    <div class="stat-box">
                        <div class="stat-value"><asp:Label ID="lblPositionCount" runat="server" /></div>
                        <div class="stat-label">Active Positions</div>
                    </div>
                </div>

                <div class="dashboard-overview-grid">
                <section class="meta-box admin-surface dashboard-academic-turnout" aria-labelledby="academicTurnoutTitle">
                    <div class="academic-turnout-head">
                        <h2 class="section-title" id="academicTurnoutTitle">Turnout by Academic Unit</h2>
                        <div class="academic-turnout-legend eligibility-note" <%= AcademicUnitsAvailable ? "" : "hidden" %>>
                            <span><i class="academic-unit-navy" aria-hidden="true"></i> 70% or higher</span>
                            <span><i class="academic-unit-gold" aria-hidden="true"></i> Below 70%</span>
                        </div>
                    </div>
                    <p class="muted academic-turnout-source" role="status"><asp:Label ID="lblAcademicUnitSource" runat="server" /></p>
                    <div class="academic-unit-list">
                        <asp:Repeater ID="rptAcademicUnits" runat="server">
                            <ItemTemplate>
                                <div class="academic-unit-row <%# Eval("IndicatorClass") %>" data-program="<%#: Eval("Program") %>">
                                    <div class="academic-unit-heading position-selections">
                                        <strong class="academic-program-code" <%# (bool)Eval("HasProgramCode") ? "" : "hidden" %>><%#: Eval("ProgramCode") %></strong>
                                        <span class="academic-program-name dashboard-current-election <%# (bool)Eval("HasProgramCode") ? "" : "academic-program-name-only" %>" <%# string.IsNullOrEmpty(Convert.ToString(Eval("ProgramName"))) ? "hidden" : "" %>><%#: Eval("ProgramName") %></span>
                                        <span class="academic-unit-counts summary-total" title="Voted students / eligible students"><%# Eval("VotedText") %> / <%# Eval("EligibleText") %></span>
                                        <strong class="academic-unit-percent"><%# Eval("PercentText") %>%</strong>
                                    </div>
                                    <div class="academic-unit-track" role="progressbar" aria-label="<%#: string.IsNullOrEmpty(Convert.ToString(Eval("Program"))) ? "Program not recorded participation" : Convert.ToString(Eval("Program")) + " participation" %>" aria-valuemin="0" aria-valuemax="100" aria-valuenow="<%# Eval("PercentText") %>">
                                        <span style="width: <%# Eval("PercentText") %>%"></span>
                                    </div>
                                </div>
                            </ItemTemplate>
                        </asp:Repeater>
                    </div>
                </section>

                <section class="meta-box admin-surface dashboard-latest" aria-labelledby="dashboardLatestTitle">
                <h2 class="section-title" id="dashboardLatestTitle">Latest Election</h2>
                <asp:Panel ID="pnlNoElection" runat="server" CssClass="message message-info" Visible="false">
                    No election has been created yet.
                    <a href="ManageElections.aspx">Create one now.</a>
                </asp:Panel>
                    <div class="dashboard-latest-item"><strong>Title:</strong> <asp:Label ID="lblLatestTitle" runat="server" /></div>
                    <div class="dashboard-latest-item"><strong>Status:</strong> <span class="badge" id="spnLatestStatus" runat="server">
                        <asp:Label ID="lblLatestStatus" runat="server" /></span></div>
                    <div class="dashboard-latest-item"><strong>Period:</strong> <asp:Label ID="lblLatestPeriod" runat="server" /></div>
                    <div class="dashboard-latest-item"><strong>Results:</strong> <asp:Label ID="lblLatestRule" runat="server" /></div>
                </section>
                </div>

                <section class="admin-surface dashboard-progress" aria-labelledby="dashboardProgressTitle">
                    <div class="dashboard-progress-head">
                        <div class="dashboard-progress-context">
                            <h2 id="dashboardProgressTitle">Voting Progress</h2>
                            <p class="dashboard-current-election"><strong>Current Election:</strong> <asp:Label ID="lblProgressElection" runat="server" /></p>
                            <span class="<%: spnLatestStatus.Attributes["class"] %> dashboard-progress-status" <%= string.IsNullOrEmpty(lblLatestStatus.Text) ? "hidden" : "" %>><%: lblLatestStatus.Text %></span>
                        </div>
                        <div class="election-turnout">
                            <div class="turnout-ring">
                                <svg viewBox="0 0 76 76" aria-hidden="true" focusable="false">
                                    <circle class="turnout-ring-track" cx="38" cy="38" r="31" />
                                    <circle class="turnout-ring-value" cx="38" cy="38" r="31" pathLength="100" stroke-dasharray="<%: lblVotingPercentage.Text.TrimEnd('%') %> 100" />
                                </svg>
                                <span class="turnout-percentage"><asp:Label ID="lblVotingPercentage" runat="server" /></span>
                            </div>
                            <span class="dashboard-turnout-caption">Voting Progress</span>
                        </div>
                    </div>
                    <dl class="dashboard-participation">
                        <div><dt>Total Eligible Students</dt><dd><asp:Label ID="lblProgTotal" runat="server" /></dd></div>
                        <div><dt>Voted Students (Current Election)</dt><dd><asp:Label ID="lblProgVoted" runat="server" /></dd></div>
                        <div><dt>Not Yet Voted (Current Election)</dt><dd><asp:Label ID="lblProgNotVoted" runat="server" /></dd></div>
                    </dl>
                    <p class="muted"><asp:Label ID="lblEligibilitySource" runat="server" /></p>
                    <div class="progress-track" role="progressbar" aria-label="Voting Progress" aria-valuemin="0" aria-valuemax="100" aria-valuenow="<%: lblVotingPercentage.Text.TrimEnd('%') %>">
                        <div class="progress-fill" id="progressVoting" runat="server"></div>
                    </div>
                </section>

            </div>
            </main>
        </div>
    </form>
</body>
</html>
