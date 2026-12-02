using System;
using STIVotingSystem.Classes;

namespace STIVotingSystem.StudentPages
{
    public partial class Success : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.RequireStudent(Context);
            SecurityHelper.PreventCaching(Context);
            int electionId;
            if (!int.TryParse(Convert.ToString(Session["CurrentElectionID"]), out electionId)
                || !VotingService.HasVoted(SecurityHelper.CurrentStudentID(Context), electionId))
            {
                Response.Redirect("~/Student/Information.aspx", true);
                return;
            }
            SecurityHelper.EndSession(Context);
        }
    }
}
