<%@ Control Language="C#" AutoEventWireup="true" %>
<%@ Register Src="~/Controls/SiteHeader.ascx" TagPrefix="uc" TagName="SiteHeader" %>
<script runat="server">
    protected string NavClass(string page)
    {
        string current = System.IO.Path.GetFileName(Request.AppRelativeCurrentExecutionFilePath ?? string.Empty);
        return string.Equals(current, page, System.StringComparison.OrdinalIgnoreCase) ? "pill active" : "pill";
    }
</script>
<aside class="admin-sidebar">
    <div class="admin-sidebar-brand">
        <uc:SiteHeader runat="server" />
    </div>

    <input type="checkbox" id="adminNavToggle" class="admin-nav-toggle" />
    <label for="adminNavToggle" class="admin-nav-toggle-label">
        <span class="admin-nav-toggle-bars" aria-hidden="true"></span>
        <span>Menu</span>
    </label>

    <nav class="pill-nav" aria-label="Admin navigation">
        <a href="Dashboard.aspx" class="<%= NavClass("Dashboard.aspx") %>">Dashboard</a>
        <a href="ManageElections.aspx" class="<%= NavClass("ManageElections.aspx") %>">Manage Elections</a>
        <a href="ManagePositions.aspx" class="<%= NavClass("ManagePositions.aspx") %>">Manage Positions</a>
        <a href="ManageCandidates.aspx" class="<%= NavClass("ManageCandidates.aspx") %>">Manage Candidates</a>
        <a href="ManageStudents.aspx" class="<%= NavClass("ManageStudents.aspx") %>">Manage Students</a>
        <a href="Results.aspx" class="<%= NavClass("Results.aspx") %>">Election Results</a>
        <a href="ElectionArchives.aspx" class="<%= NavClass("ElectionArchives.aspx") %>">Election Archives</a>
        <a href="Logout.aspx" class="<%= NavClass("Logout.aspx") %>">Log out</a>
    </nav>
</aside>
