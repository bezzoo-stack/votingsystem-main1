<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Review.aspx.cs" Inherits="STIVotingSystem.StudentPages.Review" %>
<%@ Register Src="~/Controls/SiteHeader.ascx" TagPrefix="uc" TagName="SiteHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Review Your Vote | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
</head>
<body class="student-portal">
    <form id="form1" runat="server">
        <div class="container">

            <uc:SiteHeader runat="server" />

            <nav class="pill-nav">
                <a href="Information.aspx" class="pill">Student Information</a>
                <a href="Dashboard.aspx" class="pill">Voting Dashboard</a>
                <a href="Logout.aspx" class="pill">Log out</a>
            </nav>

            <div class="card">
                <div class="card-title">Review your selected candidates</div>

                <div class="meta-box">
                    <strong>Student:</strong> <asp:Label ID="lblStudentHeader" runat="server" /><br />
                    <strong>Election:</strong> <asp:Label ID="lblElectionTitle" runat="server" />
                </div>

                <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" aria-live="polite" aria-atomic="true" />

                <asp:Panel ID="pnlAlreadyVoted" runat="server" CssClass="message message-info" Visible="false">
                    You have already submitted your vote. You may not vote again.
                </asp:Panel>

                <asp:Panel ID="pnlReview" runat="server">
                    <div class="table-wrap">
                        <table class="grid">
                            <tr>
                                <th style="width: 35%;">Position</th>
                                <th style="width: 45%;">Selected Candidate</th>
                                <th style="width: 20%;">Party</th>
                            </tr>
                            <asp:Repeater ID="rptReview" runat="server">
                                <ItemTemplate>
                                    <tr>
                                        <td><%#: Eval("PositionName") %></td>
                                        <td><%#: Eval("CandidateName") %></td>
                                        <td><%#: Eval("PartyNameText") %></td>
                                    </tr>
                                </ItemTemplate>
                            </asp:Repeater>
                        </table>
                    </div>

                    <asp:Panel ID="pnlPartialConfirmation" runat="server" CssClass="message message-info" Visible="false" role="alert">
                        <p>You have skipped some positions. Your selected votes will still be counted. Do you want to continue?</p>
                        <div class="form-actions">
                            <asp:Button ID="btnConfirmPartialVote" runat="server" Text="Yes, Submit Selected Votes" CssClass="btn btn-success"
                                OnClick="btnConfirmPartialVote_Click" />
                            <asp:Button ID="btnCancelPartialVote" runat="server" Text="No, Review Again" CssClass="btn btn-secondary"
                                OnClick="btnCancelPartialVote_Click" />
                        </div>
                    </asp:Panel>

                    <p class="muted section-gap">Once you confirm, your vote will be permanently recorded and you will not be able to vote again.</p>

                    <div class="form-actions">
                        <asp:Button ID="btnBack" runat="server" Text="Back / Edit Vote" CssClass="btn btn-secondary"
                                    OnClick="btnBack_Click" />
                        <asp:Button ID="btnConfirmVote" runat="server" Text="Confirm Vote" CssClass="btn btn-success btn-lg"
                                    OnClick="btnConfirmVote_Click" />
                    </div>
                </asp:Panel>
            </div>
        </div>
    </form>
</body>
</html>
