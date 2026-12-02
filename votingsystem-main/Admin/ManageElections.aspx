<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="ManageElections.aspx.cs" Inherits="STIVotingSystem.Admin.ManageElections" %>
<%@ Register Src="~/Controls/AdminSidebar.ascx" TagPrefix="uc" TagName="AdminSidebar" %>
<%@ Register Src="~/Controls/AdminHeader.ascx" TagPrefix="uc" TagName="AdminHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Manage Elections | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
    <link href="../Content/Admin.css?v=20261201-sidebar-1" rel="stylesheet" />
    <link href="../Content/AdminTheme.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/ManageElections.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/AdminHeader.css?v=20261126-1" rel="stylesheet" />
</head>
<body class="admin-portal admin-manage-elections">
    <form id="form1" runat="server">
        <div class="admin-layout">

            <uc:AdminSidebar runat="server" />

            <main class="admin-main">
            <uc:AdminHeader runat="server" SearchMode="elections" SearchSubject="elections" SearchId="adminQuickSearch" HelpId="adminHeaderHelp"
                HelpText="Quick search filters the featured election and election records by title, dates, results rule, or status. Clear the field to restore all records. Use the existing Create, Edit, Open, Close, and View Archive actions to manage elections." />
            <div class="elections-workspace">
                <header class="page-head">
                    <div class="elections-heading">
                        <h1 class="page-title">Manage Elections</h1>
                        <p class="elections-subtitle">Create, open, close, and archive elections.</p>
                    </div>
                    <div class="page-actions">
                        <a href="ManageElections.aspx" class="btn btn-secondary btn-sm">Refresh</a>
                        <button id="btnCreateElection" type="button" class="btn btn-sm" aria-haspopup="dialog" aria-controls="electionModal">+ Create New Election</button>
                    </div>
                </header>

                <div id="electionPageMessage">
                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />
                </div>

                <section class="featured-election" aria-label="Current active election">
                <% if (FeaturedElection != null) { %>
                    <div class="featured-election-content">
                        <div class="featured-election-details">
                            <span class="election-status election-status-open featured-status">Active Election</span>
                            <h2 class="featured-election-title"><%: FeaturedElection.ElectionTitle %></h2>
                            <dl class="election-period">
                                <div>
                                    <dt>Starts</dt>
                                    <dd><time datetime="<%: FeaturedElection.StartDateTime.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) %>"><%: FeaturedElection.StartDateTime.ToString("MMM d, yyyy · h:mm tt", System.Globalization.CultureInfo.InvariantCulture) %></time></dd>
                                </div>
                                <div>
                                    <dt>Ends</dt>
                                    <dd><time datetime="<%: FeaturedElection.EndDateTime.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) %>"><%: FeaturedElection.EndDateTime.ToString("MMM d, yyyy · h:mm tt", System.Globalization.CultureInfo.InvariantCulture) %></time></dd>
                                </div>
                            </dl>
                        </div>
                        <div class="election-turnout" aria-label="Voting Progress">
                            <div class="turnout-ring">
                                <svg viewBox="0 0 76 76" aria-hidden="true" focusable="false">
                                    <circle class="turnout-ring-track" cx="38" cy="38" r="31" />
                                    <circle class="turnout-ring-value" cx="38" cy="38" r="31" pathLength="100" stroke-dasharray="<%: FeaturedPercentage %> 100" />
                                </svg>
                                <span class="turnout-percentage"><%: FeaturedPercentage %>%</span>
                            </div>
                            <div class="turnout-details">
                                <h3>Voting Progress</h3>
                                <p class="turnout-count"><strong><%: FeaturedParticipation.Voted.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) %></strong> <span>/ <%: FeaturedParticipation.TotalEligible.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) %></span></p>
                                <p class="turnout-caption">eligible students have voted</p>
                            </div>
                        </div>
                    </div>
                    <progress class="election-progress-bar" value="<%: FeaturedPercentage %>" max="100" aria-label="Students who have voted"><%: FeaturedPercentage %>%</progress>
                    <p class="eligibility-note"><%: FeaturedParticipation.UsesCapturedEligibility ? "Eligible voters frozen at first Open." : "Eligibility based on currently active students; no frozen roster is available." %></p>
                <% } else { %>
                    <div class="election-empty-state">
                        <span class="election-empty-icon" aria-hidden="true">
                            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><rect x="3" y="5" width="18" height="16" rx="2" /><path d="M7 3v4m10-4v4M3 11h18m-12 5h6" /></svg>
                        </span>
                        <div>
                            <h2>No Active Election</h2>
                            <p>No election is currently open for voting.</p>
                        </div>
                    </div>
                <% } %>
                </section>

                <section class="election-records" aria-labelledby="electionRecordsTitle">
                <div class="election-records-heading">
                    <h2 id="electionRecordsTitle">Election Archives &amp; Auditing</h2>
                    <p class="elections-subtitle">View and manage election records and archives.</p>
                </div>
                <div class="table-wrap" role="region" aria-label="Election records" tabindex="0">
                <asp:GridView ID="gvElections" runat="server" AutoGenerateColumns="false" CssClass="grid"
                              OnRowCommand="gvElections_RowCommand" EmptyDataText="No elections yet.">
                    <Columns>
                        <asp:BoundField DataField="ElectionID" HeaderText="ID" />
                        <asp:BoundField DataField="ElectionTitle" HeaderText="Title" />
                        <asp:BoundField DataField="StartDateTime" HeaderText="Starts" />
                        <asp:BoundField DataField="EndDateTime" HeaderText="Ends" />
                        <asp:BoundField DataField="Rule" HeaderText="Results" />
                        <asp:TemplateField HeaderText="Status">
                            <ItemTemplate>
                                <span class='election-status <%# ElectionStatusClass(Eval("Effective")) %>'><%#: Eval("Effective") %></span>
                            </ItemTemplate>
                        </asp:TemplateField>
                        <asp:TemplateField HeaderText="Actions">
                            <ItemTemplate>
                                <asp:Button ID="btnEdit" runat="server" Text="Edit" CommandName="EditRow"
                                            CommandArgument='<%# Eval("ElectionID") %>' Visible='<%# !(bool)Eval("Archived") %>' CssClass="btn btn-sm btn-secondary" />
                                <asp:Button ID="btnOpen" runat="server" Text="Open" CommandName="Open"
                                            CommandArgument='<%# Eval("ElectionID") %>' Visible='<%# !(bool)Eval("Archived") %>' CssClass="btn btn-sm btn-success" />
                                <asp:Button ID="btnClose" runat="server" Text="Close" CommandName="Close"
                                            CommandArgument='<%# Eval("ElectionID") %>' Visible='<%# !(bool)Eval("Archived") %>' CssClass="btn btn-sm btn-danger" />
                                <asp:HyperLink ID="lnkArchive" runat="server" Text="View Archive" CssClass="btn btn-sm btn-secondary"
                                    Visible='<%# (bool)Eval("Archived") %>'
                                    NavigateUrl='<%# "ElectionArchives.aspx?electionId=" + Eval("ElectionID") %>' />
                            </ItemTemplate>
                        </asp:TemplateField>
                    </Columns>
                </asp:GridView>
                </div>
                <p class="muted election-list-note">First Open freezes the active-student voter list when the archive migration is installed. Closing is final, even during a local automatic-archiving pause. When automatic archiving is enabled, expired elections are archived on the next page request, not by a background timer.</p>
                </section>
            </div>

            <dialog id="electionModal" class="student-modal election-modal" aria-labelledby="<%= lblFormTitle.ClientID %>">
                <div class="student-modal-head">
                    <h2 class="modal-title"><asp:Label ID="lblFormTitle" runat="server" Text="Create Election" /></h2>
                    <button id="btnCloseElectionModal" type="button" class="student-modal-close" aria-label="Close election form">&times;</button>
                </div>
                <div class="student-modal-body">
                    <div id="electionModalMessage"></div>
                    <div class="admin-form-grid">
                        <div class="field field-wide">
                            <label for="txtTitle">Election Title</label>
                            <asp:TextBox ID="txtTitle" runat="server" MaxLength="200" CssClass="form-control" />
                        </div>
                        <div class="field">
                            <label for="txtStart">Start Date / Time</label>
                            <asp:TextBox ID="txtStart" runat="server" TextMode="DateTimeLocal" CssClass="form-control" />
                        </div>
                        <div class="field">
                            <label for="txtEnd">End Date / Time</label>
                            <asp:TextBox ID="txtEnd" runat="server" TextMode="DateTimeLocal" CssClass="form-control" />
                        </div>
                        <div class="field field-wide">
                            <label for="ddlResultRule">Result Release Rule</label>
                            <asp:DropDownList ID="ddlResultRule" runat="server" CssClass="form-control">
                                <asp:ListItem Value="AfterClose" Text="After the election closes" Selected="True" />
                                <asp:ListItem Value="Live" Text="Live (as voting happens)" />
                            </asp:DropDownList>
                        </div>
                    </div>
                    <asp:HiddenField ID="hdnElectionID" runat="server" Value="0" />
                </div>
                <div class="student-modal-foot">
                    <button id="btnCancelCreateElection" type="button" class="btn btn-secondary" <%= btnCancelEdit.Visible ? "hidden" : string.Empty %>>Cancel</button>
                    <asp:Button ID="btnCancelEdit" runat="server" Text="Cancel" CssClass="btn btn-secondary"
                                Visible="false" OnClick="btnCancelEdit_Click" />
                    <asp:Button ID="btnSaveElection" runat="server" Text="Create Election" CssClass="btn"
                                OnClick="btnSaveElection_Click" />
                </div>
            </dialog>
            </main>
        </div>
        <script>
            (function () {
                var modal = document.getElementById('electionModal');
                var createButton = document.getElementById('btnCreateElection');
                var title = document.getElementById('<%= txtTitle.ClientID %>');
                var message = document.getElementById('<%= lblMessage.ClientID %>');
                var cancelEdit = document.getElementById('<%= btnCancelEdit.ClientID %>');

                function openModal() {
                    modal.showModal();
                    document.body.classList.add('election-modal-open');
                    title.focus();
                }

                function dismissModal() {
                    modal.close();
                    document.body.classList.remove('election-modal-open');
                    createButton.focus();
                    if (cancelEdit) cancelEdit.click();
                }

                createButton.addEventListener('click', function () {
                    title.value = '';
                    document.getElementById('<%= txtStart.ClientID %>').value = '';
                    document.getElementById('<%= txtEnd.ClientID %>').value = '';
                    document.getElementById('<%= ddlResultRule.ClientID %>').selectedIndex = 0;
                    if (message) message.hidden = true;
                    openModal();
                });
                document.getElementById('btnCloseElectionModal').addEventListener('click', dismissModal);
                document.getElementById('btnCancelCreateElection').addEventListener('click', dismissModal);
                modal.addEventListener('cancel', function (event) {
                    event.preventDefault();
                    dismissModal();
                });
                // The table now precedes the form: Enter must save, not trigger a row action.
                modal.addEventListener('keydown', function (event) {
                    if (event.key === 'Enter' && event.target.tagName === 'INPUT') {
                        event.preventDefault();
                        document.getElementById('<%= btnSaveElection.ClientID %>').click();
                    }
                });

                if (<%= IsElectionModalOpen ? "true" : "false" %>) {
                    if (message) document.getElementById('electionModalMessage').appendChild(message);
                    openModal();
                }
            })();
        </script>
    </form>
</body>
</html>
