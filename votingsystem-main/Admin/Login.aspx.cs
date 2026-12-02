using System;
using System.Configuration;
using System.Data.SqlClient;
using System.Web.UI.WebControls;
using STIVotingSystem.Classes;

namespace STIVotingSystem.Admin
{
    public partial class Login : System.Web.UI.Page
    {
        protected TextBox txtUsername;
        protected TextBox txtPassword;
        protected Button btnLogin;
        protected Label lblMessage;

        protected void Page_Load(object sender, EventArgs e)
        {
            SecurityHelper.PreventCaching(Context);
            if (!IsPostBack && SecurityHelper.IsAdminLoggedIn(Context))
            {
                Response.Redirect("~/Admin/Dashboard.aspx", true);
            }
        }

        protected void btnLogin_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                ShowError("Please enter your username and password.");
                return;
            }

            try
            {
                AdminUser admin;
                if (!AdminService.Authenticate(username, password, out admin))
                {
                    ShowError("Invalid username or password.");
                    return;
                }

                Session[SecurityHelper.AdminLoggedIn] = "true";
                Session[SecurityHelper.AdminName] = admin.FullName;
                Session[SecurityHelper.AdminID] = admin.AdminID;
                Session[SecurityHelper.AdminUsername] = admin.Username;
                Response.Redirect("~/Admin/Dashboard.aspx", true);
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
            txtUsername.Text = string.Empty;
            txtPassword.Text = string.Empty;
        }
    }
}
