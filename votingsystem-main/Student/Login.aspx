<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Login.aspx.cs" Inherits="STIVotingSystem.StudentPages.Login" %>
<%@ Register Src="~/Controls/WelcomeContent.ascx" TagPrefix="uc" TagName="WelcomeContent" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Student Login | STI Voting System</title>
    <link href="<%= ResolveUrl("~/Content/shared-theme.css?v=20261201-motion-1") %>" rel="stylesheet" />
    <script src="<%= ResolveUrl("~/Content/UIMotion.js?v=20261201-1") %>" defer="defer"></script>
    <link href="<%= ResolveUrl("~/Content/Style.css?v=20261127-login-1") %>" rel="stylesheet" />
    <script src="<%= ResolveUrl("~/Content/LoginModal.js?v=20261127-selection-1") %>" defer="defer"></script>
</head>
<body class="student-portal welcome-page campus-login-page login-form-page login-role-student">
    <form id="form1" runat="server">
        <uc:WelcomeContent runat="server" />

        <div class="container">
            <div id="loginPageOverlay" class="modal-overlay open login-page-overlay">
            <div id="loginPageDialog" class="login-modal" role="dialog" aria-modal="true" aria-labelledby="loginFormTitle" tabindex="-1">
                <div class="modal-header">
                    <h2 id="loginFormTitle" class="modal-title">Student Login</h2>
                    <a id="btnCloseLogin" href="<%= ResolveUrl("~/Default.aspx") %>" class="modal-close" aria-label="Close Student Login">&times;</a>
                </div>

                <div class="login-fields">
                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />

                <label for="txtStudentID">Student ID</label>
                <asp:TextBox ID="txtStudentID" runat="server" MaxLength="40" CssClass="form-control" placeholder="e.g. 2024-0001" autocomplete="username" />

                <label for="txtPassword">Password</label>
                <asp:TextBox ID="txtPassword" runat="server" TextMode="Password" MaxLength="100" CssClass="form-control" autocomplete="current-password" />
                <p class="muted">Use the password provided by your school administrator.</p>

                <div class="form-actions">
                    <asp:Button ID="btnLogin" runat="server" Text="Log In" CssClass="btn btn-lg btn-block" OnClick="btnLogin_Click" />
                </div>

                <div class="form-actions login-page-home-link">
                    <a href="<%= ResolveUrl("~/Default.aspx") %>" class="btn btn-secondary btn-block" target="_top">Back to Home</a>
                </div>

                <p class="muted">Administrator? <a href="<%= ResolveUrl("~/Admin/Login.aspx") %>" target="_top">Use the Admin Login page</a>.</p>
                </div>
                </div>
            </div>
        </div>
    </form>
</body>
</html>
