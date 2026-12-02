using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web;

namespace STIVotingSystem.Classes
{
    /// <summary>
    /// Centralizes session-based authorization checks and page-protection logic.
    /// </summary>
    public static class SecurityHelper
    {
        public const string StudentLoggedIn = "StudentLoggedIn";
        public const string StudentID = "StudentID";
        public const string StudentName = "StudentName";
        public const string SelectedCandidates = "SelectedCandidates";
        public const string AdminLoggedIn = "AdminLoggedIn";
        public const string AdminName = "AdminName";
        public const string AdminID = "AdminID";
        public const string AdminUsername = "AdminUsername";
        private const string StudentSessionToken = "StudentSessionToken";
        private const string StudentCookieName = "STIVotingStudent";
        private const string VotingAccessElection = "VotingAccessElectionID";
        private const string VotingAccessStudent = "VotingAccessStudentID";
        private const string VotingAccessSession = "VotingAccessSessionToken";

        public static bool IsStudentLoggedIn(HttpContext context)
        {
            return context != null
                && context.Session != null
                && string.Equals(context.Session[StudentLoggedIn] as string, "true", System.StringComparison.Ordinal)
                && HasStudentSessionToken(context)
                && !string.IsNullOrEmpty(CurrentStudentID(context));
        }

        /// <summary>
        /// Issues a fresh, browser-only authentication binding after password validation.
        /// A known/fixed ASP.NET session ID alone cannot authenticate another browser.
        /// No passwords or password hashes are stored in the cookie or session.
        /// </summary>
        public static void StartStudentSession(HttpContext context, Student student)
        {
            context.Session.Clear();
            byte[] bytes = new byte[32];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            string token = System.Convert.ToBase64String(bytes);
            context.Session[StudentSessionToken] = token;
            context.Session[StudentID] = student.StudentID;
            context.Session[StudentName] = student.FullName;
            context.Session[StudentLoggedIn] = "true";
            context.Response.Cookies.Add(new HttpCookie(StudentCookieName, token)
            {
                HttpOnly = true,
                Secure = context.Request.IsSecureConnection,
                SameSite = SameSiteMode.Lax,
                Path = VirtualPathUtility.ToAbsolute("~/")
            });
        }

        private static bool HasStudentSessionToken(HttpContext context)
        {
            string token = context.Session[StudentSessionToken] as string;
            HttpCookie cookie = context.Request.Cookies[StudentCookieName];
            return !string.IsNullOrEmpty(token) && cookie != null
                && string.Equals(token, cookie.Value, System.StringComparison.Ordinal);
        }

