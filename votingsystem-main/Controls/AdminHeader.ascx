<%@ Control Language="C#" AutoEventWireup="true" %>
<%@ Import Namespace="STIVotingSystem.Classes" %>
<script runat="server">
    public string SearchSubject { get; set; }
    public string SearchId { get; set; }
    public string HelpId { get; set; }
    public string HelpText { get; set; }
    public string SearchMode { get; set; }

    protected string ElectionCaption { get; private set; }
    protected string ElectionDescription { get; private set; }

    protected override void OnPreRender(System.EventArgs e)
    {
        // The same database-backed selection policy as the original Positions header.
        // Never infer "active/open" from IsActive: the fallback may be closed.
        Election election = ElectionService.GetVotingElection();
        ElectionCaption = election == null ? "No active election" : election.ElectionTitle;
        ElectionDescription = election == null ? ElectionCaption
            : "Current election: " + election.ElectionTitle + " (" + ElectionService.EffectiveStatus(election) + ")";
        base.OnPreRender(e);
    }
</script>
<header class="positions-topbar" data-search-mode="<%: SearchMode %>">
    <span class="positions-year" title="<%: ElectionDescription %>" aria-label="<%: ElectionDescription %>"><%: ElectionCaption %></span>
    <label class="position-search"><svg class="position-icon" aria-hidden="true" focusable="false"><use href="../Content/PositionIcons.svg#search"></use></svg><input id="<%: SearchId %>" type="search" placeholder="Quick search <%: SearchSubject %>..." aria-label="Search <%: SearchSubject %>" /></label>
    <div class="positions-tools">
        <button type="button" id="<%: HelpId %>" class="position-tool" aria-label="<%: SearchSubject %> help" data-help="<%: HelpText %>"><svg class="position-icon" aria-hidden="true" focusable="false"><use href="../Content/PositionIcons.svg#help"></use></svg></button>
    </div>
</header>
<p class="admin-header-feedback" data-header-feedback role="status" aria-live="polite" hidden></p>
<p class="admin-header-feedback" data-header-help hidden></p>
<script src="../Content/AdminHeader.js?v=20261126-1" defer></script>
