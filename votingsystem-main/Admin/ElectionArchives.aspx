<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="ElectionArchives.aspx.cs" Inherits="STIVotingSystem.Admin.ElectionArchives" %>
<%@ Register Src="~/Controls/AdminSidebar.ascx" TagPrefix="uc" TagName="AdminSidebar" %>
<%@ Register Src="~/Controls/AdminHeader.ascx" TagPrefix="uc" TagName="AdminHeader" %>
<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Election Archives | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261120-archive" rel="stylesheet" />
    <link href="../Content/Admin.css?v=20261201-sidebar-1" rel="stylesheet" />
    <link href="../Content/AdminTheme.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/Results.css?v=20261126-compact-1" rel="stylesheet" />
    <link href="../Content/ElectionArchives.css?v=20261126-details-1" rel="stylesheet" />
    <link href="../Content/AdminHeader.css?v=20261126-1" rel="stylesheet" />
</head>
<body class="admin-portal admin-election-archives<%= pnlDetails.Visible ? " admin-results" : "" %>">
    <form id="form1" runat="server">
        <div class="admin-layout">
            <uc:AdminSidebar runat="server" />
            <main class="admin-main">
                <uc:AdminHeader runat="server" SearchMode="archives" SearchSubject="archives" SearchId="adminQuickSearch" HelpId="adminHeaderHelp"
                    HelpText="Quick search filters the archive list or the displayed archive's voter and result tables. Clear the field to restore all rows. View Details opens a historical record; the gold header still identifies the system current election. Searching does not change archive data or totals." />
                <div class="card">
                    <div class="page-head">
                        <h1 class="page-title">Election Archives</h1>
                        <a href="ElectionArchives.aspx" class="btn btn-secondary btn-sm">All Archives</a>
                    </div>
                    <p class="muted">Read-only election records. Deleting an archive hides it from visible election lists; its voting records and audit history are preserved. When automatic archiving is enabled, expired elections are reconciled on the next website page request, even without an admin login. Archive timestamps are UTC; election schedules and cutoffs use server local time.</p>
                    <asp:Label ID="lblAutomaticArchiving" runat="server" Visible="false" CssClass="message message-info"
                        Text="Local development: automatic archiving is paused. Viewing this page will not close or archive overdue elections. Voting deadlines still apply. Manual Close still permanently closes and archives the selected election." />
                    <asp:Label ID="lblMessage" runat="server" Visible="false" CssClass="message message-info" role="status" />

                    <asp:Panel ID="pnlList" runat="server" Visible="false">
                        <div class="table-wrap">
                            <asp:GridView ID="gvArchives" runat="server" AutoGenerateColumns="false" CssClass="grid" EmptyDataText="No archived elections yet."
                                OnRowCommand="gvArchives_RowCommand">
                                <Columns>
                                    <asp:BoundField DataField="ElectionTitle" HeaderText="Election" />
                                    <asp:BoundField DataField="StartDateTime" HeaderText="Starts" DataFormatString="{0:MMM dd, yyyy HH:mm}" />
                                    <asp:BoundField DataField="EndDateTime" HeaderText="Ends" DataFormatString="{0:MMM dd, yyyy HH:mm}" />
                                    <asp:BoundField DataField="ArchivedAtUtc" HeaderText="Archived (UTC)" DataFormatString="{0:MMM dd, yyyy HH:mm}" />
                                    <asp:BoundField DataField="TotalEligible" HeaderText="Eligible" NullDisplayText="Unavailable" />
                                    <asp:BoundField DataField="TotalVoted" HeaderText="Voted / Ballots" />
                                    <asp:BoundField DataField="TotalNotVoted" HeaderText="Did Not Vote" NullDisplayText="Unavailable" />
                                    <asp:BoundField DataField="ParticipationPercentage" HeaderText="Turnout" NullDisplayText="Unavailable" DataFormatString="{0:0.00}%" />
                                    <asp:TemplateField HeaderText="Actions">
                                        <ItemTemplate>
                                            <div class="archive-actions">
                                                <asp:HyperLink ID="lnkViewDetails" runat="server" Text="View Details" CssClass="btn btn-sm btn-secondary"
                                                    NavigateUrl='<%# "ElectionArchives.aspx?electionId=" + Eval("ElectionID") %>' />
                                                <asp:LinkButton ID="btnRequestDelete" runat="server" Text="Delete" CssClass="btn btn-sm archive-delete-button"
                                                    CommandName="RequestDelete" CommandArgument='<%# Eval("ElectionID") %>' CausesValidation="false"
                                                    Visible='<%# (bool)Eval("CanDelete") && ArchiveDeletionEnabled %>' />
                                            </div>
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                </Columns>
                            </asp:GridView>
                        </div>
                    </asp:Panel>

                    <asp:Panel ID="pnlDetails" runat="server" Visible="false">
                        <div class="results-election-summary">
                            <span class="badge badge-closed">Archived Election</span>
                            <h2 class="featured-election-title"><asp:Label ID="lblTitle" runat="server" /></h2>
                            <p class="page-description"><asp:Label ID="lblPeriod" runat="server" /></p>
                            <p class="eligibility-note archive-readonly"><%= ArchiveIcon("shield") %> Read-only historical record &middot; voting period uses server local time</p>
                        </div>
                        <asp:Label ID="lblHistoryNote" runat="server" CssClass="message message-info" />

                        <section class="results-statistics" aria-label="Archived election participation">
                            <article class="result-stat position-metric">
                                <div class="result-stat-head"><h2>Total Eligible Students</h2><%= ArchiveIcon("badge") %></div>
                                <strong class="<%: lblEligible.Text == "Unavailable" ? "result-stat-unavailable" : "" %>"><asp:Label ID="lblEligible" runat="server" /></strong>
                                <p><%: lblEligible.Text == "Unavailable" ? "Roster unavailable" : "Captured roster" %></p>
                            </article>
                            <article class="result-stat position-metric">
                                <div class="result-stat-head"><h2>Students Who Voted</h2><%= ArchiveIcon("ballot") %></div>
                                <strong class="<%: lblVoted.Text == "Unavailable" ? "result-stat-unavailable" : "" %>"><asp:Label ID="lblVoted" runat="server" /></strong>
                                <p>Total archived ballots</p>
                            </article>
                            <article class="result-stat position-metric">
                                <div class="result-stat-head"><h2>Students Who Did Not Vote</h2><%= ArchiveIcon("user") %></div>
                                <strong class="<%: lblNotVoted.Text == "Unavailable" ? "result-stat-unavailable" : "" %>"><asp:Label ID="lblNotVoted" runat="server" /></strong>
                                <p><%: lblNotVoted.Text == "Unavailable" ? "Roster unavailable" : "No recorded ballot" %></p>
                            </article>
                            <article class="result-stat position-metric">
                                <div class="result-stat-head"><h2>Participation</h2><%= ArchiveIcon("users") %></div>
                                <strong class="<%: lblParticipation.Text == "Unavailable" ? "result-stat-unavailable" : "" %>"><asp:Label ID="lblParticipation" runat="server" /></strong>
                                <div class="result-turnout-track" aria-hidden="true"><span style="width: <%: ParticipationWidth %>%"></span></div>
                            </article>
                        </section>

                        <section class="archive-information" aria-labelledby="archiveInformationTitle">
                            <h2 class="section-title" id="archiveInformationTitle"><%= ArchiveIcon("info") %> Election Information</h2>
                            <dl class="archive-information-grid election-period">
                                <div class="archive-info-item"><dt><%= ArchiveIcon("badge") %> Original Election ID</dt><dd><asp:Label ID="lblElectionID" runat="server" /></dd></div>
                                <div class="archive-info-item"><dt><%= ArchiveIcon("reorder") %> Voting Period</dt><dd class="archive-period"><span>Start: <asp:Label ID="lblStart" runat="server" /></span><span>End: <asp:Label ID="lblEnd" runat="server" /></span><small class="eligibility-note">Server local time</small></dd></div>
                                <div class="archive-info-item"><dt><%= ArchiveIcon("power") %> Original / Final Status</dt><dd><asp:Label ID="lblStatus" runat="server" CssClass="archive-status-transition" /></dd></div>
                                <div class="archive-info-item"><dt><%= ArchiveIcon("list") %> Result Release Rule</dt><dd><asp:Label ID="lblRule" runat="server" /></dd></div>
                                <div class="archive-info-item"><dt><%= ArchiveIcon("check") %> Election Closed</dt><dd><asp:Label ID="lblClosed" runat="server" /><small class="eligibility-note">Server local time</small></dd></div>
                                <div class="archive-info-item"><dt><%= ArchiveIcon("user") %> Closed By / Closure Reason</dt><dd><asp:Label ID="lblClosedBy" runat="server" /><span class="archive-info-reason"><asp:Label ID="lblCloseReason" runat="server" /></span></dd></div>
                                <div class="archive-info-item"><dt><%= ArchiveIcon("ballot") %> Archived (UTC)</dt><dd><asp:Label ID="lblArchived" runat="server" /><small class="eligibility-note">UTC</small></dd></div>
                                <div class="archive-info-item"><dt><%= ArchiveIcon("shield") %> Eligibility Cutoff</dt><dd><asp:Label ID="lblCutoff" runat="server" /><small class="eligibility-note">Server local time</small></dd></div>
                            </dl>
                        </section>

                        <p class="muted">Participation only. Individual candidate choices are never shown here.</p>
                        <h2 class="section-title">Students Who Voted</h2>
                        <div class="table-wrap">
                            <asp:GridView ID="gvVoters" runat="server" AutoGenerateColumns="false" CssClass="grid" EmptyDataText="No submitted ballots were recorded.">
                                <Columns>
                                    <asp:BoundField DataField="StudentID" HeaderText="Student ID" />
                                    <asp:BoundField DataField="FullName" HeaderText="Name" />
                                    <asp:BoundField DataField="Program" HeaderText="Program" />
                                    <asp:BoundField DataField="YearLevel" HeaderText="Year" />
                                </Columns>
                            </asp:GridView>
                        </div>
                        <h2 class="section-title">Students Who Did Not Vote</h2>
                        <asp:Label ID="lblNonVotersUnavailable" runat="server" CssClass="message message-info" Visible="false"
                            Text="Historical eligibility unavailable. A non-voter list cannot be reconstructed from today's students." />
                        <div class="table-wrap">
                            <asp:GridView ID="gvNonVoters" runat="server" AutoGenerateColumns="false" CssClass="grid" EmptyDataText="All eligible students voted, or the frozen roster was empty.">
                                <Columns>
                                    <asp:BoundField DataField="StudentID" HeaderText="Student ID" />
                                    <asp:BoundField DataField="FullName" HeaderText="Name" />
                                    <asp:BoundField DataField="Program" HeaderText="Program" />
                                    <asp:BoundField DataField="YearLevel" HeaderText="Year" />
                                </Columns>
                            </asp:GridView>
                        </div>
                        <h2 class="section-title">Final Election Results</h2>
                        <p class="muted">Existing rule: highest positive vote count per position wins; equal highest counts are a tie. Zero votes do not produce a winner. Inactive positions are retained to avoid hiding recorded votes.</p>
                        <div class="results-position-list">
                        <asp:Repeater ID="rptResults" runat="server" OnItemDataBound="rptResults_ItemDataBound">
                            <ItemTemplate>
                                <section class="position-block result-position" data-position-id="<%# Eval("PositionID") %>">
                                    <div class="result-position-head"><span class="result-position-number"><%# Container.ItemIndex + 1 %></span><div class="result-position-heading"><h3><%#: Eval("PositionName") %></h3><p class="dashboard-current-election">Share of votes recorded for this position</p></div><span class="summary-total result-position-total">Total: <b><%# Eval("TotalText") %></b> votes</span></div>
                                        <asp:GridView ID="gvPositionResults" runat="server" AutoGenerateColumns="false" CssClass="archive-result-cards" ShowHeader="false" GridLines="None" role="presentation">
                                            <Columns>
                                                <asp:TemplateField><ItemTemplate>
                                                    <article class='result-candidate <%# Eval("HighlightClass") %>' data-candidate-id='<%# Eval("CandidateID") %>' data-votes='<%# Eval("VoteCount") %>'>
                                                        <div class="result-candidate-main">
                                                            <span class="result-photo" aria-hidden="true"><span><%#: Eval("Initials") %></span></span>
                                                            <div class="result-identity"><div class="result-name-line"><h4 class="summary-name"><%#: Eval("CandidateName") %></h4><span class="badge result-outcome" <%# string.IsNullOrEmpty(Convert.ToString(Eval("ResultLabel"))) ? "hidden" : "" %>><%#: Eval("ResultLabel") %></span></div><p class="dashboard-current-election result-party"><%#: PartyDisplay(Eval("PartyName")) %></p></div>
                                                            <div class="result-vote-metrics position-metric"><strong><%# Eval("PercentText") %>%</strong><span class="turnout-caption"><%# Eval("VotesText") %> <%# Convert.ToInt32(Eval("VoteCount")) == 1 ? "vote" : "votes" %></span></div>
                                                        </div>
                                                        <div class="result-vote-track" aria-hidden="true"><span style="width: <%# Eval("PercentText") %>%"></span></div>
                                                    </article>
                                                </ItemTemplate></asp:TemplateField>
                                            </Columns>
                                        </asp:GridView>
                                </section>
                            </ItemTemplate>
                        </asp:Repeater>
                        </div>
                        <asp:Label ID="lblNoResults" runat="server" Visible="false" CssClass="message message-info" Text="No candidate results were available for this election." />
                    </asp:Panel>
                </div>

                <dialog id="archiveDeleteModal" class="student-modal archive-delete-modal" aria-labelledby="archiveDeleteTitle" aria-describedby="archiveDeleteDescription">
                    <div class="student-modal-head">
                        <h2 id="archiveDeleteTitle" class="modal-title">Delete archived election?</h2>
                        <button id="btnCloseArchiveDelete" type="button" class="student-modal-close" aria-label="Cancel archive deletion">&times;</button>
                    </div>
                    <div class="student-modal-body">
                        <asp:Label ID="lblDeleteMessage" runat="server" Visible="false" CssClass="message message-error" role="alert" />
                        <p id="archiveDeleteDescription">Delete <strong><asp:Label ID="lblDeleteElectionTitle" runat="server" /></strong> from visible election lists?</p>
                        <p class="archive-delete-note">Votes, ballots, candidates, and the archived results will remain intact. This action is recorded with your administrator identity and the deletion time.</p>
                    </div>
                    <div class="student-modal-foot">
                        <asp:Button ID="btnCancelDelete" runat="server" Text="Cancel" CssClass="btn btn-secondary" CausesValidation="false" OnClick="btnCancelDelete_Click" />
                        <asp:Button ID="btnConfirmDelete" runat="server" Text="Delete Election" CssClass="btn archive-delete-button" CausesValidation="false" OnClick="btnConfirmDelete_Click" />
                    </div>
                </dialog>
            </main>
        </div>
        <script>
            (function () {
                var modal = document.getElementById('archiveDeleteModal');
                var cancel = document.getElementById('<%= btnCancelDelete.ClientID %>');
                document.getElementById('btnCloseArchiveDelete').addEventListener('click', function () { cancel.click(); });
                modal.addEventListener('cancel', function (event) {
                    event.preventDefault();
                    cancel.click();
                });
                if (<%= IsDeleteModalOpen ? "true" : "false" %>) {
                    modal.showModal();
                    document.body.classList.add('archive-delete-modal-open');
                    cancel.focus();
                }
            })();
        </script>
    </form>
    <script src="../Content/ElectionArchiveDetails.js?v=20261126-details-1" defer></script>
</body>
</html>
