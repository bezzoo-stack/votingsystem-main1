using System;
using System.IO;
using System.Web;
using STIVotingSystem.Classes;

namespace STIVotingSystem
{
    public class Global : HttpApplication
    {
        protected void Application_BeginRequest(object sender, EventArgs e)
        {
            if (!Request.Path.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                if (!ElectionArchiveService.AutomaticArchivingEnabled) return;
                // Runs on public/student/admin requests, not a background timer.
                // When IIS is stopped/idle, overdue elections catch up on the next request.
                ElectionArchiveService.ReconcileExpiredElections();
            }
            catch (Exception)
            {
                // A later request retries. Existing deadline checks still reject late ballots.
                // Do not log voter IDs, ballots or sensitive database exception details.
                System.Diagnostics.Trace.TraceWarning("Election archive reconciliation failed; the next page request will retry.");
            }
        }

        protected void Application_Error(object sender, EventArgs e)
        {
            Exception ex = Server.GetLastError();
            if (ex == null)
            {
                return;
            }

            try
            {
                string path = Server.MapPath("~/App_Data/ErrorLog.txt");
                string dir = Path.GetDirectoryName(path);
                if (!String.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string url = Request == null ? "-" : Request.RawUrl;
                string line = String.Format(
                    "[{0}] Url: {1}{4}Type: {2}{4}Detail: {3}{4}----------------------------------------{4}",
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    url,
                    ex.GetType().FullName,
                    ex.ToString(),
                    Environment.NewLine);

                File.AppendAllText(path, line);
            }
            catch
            {
                // logging must never break the request
            }
        }
    }
}
