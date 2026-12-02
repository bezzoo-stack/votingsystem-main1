<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Login.aspx.cs" Inherits="STIVotingSystem.Admin.Login" %>
<%@ Register Src="~/Controls/WelcomeContent.ascx" TagPrefix="uc" TagName="WelcomeContent" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Admin Login | STI Voting System</title>
    <link href="<%= ResolveUrl("~/Content/shared-theme.css?v=20261201-motion-1") %>" rel="stylesheet" />
    <script src="<%= ResolveUrl("~/Content/UIMotion.js?v=20261201-1") %>" defer="defer"></script>
    <link href="<%= ResolveUrl("~/Content/Style.css?v=20261127-login-1") %>" rel="stylesheet" />
    <script src="<%= ResolveUrl("~/Content/LoginModal.js?v=20261127-selection-1") %>" defer="defer"></script>
</head>
<body class="welcome-page campus-login-page login-form-page login-role-admin">
    <form id="form1" runat="server">
        <uc:WelcomeContent runat="server" />

        <div class="container">
            <div id="loginPageOverlay" class="modal-overlay open login-page-overlay">
            <div id="loginPageDialog" class="login-modal" role="dialog" aria-modal="true" aria-labelledby="loginFormTitle" tabindex="-1">
                <div class="modal-header">
                    <h2 id="loginFormTitle" class="modal-title">Administrator Login</h2>
                    <a id="btnCloseLogin" href="<%= ResolveUrl("~/Default.aspx") %>" class="modal-close" aria-label="Close Administrator Login">&times;</a>
                </div>

                <div class="login-fields">
                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />

                <label for="txtUsername">Username</label>
                <asp:TextBox ID="txtUsername" runat="server" MaxLength="50" CssClass="form-control" />

                <label for="txtPassword">Password</label>
                <asp:TextBox ID="txtPassword" runat="server" TextMode="Password" MaxLength="100" CssClass="form-control" />

                <div class="form-actions">
                    <asp:Button ID="btnLogin" runat="server" Text="Log In" CssClass="btn btn-lg btn-block" OnClick="btnLogin_Click" />
                </div>
                </div>
            </div>
            </div>
        </div>
    </form>
</body>
</html>
