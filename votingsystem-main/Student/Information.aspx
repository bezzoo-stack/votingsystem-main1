<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Information.aspx.cs" Inherits="STIVotingSystem.StudentPages.Information" %>
<%@ Register Src="~/Controls/SiteHeader.ascx" TagPrefix="uc" TagName="SiteHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Student Information | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="<%= ResolveUrl("~/Content/Style.css?v=20261112-2") %>" rel="stylesheet" />
</head>
<body class="student-portal student-information-page">
    <form id="form1" runat="server">
        <div class="container">

            <uc:SiteHeader runat="server" />

            <nav class="pill-nav">
                <a href="Information.aspx" class="pill active">Student Information</a>
                <asp:HyperLink ID="lnkVotingDashboard" runat="server" NavigateUrl="~/Student/Dashboard.aspx"
                    CssClass="pill" Text="Voting Dashboard" Visible="false" EnableViewState="false" />
                <a href="Logout.aspx" class="pill">Log out</a>
            </nav>

            <div class="card info-card">
                <div class="card-title">Student Information</div>

                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />

                <div class="info-grid">
                    <div class="info-item">
                        <span class="info-label">Student ID</span>
                        <span class="info-value"><asp:Label ID="lblInfoID" runat="server" /></span>
                    </div>
                    <div class="info-item">
                        <span class="info-label">Full Name</span>
                        <span class="info-value"><asp:Label ID="lblInfoName" runat="server" /></span>
                    </div>
                    <div class="info-item">
                        <span class="info-label">Course / Program</span>
                        <span class="info-value"><asp:Label ID="lblInfoProgram" runat="server" /></span>
                    </div>
                    <div class="info-item">
                        <span class="info-label">Year Level</span>
                        <span class="info-value"><asp:Label ID="lblInfoYearLevel" runat="server" /></span>
                    </div>
                    <div class="info-item">
                        <span class="info-label">Email</span>
                        <span class="info-value"><asp:Label ID="lblInfoEmail" runat="server" /></span>
                    </div>
                </div>

                <div class="student-status-row" role="status" aria-live="polite">
                    <span class="student-status-item">
                        Voting Status
                        <asp:Label ID="lblVotingStatus" runat="server" CssClass="student-status" EnableViewState="false" />
                    </span>
                    <span class="student-status-item">
                        Election Status
                        <asp:Label ID="lblElectionStatus" runat="server" CssClass="student-status" EnableViewState="false" />
                    </span>
                </div>

                <div class="info-actions">
                    <p class="student-voting-reminder"><asp:Label ID="lblVotingReminder" runat="server" EnableViewState="false" /></p>
                    <div class="form-actions">
                        <asp:Button ID="btnContinue" runat="server" Text="Voting Unavailable" Enabled="false" EnableViewState="false"
                            CssClass="btn btn-lg btn-block" OnClick="btnContinue_Click" />
                        <asp:Button ID="btnLogout" runat="server" Text="Log out" CssClass="btn btn-secondary" OnClick="btnLogout_Click" />
                    </div>
                </div>
            </div>
        </div>
    </form>
</body>
</html>
