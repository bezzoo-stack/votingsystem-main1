<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Success.aspx.cs" Inherits="STIVotingSystem.StudentPages.Success" %>
<%@ Register Src="~/Controls/SiteHeader.ascx" TagPrefix="uc" TagName="SiteHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Vote Submitted | STI Voting System</title>
    <meta http-equiv="refresh" content="5;url=../Default.aspx" />
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
</head>
<body class="student-portal">
    <form id="form1" runat="server">
        <div class="container">
            <uc:SiteHeader runat="server" />

            <div class="card auth-card">
                <div class="card-title">Vote Submitted</div>

                <div class="message message-success">
                    <svg class="vote-success-check" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M5 12l4 4L19 6" pathLength="1" /></svg>
                    Your vote has been successfully submitted.
                </div>

                <p class="muted">
                    Thank you for voting. You have been logged out and will be redirected
                    to the login dashboard in a few seconds.
                </p>

                <div class="form-actions">
                    <a href="../Default.aspx" class="btn btn-lg btn-block">Return to Login Dashboard</a>
                </div>
            </div>
        </div>
    </form>
</body>
</html>
