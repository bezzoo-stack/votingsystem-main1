using System;
using System.Configuration;
using System.Data.SqlClient;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.StudentPages
{
    public partial class Login : System.Web.UI.Page
    {
        protected TextBox txtStudentID;
        protected TextBox txtPassword;
        protected Button btnLogin;
        protected Label lblMessage;

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.PreventCaching(Context);
            if (!IsPostBack && SecurityHelper.IsStudentLoggedIn(Context))
            {
                Response.Redirect("~/Student/Information.aspx", true);
            }
        }

        protected void btnLogin_Click(object sender, EventArgs e)
        {
            string studentId = txtStudentID.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrEmpty(studentId) || string.IsNullOrEmpty(password))
            {
                ShowError("Please enter your Student ID and password.");
                return;
            }

            try
            {
                Student student;
                if (!StudentService.Authenticate(studentId, password, out student))
                {
                    if (string.Equals(studentId, "admin", StringComparison.OrdinalIgnoreCase))
                    {
                        ShowError("Administrator accounts must use the <a href=\""
                            + ResolveUrl("~/Admin/Login.aspx")
                            + "\" target=\"_top\">Admin Login</a> page.");
                        return;
                    }

                    ShowError("Invalid Student ID or password.");
                    return;
                }

                if (!student.IsActive)
                {
                    ShowError("Your account is not yet activated. Please contact the administrator.");
                    return;
                }

                SecurityHelper.StartStudentSession(Context, student);
                Response.Redirect("~/Student/Information.aspx", true);
            }
            catch (SqlException)
            {
                ShowError("Unable to connect to the database. Please try again later.");
            }
            catch (ConfigurationErrorsException)
            {
                ShowError("The application database is not configured correctly. Please contact the administrator.");
            }
        }

        private void ShowError(string message)
        {
            lblMessage.Text = message;
            lblMessage.CssClass = "message message-error";
            lblMessage.Visible = true;
            txtPassword.Text = string.Empty;
        }
    }
}