        public static void BindStudentViewState(System.Web.UI.Page page, int electionId = 0)
        {
            RequireStudent(HttpContext.Current);
            page.ViewStateUserKey = page.Session.SessionID + ":" + page.Session[StudentSessionToken];
            if (electionId > 0)
            {
                // A form from one election must not be replayed against another
                // election after the student obtains a new navigation permission.
                page.ViewStateUserKey += ":" + electionId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Reuses the existing election selection. Changing elections invalidates
        /// the previous election's navigation permission and any pending ballot.
        /// </summary>
        public static Election GetSelectedVotingElection(HttpContext context)
        {
            Election election = ElectionService.GetVotingElection();
            int selectedId = election == null ? 0 : election.ElectionID;
            if (!object.Equals(context.Session["CurrentElectionID"], selectedId))
            {
                ClearVotingAccess(context);
                context.Session["CurrentElectionID"] = selectedId;
            }
            return election;
        }

        public static bool HasVotingAccess(HttpContext context, int electionId)
        {
            return IsStudentLoggedIn(context) && electionId > 0
                && object.Equals(context.Session["CurrentElectionID"], electionId)
                && object.Equals(context.Session[VotingAccessElection], electionId)
                && object.Equals(context.Session[VotingAccessStudent], CurrentStudentID(context))
                && object.Equals(context.Session[VotingAccessSession], context.Session[StudentSessionToken]);
        }

        private static bool IsEligibleToVote(HttpContext context, Election election)
        {
            if (!IsStudentLoggedIn(context) || !ElectionService.CanVote(election))
            {
                return false;
            }
            Student student = StudentService.GetById(CurrentStudentID(context));
            return student != null && student.IsActive
                && ElectionArchiveService.IsEligible(student.StudentID, election.ElectionID)
                && !VotingService.HasVoted(student.StudentID, election.ElectionID);
        }

        /// <summary>Called only by Continue to Voting, after fresh server-side checks.</summary>
        public static bool GrantVotingAccess(HttpContext context, int electionId)
        {
            RequireStudent(context);
            Election election = GetSelectedVotingElection(context);
            if (election == null || election.ElectionID != electionId || !IsEligibleToVote(context, election))
            {
                ClearVotingAccess(context);
                return false;
            }
            context.Session[VotingAccessElection] = electionId;
            context.Session[VotingAccessStudent] = CurrentStudentID(context);
            context.Session[VotingAccessSession] = context.Session[StudentSessionToken];
            return true;
        }

        /// <summary>Enforces the navigation gate for both GETs and postbacks.</summary>
        public static Election RequireVotingAccess(HttpContext context)
        {
            RequireStudent(context);
            PreventCaching(context);
            Election election = GetSelectedVotingElection(context);
            if (election == null || !HasVotingAccess(context, election.ElectionID) || !IsEligibleToVote(context, election))
            {
                ClearVotingAccess(context);
                context.Response.Redirect("~/Student/Information.aspx", true);
            }
            return election;
        }

        public static void ClearVotingAccess(HttpContext context)
        {
            if (context == null || context.Session == null)
            {
                return;
            }
            context.Session.Remove(VotingAccessElection);
            context.Session.Remove(VotingAccessStudent);
            context.Session.Remove(VotingAccessSession);
            context.Session.Remove(SelectedCandidates);
        }

        public static bool IsAdminLoggedIn(HttpContext context)
        {
            return context != null
                && context.Session != null
                && context.Session[AdminLoggedIn] != null;
        }

        /// <summary>Redirects to student login when the session is not authenticated.</summary>
        public static void RequireStudent(HttpContext context)
        {
            PreventCaching(context);
            if (!IsStudentLoggedIn(context))
            {
                context.Response.Redirect("~/Student/Login.aspx", true);
            }
        }

        /// <summary>Redirects to admin login when the session is not an authenticated admin.</summary>
        public static void RequireAdmin(HttpContext context)
        {
            PreventCaching(context);
            if (!IsAdminLoggedIn(context))
            {
                context.Response.Redirect("~/Admin/Login.aspx", true);
            }
        }

        /// <summary>Prevents cached protected pages from surviving logout or session expiry.</summary>
        public static void PreventCaching(HttpContext context)
        {
            context.Response.Cache.SetCacheability(HttpCacheability.NoCache);
            context.Response.Cache.SetNoStore();
            context.Response.Cache.SetExpires(System.DateTime.UtcNow.AddYears(-1));
            context.Response.Cache.SetValidUntilExpires(true);

            // Some browsers can restore no-store pages from their back/forward
            // cache. Recheck the server-side session before reusing such a page.
            System.Web.UI.Page page = context.CurrentHandler as System.Web.UI.Page;
            if (page != null && !page.ClientScript.IsStartupScriptRegistered(typeof(SecurityHelper), "RecheckSessionOnHistoryRestore"))
            {
                page.ClientScript.RegisterStartupScript(typeof(SecurityHelper), "RecheckSessionOnHistoryRestore",
                    "window.addEventListener('pageshow', function (event) { if (event.persisted) { window.location.reload(); } });", true);
            }
        }

        public static string CurrentStudentID(HttpContext context)
        {
            if (context == null || context.Session == null)
            {
                return string.Empty;
            }
            object value = context.Session[StudentID];
            return value == null ? string.Empty : value.ToString();
        }

        public static string CurrentStudentName(HttpContext context)
        {
            if (context == null || context.Session == null)
            {
                return string.Empty;
            }
            object value = context.Session[StudentName];
            return value == null ? string.Empty : value.ToString();
        }

        public static string CurrentAdminName(HttpContext context)
        {
            if (context == null || context.Session == null)
            {
                return string.Empty;
            }
            object value = context.Session[AdminName];
            return value == null ? string.Empty : value.ToString();
        }

        public static Dictionary<int, List<int>> GetBallot(HttpContext context)
        {
            if (context.Session == null)
            {
                return new Dictionary<int, List<int>>();
            }
            return context.Session[SelectedCandidates] as Dictionary<int, List<int>>;
        }

        public static void SetBallot(HttpContext context, Dictionary<int, List<int>> ballot)
        {
            context.Session[SelectedCandidates] = ballot;
        }

        public static void ClearStudentIdentity(HttpContext context)
        {
            if (context == null || context.Session == null)
            {
                return;
            }
            context.Session[StudentID] = null;
            context.Session[StudentName] = null;
            context.Session[StudentLoggedIn] = null;
            context.Session[StudentSessionToken] = null;
            ClearVotingAccess(context);
            context.Session["CurrentElectionID"] = null;
            context.Response.Cookies.Add(new HttpCookie(StudentCookieName, string.Empty)
            {
                HttpOnly = true,
                Secure = context.Request.IsSecureConnection,
                SameSite = SameSiteMode.Lax,
                Path = VirtualPathUtility.ToAbsolute("~/"),
                Expires = System.DateTime.UtcNow.AddYears(-1)
            });
        }

        public static void EndSession(HttpContext context)
        {
            if (context != null && context.Session != null)
            {
                PreventCaching(context);
                ClearStudentIdentity(context);
                context.Session.Clear();
                context.Session.Abandon();
                new System.Web.SessionState.SessionIDManager().RemoveSessionID(context);

                // RemoveSessionID removes a newly issued response cookie, but
                // does not expire the session cookie already held by the browser.
                var sessionSettings = (System.Web.Configuration.SessionStateSection)
                    System.Web.Configuration.WebConfigurationManager.GetSection("system.web/sessionState");
                context.Response.Cookies.Add(new HttpCookie(sessionSettings.CookieName, string.Empty)
                {
                    HttpOnly = true,
                    Secure = context.Request.IsSecureConnection,
                    SameSite = SameSiteMode.Lax,
                    Path = "/",
                    Expires = System.DateTime.UtcNow.AddYears(-1)
                });
            }
        }
    }
}
