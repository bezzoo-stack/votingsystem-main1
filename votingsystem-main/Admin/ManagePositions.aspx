<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="ManagePositions.aspx.cs" Inherits="STIVotingSystem.Admin.ManagePositions" %>
<%@ Register Src="~/Controls/AdminSidebar.ascx" TagPrefix="uc" TagName="AdminSidebar" %>
<%@ Register Src="~/Controls/AdminHeader.ascx" TagPrefix="uc" TagName="AdminHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Manage Positions | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
    <link href="../Content/Admin.css?v=20261201-sidebar-1" rel="stylesheet" />
    <link href="../Content/AdminTheme.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/ManagePositions.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/AdminHeader.css?v=20261126-1" rel="stylesheet" />
    <style>
        /* Modal geometry only; fonts, colors, fields and components stay shared. */
        body.admin-manage-positions.position-modal-open { overflow: hidden; }
        .admin-manage-positions .position-modal {
            width: calc(100% - 32px);
            max-width: 580px;
            max-height: calc(100vh - 32px);
            max-height: calc(100dvh - 32px);
            margin: auto;
            padding: 0;
        }
        .admin-manage-positions .position-modal:not([open]) { display: none; }
        .admin-manage-positions .position-modal::backdrop {
            background: rgba(8, 21, 45, 0.5);
            -webkit-backdrop-filter: blur(3px);
            backdrop-filter: blur(3px);
        }
        .admin-manage-positions .position-modal .admin-form-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
        @media (max-width: 600px) {
            .admin-manage-positions .position-modal .admin-form-grid { grid-template-columns: minmax(0, 1fr); }
        }
    </style>
