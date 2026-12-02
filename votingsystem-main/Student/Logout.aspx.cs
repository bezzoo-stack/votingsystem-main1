using System;
using STIVotingSystem.Classes;

namespace STIVotingSystem.StudentPages
{
    public partial class Logout : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.EndSession(Context);
            Response.Redirect("~/Default.aspx?login=1", true);
        }
    }
}
