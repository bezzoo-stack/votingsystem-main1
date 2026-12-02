<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="ManageCandidates.aspx.cs" Inherits="STIVotingSystem.Admin.ManageCandidates" %>
<%@ Register Src="~/Controls/AdminSidebar.ascx" TagPrefix="uc" TagName="AdminSidebar" %>
<%@ Register Src="~/Controls/AdminHeader.ascx" TagPrefix="uc" TagName="AdminHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Manage Candidates | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
    <link href="../Content/Admin.css?v=20261201-sidebar-1" rel="stylesheet" />
    <link href="../Content/AdminTheme.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/AdminHeader.css?v=20261126-1" rel="stylesheet" />
    <link href="../Content/ManageCandidates.css?v=20261126-3" rel="stylesheet" />
</head>
<body class="admin-portal admin-manage-candidates">
    <form id="form1" runat="server" enctype="multipart/form-data">
        <div class="admin-layout">
            <uc:AdminSidebar runat="server" />
            <main class="admin-main">
                <uc:AdminHeader runat="server" SearchMode="candidates" SearchSubject="candidates" SearchId="adminQuickSearch" HelpId="adminHeaderHelp"
                    HelpText="Quick search filters the displayed candidates by name, election, position, party, program, year, student ID, or status. Clear the field to restore all rows. Existing Save, Edit, and Enable/Disable actions are unchanged." />

                <div class="card candidates-workspace">
                    <div class="page-head candidates-page-head">
                        <div class="page-head-text">
                            <h1 class="page-title">Manage Candidates</h1>
                            <p class="page-description">Review candidate details, party affiliations, platforms, and activation status across all listed elections.</p>
                        </div>
                        <div class="page-actions">
                            <a href="ManageCandidates.aspx" class="btn btn-secondary btn-sm"><%= Icon("refresh") %> Refresh</a>
                            <button id="btnAddCandidate" type="button" class="btn btn-sm" aria-haspopup="dialog" aria-controls="candidateModal"><%= Icon("user-add") %> Register New Candidate</button>
                        </div>
                    </div>

                    <div id="candidatePageMessage">
                        <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />
                    </div>

                    <section class="candidate-metrics" aria-label="Statistics for all listed candidate records">
                        <div class="position-metric candidate-metric"><h2>Candidate Records</h2><strong><%: CandidateCount %></strong><p>All listed elections</p><span class="candidate-metric-icon"><%= Icon("badge") %></span></div>
                        <div class="position-metric candidate-metric"><h2>Represented Positions</h2><strong><%: RepresentedPositionCount %></strong><p>Positions with candidate filings</p><span class="candidate-metric-icon"><%= Icon("ballot") %></span></div>
                        <div class="position-metric candidate-metric"><h2>Parties / Groups</h2><strong><%: PartyCount %></strong><p>Distinct recorded affiliations</p><span class="candidate-metric-icon candidate-icon-gold"><%= Icon("flag") %></span></div>
                        <div class="position-metric candidate-metric"><h2>Enabled Candidates</h2><strong><%: EnabledCandidateCount %></strong><p>Record status, not election status</p><span class="candidate-metric-icon candidate-icon-green"><%= Icon("user-check") %></span></div>
                    </section>

                    <section class="candidate-registry" aria-label="Candidate records">
                        <div class="table-wrap candidate-table-wrap" role="region" aria-label="Candidates across listed elections" tabindex="0">
                            <asp:GridView ID="gvCandidates" runat="server" AutoGenerateColumns="false" CssClass="grid candidate-grid"
                                OnRowCommand="gvCandidates_RowCommand" EmptyDataText="No candidates yet. Register a candidate to add the first record.">
                                <Columns>
                                    <asp:TemplateField HeaderText="Candidate &amp; ID">
                                        <ItemTemplate>
                                            <div class="candidate-identity" data-candidate-id='<%# Eval("CandidateID") %>'>
                                                <span class="candidate-photo" title="Candidate photo">
                                                    <%= Icon("user") %>
                                                    <asp:Image ID="imgCandidate" runat="server" ImageUrl='<%# Eval("PhotoUrl") %>' AlternateText='<%# "Photo of " + Eval("CandidateName") %>'
                                                        Visible='<%# !string.IsNullOrEmpty(Convert.ToString(Eval("PhotoUrl"))) %>' loading="lazy" />
                                                </span>
                                                <div class="candidate-identity-text">
                                                    <h3 class="section-title candidate-name"><%#: Eval("CandidateName") %></h3>
                                                    <p class="candidate-student"><%#: TextOrMissing(Eval("StudentID"), "No linked student") %><span title="Candidate ID"> &middot; #<%#: Eval("CandidateID") %></span></p>
                                                    <p class="candidate-election"><%#: Eval("ElectionTitle") %></p>
                                                </div>
                                            </div>
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="Running Position">
                                        <ItemTemplate><span class="candidate-position"><%# PositionIcon(Eval("PositionName")) %><span><%#: Eval("PositionName") %></span></span></ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="Party / Group">
                                        <ItemTemplate><span class='candidate-party <%# Eval("PartyClass") %>'><%#: TextOrMissing(Eval("PartyName"), "Not specified") %></span></ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="Academic Profile">
                                        <ItemTemplate><div class="candidate-academic"><span><%#: TextOrMissing(Eval("Program"), "Program not specified") %></span><span class="candidate-year"><%#: TextOrMissing(Eval("YearLevel"), "Year not specified") %></span></div></ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="Status">
                                        <ItemTemplate><span class='badge candidate-status <%# StatusClass(Eval("Status")) %>'><%#: Eval("Status") %></span></ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="Actions">
                                        <ItemTemplate>
                                            <div class="candidate-actions">
                                                <details class="candidate-record-details">
                                                    <summary title="View platform and candidate details"><%= Icon("book") %> Details</summary>
                                                    <dl><div><dt>Candidate ID</dt><dd><%#: Eval("CandidateID") %></dd></div></dl>
                                                    <p class="candidate-platform"><%#: TextOrMissing(Eval("Platform"), "No platform provided.") %></p>
                                                </details>
                                                <asp:PlaceHolder runat="server" Visible='<%# (bool)Eval("CanEdit") %>'>
                                                    <span class="candidate-row-action"><%= Icon("edit") %><asp:Button ID="btnEdit" runat="server" Text="Edit" CommandName="EditRow"
                                                        CommandArgument='<%# Eval("CandidateID") %>' Visible='<%# (bool)Eval("CanEdit") %>' CssClass="btn btn-sm btn-secondary" /></span>
                                                    <span class="candidate-row-action"><%= Icon("power") %><asp:Button ID="btnToggle" runat="server" Text='<%# Eval("ToggleText") %>' CommandName="Toggle"
                                                        CommandArgument='<%# Eval("CandidateID") %>' Visible='<%# (bool)Eval("CanEdit") %>' CssClass="btn btn-sm btn-warning" /></span>
                                                </asp:PlaceHolder>
                                                <asp:PlaceHolder runat="server" Visible='<%# !(bool)Eval("CanEdit") %>'><span class="inspector-label candidate-readonly">Archived<br />Read-only</span></asp:PlaceHolder>
                                            </div>
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                </Columns>
                            </asp:GridView>
                        </div>
                        <div class="candidate-list-foot"><span>All listed election records</span><span>Showing <b id="candidateVisibleCount"><%: CandidateCount %></b> of <%: CandidateCount %> candidates</span></div>
                    </section>
                </div>

                <dialog id="candidateModal" class="student-modal candidate-modal" aria-labelledby="candidateFormTitle">
                    <div class="student-modal-head">
                        <h2 id="candidateFormTitle" class="modal-title"><asp:Label ID="lblFormTitle" runat="server" Text="Add Candidate" /></h2>
                        <button id="btnCloseCandidateModal" type="button" class="student-modal-close" aria-label="Close candidate form">&times;</button>
                    </div>
                    <div class="student-modal-body">
                        <div id="candidateModalMessage"></div>
                        <div class="admin-form-grid">
                            <div class="field"><label for="ddlElection">Election</label><asp:DropDownList ID="ddlElection" runat="server" AppendDataBoundItems="true" CssClass="form-control" /></div>
                            <div class="field"><label for="ddlPosition">Position</label><asp:DropDownList ID="ddlPosition" runat="server" AppendDataBoundItems="true" CssClass="form-control" /></div>
                            <div class="field field-wide"><label for="ddlStudent">Registered Student (optional)</label><asp:DropDownList ID="ddlStudent" runat="server" AppendDataBoundItems="true" CssClass="form-control" /></div>
                            <div class="field field-wide"><label for="txtName">Candidate Name</label><asp:TextBox ID="txtName" runat="server" MaxLength="150" CssClass="form-control" /></div>
                            <div class="field"><label for="txtProgram">Program / Course</label><asp:TextBox ID="txtProgram" runat="server" MaxLength="100" CssClass="form-control" /></div>
                            <div class="field"><label for="txtYearLevel">Year Level</label><asp:TextBox ID="txtYearLevel" runat="server" MaxLength="20" CssClass="form-control" /></div>
                            <div class="field"><label for="txtParty">Party / Group</label><asp:TextBox ID="txtParty" runat="server" MaxLength="100" CssClass="form-control" /></div>
                            <div class="field"><label for="fuPhoto">Candidate Photo (optional)</label><asp:FileUpload ID="fuPhoto" runat="server" CssClass="form-control" accept=".jpg,.jpeg,.png,.gif,.bmp" /><span class="field-hint">JPG, PNG, GIF or BMP, up to 5 MB. Editing without a new file keeps the existing photo.</span></div>
                            <div class="field field-wide"><label for="txtPlatform">Platform / Statement</label><asp:TextBox ID="txtPlatform" runat="server" TextMode="MultiLine" Rows="3" MaxLength="2000" CssClass="form-control" /></div>
                        </div>
                        <div class="form-row"><asp:CheckBox ID="chkActive" runat="server" Text="Active (shown on ballot)" Checked="true" /></div>
                        <asp:HiddenField ID="hdnCandidateID" runat="server" Value="0" />
                    </div>
                    <div class="student-modal-foot">
                        <button id="btnCancelAddCandidate" type="button" class="btn btn-secondary" <%= btnCancelEdit.Visible ? "hidden" : string.Empty %>>Cancel</button>
                        <asp:Button ID="btnCancelEdit" runat="server" Text="Cancel Edit" CssClass="btn btn-secondary" Visible="false" OnClick="btnCancelEdit_Click" />
                        <asp:Button ID="btnSaveCandidate" runat="server" Text="Save Candidate" CssClass="btn" OnClick="btnSaveCandidate_Click" />
                    </div>
                </dialog>
            </main>
        </div>
        <script>window.candidateModalOpen = <%= IsCandidateModalOpen ? "true" : "false" %>;</script>
        <script src="../Content/ManageCandidates.js?v=20261126-3" defer></script>
    </form>
</body>
</html>