</head>
<body class="admin-portal admin-manage-positions">
    <form id="form1" runat="server">
        <div class="admin-layout">

            <uc:AdminSidebar runat="server" />

            <main class="admin-main">
            <uc:AdminHeader runat="server" SearchMode="positions" SearchSubject="positions" SearchId="positionSearch" HelpId="positionHelp" />
            <div class="positions-workspace card">
                <div class="page-head positions-page-head">
                    <div class="page-head-text">
                        <h1 class="page-title">Manage Positions</h1>
                        <p class="page-description">Configure ballot structure, selection limits, and display order for<br class="positions-desktop-break" /> <%: ElectionCaption %>.</p>
                    </div>
                    <div class="page-actions">
                        <button id="btnReorderPositions" type="button" class="btn btn-secondary btn-sm"><%= Icon("reorder") %> Reorder Ballot Sequence</button>
                        <button id="btnAddPosition" type="button" class="btn btn-sm" aria-haspopup="dialog" aria-controls="positionModal"><%= Icon("plus") %> + Add Position</button>
                    </div>
                </div>

                <div id="positionPageMessage">
                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />
                </div>

                <section class="positions-metrics" aria-label="Ballot statistics">
                    <div class="position-metric"><div><h2>Configured Seats</h2><strong><%: ActivePositionCount %></strong><p class="metric-gold"><%: SeatCaption %></p></div><span class="metric-icon"><%= Icon("ballot") %></span></div>
                    <div class="position-metric"><div><h2>Filed Candidates</h2><strong><%: CandidateCount %></strong><p class="metric-green"><%: CandidateCaption %></p></div><span class="metric-icon"><%= Icon("badge") %></span></div>
                    <div class="position-metric"><div><h2>Target Electorate</h2><strong><%: ElectorateCount.ToString("N0") %></strong><p><%: ElectorateCaption %></p></div><span class="metric-icon"><%= Icon("building") %></span></div>
                </section>

                <div class="positions-columns">
                    <section class="positions-list" aria-labelledby="positionListTitle">
                        <div class="positions-list-head"><h2 id="positionListTitle"><%= Icon("list") %> Ballot Order Specification</h2><span class="positions-list-hint">Click card to inspect parameters</span></div>
                        <asp:Repeater ID="rptPositions" runat="server" OnItemCommand="Positions_ItemCommand">
                            <ItemTemplate>
                                <article class='position-card <%# (bool)Eval("IsActive") ? "" : "position-inactive" %>' data-position-id='<%# Eval("PositionID") %>' data-order='<%# Eval("SortOrder") %>' data-max='<%# Eval("MaxVotes") %>' data-candidates='<%# Eval("CandidateCount") %>' data-active='<%# Eval("IsActive") %>'>
                                    <span class="position-number">#<%#: Eval("Sequence") %><small>POS</small></span>
                                    <div class="position-card-content">
                                        <h3><button type="button" class="position-inspect" aria-pressed="false"><%#: Eval("PositionName") %></button></h3>
                                        <span class="position-ballot-status"><%#: Eval("Active") %></span>
                                        <p class="position-selections"><span class="selection-check"><%= Icon("check") %></span> Max Selections: <strong><%#: Eval("MaxVotes") %></strong><span class="position-status-dot" title='<%# (bool)Eval("IsActive") ? "Active" : "Disabled" %>'>&bull;</span></p>
                                        <p class="position-candidates"><%= Icon("users") %> Candidates Filed: <strong><%#: Eval("CandidateCount") %> candidates</strong></p>
                                        <div class="position-eligibility"><%= Icon("graduation") %><div><span>Voter Eligibility Requirement</span><p><%: EligibilityCaption %></p></div></div>
                                    </div>
                                    <div class="position-card-actions">
                                        <asp:LinkButton ID="btnEdit" runat="server" CommandName="EditRow" CommandArgument='<%# Eval("PositionID") %>' CssClass="position-action"><%# Icon("edit") %> Edit Position</asp:LinkButton>
                                        <a href="ManageCandidates.aspx" class="position-action"><%= Icon("users") %> Manage Candidates</a>
                                        <asp:LinkButton ID="btnToggle" runat="server" CommandName="Toggle" CommandArgument='<%# Eval("PositionID") %>' CssClass="position-action position-toggle"><%# Icon("power") %> <%#: Eval("ToggleText") %></asp:LinkButton>
                                    </div>
                                </article>
                            </ItemTemplate>
                        </asp:Repeater>
                        <p id="positionsEmpty" class="positions-empty" <%= PositionCount > 0 ? "hidden" : "" %>>No positions yet. Add a position to configure the ballot.</p>
                        <p id="positionSearchEmpty" class="positions-empty" hidden>No positions match your search.</p>
                    </section>

                    <aside class="position-inspector" aria-labelledby="inspectorHeading">
                        <div class="inspector-head"><h2 id="inspectorHeading"><%= Icon("inspect") %> Ballot Parameter<br /> Inspector</h2><span>POS<br /><b id="inspectorNumber">&mdash;</b></span></div>
                        <div class="inspector-label">Selected Configuration</div>
                        <h3 id="inspectorName">Select a position</h3>
                        <p class="inspector-description" id="inspectorDescription">Select a position to view its display order.</p>
                        <div class="inspector-parameters">
                            <dl><div><dt>Selection Quota:</dt><dd id="inspectorQuota">&mdash;</dd></div><div><dt>Filed Nominees:</dt><dd id="inspectorCandidates">&mdash;</dd></div><div><dt>Ballot Status:</dt><dd><span id="inspectorStatus" class="inspector-status">&mdash;</span></dd></div></dl>
                            <div class="inspector-label">Voter Eligibility:</div><p><%: EligibilityCaption %></p>
                        </div>
                        <button type="button" id="btnValidatePositions" class="btn inspector-validate"><%= Icon("validate") %> Validate Ballot Seats</button>
                        <button type="button" id="btnPrintPositions" class="btn btn-secondary inspector-print"><%= Icon("print") %> Print Spec Sheet</button>
                        <p id="positionValidation" role="status" aria-live="polite" hidden></p>
                    </aside>
                </div>
            </div>

            <dialog id="positionModal" class="student-modal position-modal" aria-labelledby="<%= lblFormTitle.ClientID %>">
                <div class="student-modal-head">
                    <h2 class="modal-title"><asp:Label ID="lblFormTitle" runat="server" Text="Add Position" /></h2>
                    <button id="btnClosePositionModal" type="button" class="student-modal-close" aria-label="Close position form">&times;</button>
                </div>
                <div class="student-modal-body">
                    <div id="positionModalMessage"></div>
                    <div class="admin-form-grid">
                        <div class="field field-wide">
                            <label for="txtPositionName">Position Name</label>
                            <asp:TextBox ID="txtPositionName" runat="server" MaxLength="100" CssClass="form-control" />
                        </div>
                        <div class="field">
                            <label for="txtMaxVotes">Maximum selections per student</label>
                            <asp:TextBox ID="txtMaxVotes" runat="server" TextMode="Number" CssClass="form-control" />
                        </div>
                        <div class="field">
                            <label for="txtSortOrder">Display Order</label>
                            <asp:TextBox ID="txtSortOrder" runat="server" TextMode="Number" CssClass="form-control" />
                        </div>
                    </div>
                    <div class="form-row">
                        <asp:CheckBox ID="chkActive" runat="server" Text="Active (shown in ballot)" Checked="true" />
                    </div>
                    <asp:HiddenField ID="hdnPositionID" runat="server" Value="0" />
                </div>
                <div class="student-modal-foot">
                    <button id="btnCancelAddPosition" type="button" class="btn btn-secondary" <%= btnCancelEdit.Visible ? "hidden" : string.Empty %>>Cancel</button>
                    <asp:Button ID="btnCancelEdit" runat="server" Text="Cancel" CssClass="btn btn-secondary"
                                Visible="false" OnClick="btnCancelEdit_Click" />
                    <asp:Button ID="btnSavePosition" runat="server" Text="Save Position" CssClass="btn"
                                OnClick="btnSavePosition_Click" />
                </div>
            </dialog>
            </main>
        </div>
        <script>
            (function () {
                var modal = document.getElementById('positionModal');
                var addButton = document.getElementById('btnAddPosition');
                var name = document.getElementById('<%= txtPositionName.ClientID %>');
                var message = document.getElementById('<%= lblMessage.ClientID %>');
                var cancelEdit = document.getElementById('<%= btnCancelEdit.ClientID %>');
                var cards = Array.prototype.slice.call(document.querySelectorAll('.position-card'));
                var selected = null;
                var selectionKey = 'sti-position-inspector';
                function remember(key, value) { try { sessionStorage.setItem(key, value); } catch (_) {} }
                function recalled(key) { try { return sessionStorage.getItem(key); } catch (_) { return null; } }
                function inspect(card) {
                    selected = card;
                    cards.forEach(function (item) { item.querySelector('.position-inspect').setAttribute('aria-pressed', item === card ? 'true' : 'false'); });
                    remember(selectionKey, card.dataset.positionId);
                    document.getElementById('inspectorNumber').textContent = card.querySelector('.position-number').firstChild.textContent.trim();
                    document.getElementById('inspectorName').textContent = card.querySelector('.position-inspect').textContent;
                    document.getElementById('inspectorQuota').textContent = card.dataset.max + (card.dataset.max === '1' ? ' vote maximum' : ' votes maximum');
                    document.getElementById('inspectorCandidates').textContent = card.dataset.candidates + ' registered';
                    document.getElementById('inspectorStatus').textContent = card.dataset.active === 'True' ? 'Active' : 'Disabled';
                    document.getElementById('inspectorDescription').textContent = 'Ballot display order: ' + card.dataset.order + '.';
                }
                cards.forEach(function (card) {
                    card.addEventListener('click', function () {
                        inspect(card);
                        // Links retain their native navigation/postback behavior.
                    });
                });
                if (cards.length) inspect(cards.filter(function (card) { return card.dataset.positionId === recalled(selectionKey); })[0] || cards[0]);

                var search = document.getElementById('positionSearch');
                search.addEventListener('keydown', function (event) { if (event.key === 'Enter') event.preventDefault(); });
                search.addEventListener('input', function () {
                    var query = search.value.trim().toLowerCase(), visible = 0;
                    cards.forEach(function (card) {
                        card.hidden = card.querySelector('.position-inspect').textContent.toLowerCase().indexOf(query) < 0;
                        if (!card.hidden) visible++;
                    });
                    document.getElementById('positionSearchEmpty').hidden = visible > 0 || cards.length === 0;
                });
                function status(text) {
                    var result = document.getElementById('positionValidation');
                    result.textContent = text;
                    result.hidden = false;
                }
                document.getElementById('positionHelp').addEventListener('click', function () {
                    status('Select a card to inspect it. Edit Position changes its name, selection limit, display order, or active status. Disable hides a position from the ballot without deleting records.');
                    document.getElementById('positionValidation').scrollIntoView({ block: 'nearest', behavior: 'smooth' });
                });
                document.getElementById('btnValidatePositions').addEventListener('click', function () {
                    var active = cards.filter(function (card) { return card.dataset.active === 'True'; });
                    var issues = [];
                    if (!active.length) issues.push('No active ballot seats.');
                    active.forEach(function (card) {
                        var title = card.querySelector('.position-inspect').textContent;
                        var quota = Number(card.dataset.max);
                        if (quota < 1 || quota > 20) issues.push(title + ': selection limit must be between 1 and 20.');
                        if (Number(card.dataset.candidates) < quota) issues.push(title + ': fewer filed candidates than allowed selections.');
                    });
                    status((issues.length ? 'Review: ' + issues.join(' ') : 'Configuration check passed: ' + active.length + ' active positions have valid selection limits and sufficient filed candidates.') + ' Advisory check only; no ballot rules or records are changed.');
                });
                document.getElementById('btnPrintPositions').addEventListener('click', function () { window.print(); });
                document.getElementById('btnReorderPositions').addEventListener('click', function () {
                    if (!selected) { status('Add a position before configuring the ballot sequence.'); return; }
                    remember('sti-position-reorder', 'true');
                    selected.querySelector('[id$="btnEdit"]').click();
                });

                function openModal() {
                    modal.showModal();
                    document.body.classList.add('position-modal-open');
                    name.focus();
                }

                function dismissModal() {
                    modal.close();
                    document.body.classList.remove('position-modal-open');
                    addButton.focus();
                    if (cancelEdit) cancelEdit.click();
                }

                addButton.addEventListener('click', function () {
                    document.getElementById('<%= hdnPositionID.ClientID %>').value = '0';
                    document.getElementById('<%= lblFormTitle.ClientID %>').textContent = 'Add Position';
                    document.getElementById('<%= btnSavePosition.ClientID %>').value = 'Save Position';
                    name.value = '';
                    document.getElementById('<%= txtMaxVotes.ClientID %>').value = '1';
                    document.getElementById('<%= txtSortOrder.ClientID %>').value = '0';
                    document.getElementById('<%= chkActive.ClientID %>').checked = true;
                    if (cancelEdit) cancelEdit.hidden = true;
                    document.getElementById('btnCancelAddPosition').hidden = false;
                    if (message) message.hidden = true;
                    openModal();
                });
                document.getElementById('btnClosePositionModal').addEventListener('click', dismissModal);
                document.getElementById('btnCancelAddPosition').addEventListener('click', dismissModal);
                modal.addEventListener('cancel', function (event) {
                    event.preventDefault();
                    dismissModal();
                });
                // The cards precede the modal: Enter in a data field must save,
                // never invoke a row action or override a focused Cancel button.
                modal.addEventListener('keydown', function (event) {
                    if (event.key === 'Enter' && event.target.tagName === 'INPUT'
                        && (event.target.type === 'text' || event.target.type === 'number')) {
                        event.preventDefault();
                        document.getElementById('<%= btnSavePosition.ClientID %>').click();
                    }
                });

                if (<%= IsPositionModalOpen ? "true" : "false" %>) {
                    if (message) document.getElementById('positionModalMessage').appendChild(message);
                    openModal();
                    if (recalled('sti-position-reorder') === 'true') {
                        remember('sti-position-reorder', 'false');
                        var order = document.getElementById('<%= txtSortOrder.ClientID %>');
                        order.focus();
                        order.select();
                    }
                }
            })();
        </script>
    </form>
</body>
</html>
