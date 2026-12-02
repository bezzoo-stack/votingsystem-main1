<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="STIVotingSystem.Default" %>
<%@ Register Src="~/Controls/WelcomeContent.ascx" TagPrefix="uc" TagName="WelcomeContent" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <title>STI Voting System</title>
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <link href="<%= ResolveUrl("~/Content/shared-theme.css?v=20261201-motion-1") %>" rel="stylesheet" />
    <script src="<%= ResolveUrl("~/Content/UIMotion.js?v=20261201-1") %>" defer="defer"></script>
    <link href="<%= ResolveUrl("~/Content/Style.css?v=20261127-login-1") %>" rel="stylesheet" />
    <script src="<%= ResolveUrl("~/Content/LoginModal.js?v=20261127-selection-1") %>" defer="defer"></script>
</head>
<body class="welcome-page">
    <form id="form1" runat="server">
        <uc:WelcomeContent runat="server" />

        <div id="loginOverlay" class="modal-overlay" aria-hidden="true">
            <div id="loginDialog" class="login-modal" role="dialog" aria-modal="true" aria-labelledby="loginModalTitle" tabindex="-1">
                <div class="modal-header">
                    <h2 id="loginModalTitle" class="modal-title">Log in</h2>
                    <button type="button" id="btnCloseModal" class="modal-close" onclick="closeLogin()" aria-label="Close">&times;</button>
                </div>

                <div id="loginChoices" class="modal-body">
                    <a href="<%= ResolveUrl("~/Student/Login.aspx") %>" class="login-choice login-choice-student" data-login-role="student">
                        <span class="login-icon" aria-hidden="true">&#128100;</span>
                        Student Login
                    </a>

                    <a href="<%= ResolveUrl("~/Admin/Login.aspx") %>" class="login-choice login-choice-admin" data-login-role="admin">
                        Admin log in
                    </a>
                </div>
                <div id="loginFormHost" hidden="hidden">
                    <p id="loginFormStatus" class="muted" role="status">Loading login form...</p>
                    <iframe id="loginFormFrame" class="login-form-frame" title="Login form" src="about:blank"
                        referrerpolicy="same-origin" hidden="hidden"></iframe>
                    <a id="loginDirectLink" href="<%= ResolveUrl("~/Student/Login.aspx") %>" class="login-fallback" hidden="hidden">Open the login page directly</a>
                </div>
            </div>
        </div>
    </form>
</body>
</html>
