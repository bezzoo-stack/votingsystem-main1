<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Logout.aspx.cs" Inherits="STIVotingSystem.StudentPages.Logout" %>
<%@ Register Src="~/Controls/SiteHeader.ascx" TagPrefix="uc" TagName="SiteHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Log Out | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261127-student-type-1" rel="stylesheet" />
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
</head>
<body class="student-portal">
    <form id="form1" runat="server">
        <div class="container center">
            <uc:SiteHeader runat="server" />
            <div class="card auth-card logout-card">
                <div class="card-title">Logging out...</div>
                <p class="muted">Please wait while your session is securely closed.</p>
            </div>
        </div>
    </form>
</body>
</html>
