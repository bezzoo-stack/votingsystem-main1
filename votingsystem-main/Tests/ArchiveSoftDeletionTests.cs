// Runs only against the uniquely named disposable database created by the runner.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.SessionState;
using STIVotingSystem.Classes;

internal static class ArchiveSoftDeletionTests
{
    private static int checks;
    private static string baseUrl;
    private static string Password { get { return Environment.GetEnvironmentVariable("STI_DELETE_TEST_PASSWORD"); } }
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("FAIL: " + label);
        checks++; Console.WriteLine("PASS: " + label);
    }
    private static int Scalar(string sql) { return Convert.ToInt32(DatabaseHelper.ExecuteScalar(sql)); }
    private static HttpContext Admin(int id = 1, string username = "delete-admin", bool loggedIn = true)
    {
        HttpContext context = new HttpContext(new HttpRequest("", "http://localhost/", ""), new HttpResponse(new StringWriter()));
        SessionStateUtility.AddHttpSessionStateToContext(context, new HttpSessionStateContainer(Guid.NewGuid().ToString("N"),
            new SessionStateItemCollection(), new HttpStaticObjectsCollection(), 20, true, HttpCookieMode.UseCookies, SessionStateMode.InProc, false));
        if (loggedIn) context.Session[SecurityHelper.AdminLoggedIn] = "true";
        if (id > 0) context.Session[SecurityHelper.AdminID] = id;
        if (username != null) context.Session[SecurityHelper.AdminUsername] = username;
        return context;
    }
    private static string PreservedData()
    {
        StringBuilder text = new StringBuilder();
        foreach (string name in new[] { "Admins", "Elections", "ElectionArchives", "ElectionArchiveParticipation", "ElectionArchiveResults",
            "ElectionEligibleStudents", "Votes", "VoteDetails", "Candidates", "Students", "Positions", "ElectionPositions", "OTPRecords" })
        {
            DataTable table = DatabaseHelper.GetDataTable("SELECT * FROM dbo.[" + name + "]");
            table.TableName = name;
            using (StringWriter writer = new StringWriter()) { table.WriteXml(writer, XmlWriteMode.WriteSchema, false); text.Append(writer.ToString()); }
        }
        using (SHA256 hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
    }
    private static void Seed()
    {
        DatabaseHelper.ExecuteNonQuery(@"SET IDENTITY_INSERT dbo.Admins ON;
            INSERT dbo.Admins(AdminID,Username,PasswordHash,FullName,IsActive) VALUES
                (1,'delete-admin',@Hash,'Duplicate Display Name',1),(2,'disabled-admin',@Hash,'Disabled Admin',0),
                (3,'other-admin',@Hash,'Duplicate Display Name',1);
            SET IDENTITY_INSERT dbo.Admins OFF;
            INSERT dbo.Students(StudentID,FullName,PasswordHash,IsActive) VALUES ('a','Fixture A',@Hash,1),('b','Fixture B',@Hash,1);
            INSERT dbo.Positions(PositionName,MaxVotes) VALUES ('Fixture Position',2);
            SET IDENTITY_INSERT dbo.Elections ON;
            INSERT dbo.Elections(ElectionID,ElectionTitle,StartDateTime,EndDateTime,Status,ResultReleaseRule) VALUES
                (10,'Service archive',DATEADD(day,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Draft','AfterClose'),
                (20,'Concurrent archive',DATEADD(day,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Closed','AfterClose'),
                (30,'Ongoing fixture',DATEADD(hour,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Open','Live'),
                (40,'Closed but not archived',DATEADD(day,-2,GETDATE()),DATEADD(day,-1,GETDATE()),'Closed','AfterClose'),
                (50,'Future fixture',DATEADD(day,1,GETDATE()),DATEADD(day,2,GETDATE()),'Open','AfterClose'),
                (60,'Inconsistent open archive fixture',DATEADD(hour,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Open','Live'),
                (70,'Inconsistent final status fixture',DATEADD(day,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Closed','AfterClose'),
                (90,'Web archive',DATEADD(day,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Closed','AfterClose'),
                (100,'Archive <Review> ""2026"" & Council',DATEADD(day,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Closed','AfterClose'),
                (200,'Concurrent row-shift fixture',DATEADD(day,-1,GETDATE()),DATEADD(day,1,GETDATE()),'Closed','AfterClose');
            SET IDENTITY_INSERT dbo.Elections OFF;
            UPDATE dbo.Elections SET IsActive=0 WHERE ElectionID=60;
            INSERT dbo.Candidates(ElectionID,PositionID,CandidateName,IsActive) VALUES (10,1,'Fixture candidate A',1),(10,1,'Fixture candidate B',1);
            INSERT dbo.Votes(StudentID,ElectionID) VALUES ('a',10);
            INSERT dbo.VoteDetails(VoteID,PositionID,CandidateID) SELECT 1,1,CandidateID FROM dbo.Candidates WHERE ElectionID=10;
            INSERT dbo.ElectionEligibleStudents(ElectionID,StudentID,FullName) SELECT 10,StudentID,FullName FROM dbo.Students;
            UPDATE dbo.Elections SET Status='Closed',EligibilityCapturedAt=GETDATE() WHERE ElectionID=10;
            INSERT dbo.ElectionArchives(ElectionID,ElectionTitle,StartDateTime,EndDateTime,OriginalStatus,FinalStatus,ResultReleaseRule,
                OriginalIsActive,ArchivedAtUtc,CloseReason,TotalVoted,HistoryNote)
                SELECT ElectionID,ElectionTitle,StartDateTime,EndDateTime,Status,
                    CASE WHEN ElectionID=70 THEN 'Open' ELSE 'Closed' END,ResultReleaseRule,IsActive,SYSUTCDATETIME(),'AdminClosed',
                    CASE WHEN ElectionID=10 THEN 1 ELSE 0 END,'Disposable fixture'
                FROM dbo.Elections WHERE ElectionID IN (10,20,60,70,90,100,200);
            INSERT dbo.ElectionArchiveParticipation(ElectionID,StudentID,FullName,HasVoted) VALUES (10,'a','Fixture A',1),(10,'b','Fixture B',0);
            INSERT dbo.ElectionArchiveResults(ElectionID,PositionID,PositionName,SortOrder,CandidateID,CandidateName,IsActive,VoteCount,Outcome)
                SELECT 10,1,'Fixture Position',0,CandidateID,CandidateName,1,1,'Tie' FROM dbo.Candidates WHERE ElectionID=10;",
            DatabaseHelper.Parameter("@Hash", PasswordHelper.HashPassword(Password)));
    }
    private static void Compatibility()
    {
        Seed();
        Check(!ElectionArchiveDeletionService.IsInstalled(), "Missing migration detected without automatic schema creation");
        Check(ElectionArchiveDeletionService.SoftDelete(10, Admin()) == ArchiveDeletionResult.NotInstalled, "Missing migration blocks deletion safely");
        Check(ElectionService.GetById(10) != null && ElectionArchiveService.GetById(10).Rows.Count == 1
            && CandidateService.GetElectionsForDropdown().Rows.Count > 0, "Existing schema browsing remains compatible");
    }
    private static void ServiceTests()
    {
        string preserved = PreservedData();
        Check(ElectionArchiveDeletionService.IsInstalled(), "Approved migration detected");
        Check(ElectionArchiveDeletionService.SoftDelete(10, null) == ArchiveDeletionResult.Unauthorized, "Unauthenticated callers rejected");
        Check(ElectionArchiveDeletionService.SoftDelete(10, Admin(1,"delete-admin",false)) == ArchiveDeletionResult.Unauthorized, "Student/non-admin session rejected");
        HttpContext falseFlag = Admin(); falseFlag.Session[SecurityHelper.AdminLoggedIn] = "false";
        Check(ElectionArchiveDeletionService.SoftDelete(10, falseFlag) == ArchiveDeletionResult.Unauthorized, "A false administrator flag is not authorization");
        Check(ElectionArchiveDeletionService.SoftDelete(10, Admin(0,null)) == ArchiveDeletionResult.ReauthenticationRequired, "Legacy sessions must reauthenticate for stable audit identity");
        Check(ElectionArchiveDeletionService.SoftDelete(10, Admin(2,"disabled-admin")) == ArchiveDeletionResult.ReauthenticationRequired, "Disabled administrator cannot delete");
        Check(ElectionArchiveDeletionService.SoftDelete(10, Admin(3,"delete-admin")) == ArchiveDeletionResult.ReauthenticationRequired, "Mismatched ID/username cannot impersonate another admin with same display name");
        foreach (int id in new[] { -1, 0, 30, 40, 50, 60, 70, 999 })
            Check(ElectionArchiveDeletionService.SoftDelete(id, Admin()) == ArchiveDeletionResult.NotClosedArchive,
                "Reject active/future/missing/non-archived/inconsistent target " + id);
        Check(Scalar("SELECT COUNT(*) FROM dbo.ElectionArchiveDeletions") == 0, "All rejected requests leave no deletion or audit record");
        Check(ElectionArchiveDeletionService.SoftDelete(10, Admin()) == ArchiveDeletionResult.Deleted, "Closed archive is soft-deleted, even when historical IsActive flag remains true");
        Check(ElectionArchiveDeletionService.SoftDelete(10, Admin()) == ArchiveDeletionResult.AlreadyDeleted, "Repeated confirmation is idempotent");
        Check(Scalar("SELECT COUNT(*) FROM dbo.ElectionArchiveDeletions WHERE ElectionID=10 AND DeletedByAdminID=1 AND DeletedByUsername='delete-admin' AND DeletedByName='Duplicate Display Name' AND ABS(DATEDIFF(second,DeletedAtUtc,SYSUTCDATETIME()))<60") == 1,
            "Audit stores exact administrator, election and database UTC timestamp");
        Check(ElectionArchiveService.IsArchived(10) && ElectionArchiveDeletionService.IsDeleted(10), "Soft-deleted election remains archived for read-only protection");
        Check(ElectionService.GetById(10) == null && ElectionArchiveService.GetById(10).Rows.Count == 0, "Direct election/archive reads hide deleted archive");
        Check(!ElectionService.GetAll().Any(e => e.ElectionID == 10)
            && !CandidateService.GetElectionsForDropdown().Rows.Cast<DataRow>().Any(r => (int)r["ElectionID"] == 10)
            && !ElectionArchiveService.GetAll().Rows.Cast<DataRow>().Any(r => (int)r["ElectionID"] == 10), "All applicable visible election lists exclude the soft-deleted archive");
        Check(!CandidateService.GetAdminGrid().Rows.Cast<DataRow>().Any(r => (int)r["ElectionID"] == 10), "Candidate grid does not leak hidden election entries; candidates remain stored");
        Check(ElectionArchiveService.GetResults(10).Rows.Count == 0 && ElectionArchiveService.GetParticipation(10,true).Rows.Count == 0,
            "Hidden results/participation are not exposed via direct read methods");
        Check(preserved == PreservedData(), "Success and repeat requests preserve every original election/vote/ballot/candidate/student/position/snapshot row");
        foreach (string sql in new[] { "UPDATE dbo.ElectionArchiveDeletions SET DeletedByName='tamper' WHERE ElectionID=10",
            "DELETE FROM dbo.ElectionArchiveDeletions WHERE ElectionID=10", "UPDATE dbo.Elections SET Status='Open' WHERE ElectionID=10",
            "UPDATE dbo.ElectionArchives SET ElectionTitle='tamper' WHERE ElectionID=10", "DELETE FROM dbo.Votes WHERE ElectionID=10" })
        {
            bool blocked = false; try { DatabaseHelper.ExecuteNonQuery(sql); } catch (SqlException) { blocked = true; }
            Check(blocked, "Immutable audit/archive/voting protections remain enforced");
        }
        ArchiveDeletionResult[] results = new ArchiveDeletionResult[2];
        Parallel.Invoke(() => results[0]=ElectionArchiveDeletionService.SoftDelete(20,Admin()), () => results[1]=ElectionArchiveDeletionService.SoftDelete(20,Admin()));
        Check(results.Count(r=>r==ArchiveDeletionResult.Deleted)==1 && results.Count(r=>r==ArchiveDeletionResult.AlreadyDeleted)==1
            && Scalar("SELECT COUNT(*) FROM dbo.ElectionArchiveDeletions WHERE ElectionID=20")==1, "Concurrent confirmations append exactly one audit record");
        Check(preserved == PreservedData(), "Concurrency and rejected tampering leave original historical records unchanged");
    }
    private sealed class Response { public int Status; public string Body; public string Location; }
    private sealed class Browser
    {
        private CookieContainer cookies = new CookieContainer();
        public Response Get(string path) { return Send(path,null); }
        public Response Post(string path,string html,params string[] fields)
        {
            Dictionary<string,string> form=new Dictionary<string,string>();
            foreach(Match input in Regex.Matches(html,"<input\\b[^>]*>",RegexOptions.IgnoreCase))
                if(Regex.IsMatch(input.Value,"type=\"hidden\"",RegexOptions.IgnoreCase))
                { Match n=Regex.Match(input.Value,"name=\"([^\"]+)\""),v=Regex.Match(input.Value,"value=\"([^\"]*)\"");if(n.Success)form[HttpUtility.HtmlDecode(n.Groups[1].Value)]=HttpUtility.HtmlDecode(v.Groups[1].Value); }
            for(int i=0;i<fields.Length;i+=2)form[fields[i]]=fields[i+1];
            return Send(path,string.Join("&",form.Select(f=>HttpUtility.UrlEncode(f.Key)+"="+HttpUtility.UrlEncode(f.Value)).ToArray()));
        }
        private Response Send(string path,string form)
        {
            HttpWebRequest request=(HttpWebRequest)WebRequest.Create(baseUrl+path);request.CookieContainer=cookies;request.AllowAutoRedirect=false;request.Timeout=30000;
            if(form!=null){request.Method="POST";request.ContentType="application/x-www-form-urlencoded";byte[] b=Encoding.UTF8.GetBytes(form);using(Stream s=request.GetRequestStream())s.Write(b,0,b.Length);}
            HttpWebResponse response;try{response=(HttpWebResponse)request.GetResponse();}catch(WebException e){response=(HttpWebResponse)e.Response;if(response==null)throw;}
            using(response)using(StreamReader reader=new StreamReader(response.GetResponseStream()))return new Response{Status=(int)response.StatusCode,Body=reader.ReadToEnd(),Location=response.Headers["Location"]};
        }
    }
    private static string DeleteTarget(string html,int id)
    {
        // Grid row matching its immutable View Details election ID.
        string row=Regex.Matches(html,"<tr[^>]*>[\\s\\S]*?</tr>").Cast<Match>().Select(m=>m.Value)
            .Single(r=>r.Contains("ElectionArchives.aspx?electionId="+id+"\""));
        return HttpUtility.HtmlDecode(Regex.Match(row,"__doPostBack\\(&#39;([^&]+)&#39;").Groups[1].Value);
    }
    private static void WebTests()
    {
        Browser anon=new Browser();Response gate=anon.Get("/Admin/ElectionArchives.aspx");
        Check(gate.Status==302&&gate.Location.Contains("Login.aspx"),"Archive page rejects unauthorized HTTP access");
        Browser b=new Browser();Response login=b.Get("/Admin/Login.aspx");Response logged=b.Post("/Admin/Login.aspx",login.Body,"txtUsername","delete-admin","txtPassword",Password,"btnLogin","Log In");
        Check(logged.Status==302&&logged.Location.Contains("Dashboard.aspx"),"Existing login issues authenticated stable administrator session");
        Response list=b.Get("/Admin/ElectionArchives.aspx");
        Check(list.Status==200&&list.Body.Contains(">Actions</th>")&&list.Body.Contains("View Details")&&list.Body.Contains("archive-delete-button"),"Real Web Forms archive table loads Actions with View Details and styled Delete");
        Check(b.Get("/Admin/ElectionArchives.aspx?electionId=90").Status==200,"Existing View Details works before deletion");
        string target=DeleteTarget(list.Body,90);
        Check(target.Length>0,"Archive row has server-validated Delete command");
        Check(ElectionArchiveDeletionService.SoftDelete(200,Admin())==ArchiveDeletionResult.Deleted,"Another administrator can remove a leading row between list rendering and selection");
        Response confirm=b.Post("/Admin/ElectionArchives.aspx",list.Body,"__EVENTTARGET",target,"__EVENTARGUMENT","");
        Check(confirm.Status==200&&confirm.Body.Contains("Web archive")&&confirm.Body.Contains("if (true)")&&Scalar("SELECT COUNT(*) FROM dbo.ElectionArchiveDeletions WHERE ElectionID=90")==0,
            "Requesting Delete opens confirmation with actual title and does not delete");
        Response cancel=b.Post("/Admin/ElectionArchives.aspx",confirm.Body,"btnCancelDelete","Cancel");
        Check(cancel.Status==200&&cancel.Body.Contains("if (false)")&&!ElectionArchiveDeletionService.IsDeleted(90),"Cancel closes modal without soft deletion");
        Response noPending=b.Post("/Admin/ElectionArchives.aspx",cancel.Body,"btnConfirmDelete","Delete Election");
        Check(noPending.Status==200&&noPending.Body.Contains("confirm its deletion first")&&!ElectionArchiveDeletionService.IsDeleted(90),"Direct confirmation without pending selection rejected");
        list=b.Get("/Admin/ElectionArchives.aspx");target=DeleteTarget(list.Body,90);
        confirm=b.Post("/Admin/ElectionArchives.aspx",list.Body,"__EVENTTARGET",target,"__EVENTARGUMENT","");
        Response done=b.Post("/Admin/ElectionArchives.aspx",confirm.Body,"btnConfirmDelete","Delete Election");
        Check(done.Status==200&&done.Body.Contains("deleted from visible lists")&&!done.Body.Contains("ElectionArchives.aspx?electionId=90\""),"Confirm soft-deletes fixture, closes modal, shows success and refreshes archive list");
        Check(b.Get("/Admin/ElectionArchives.aspx?electionId=90").Status==404,"Direct soft-deleted archive URL returns not found");
        foreach(string page in new[]{"Dashboard.aspx","ManageElections.aspx","ManagePositions.aspx","ManageCandidates.aspx","ManageStudents.aspx","Results.aspx","ElectionArchives.aspx"})
            Check(b.Get("/Admin/"+page).Status==200,"Existing admin page loads: "+page);
        Response manage=b.Get("/Admin/ManageElections.aspx");Check(!manage.Body.Contains("Web archive"),"Manage Elections hides deleted fixture");
        Response result=b.Get("/Admin/Results.aspx");Check(!result.Body.Contains("Web archive"),"Result selection hides deleted fixture");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET IsActive=0 WHERE ElectionID=30");
        Check(ElectionService.GetVotingElection().ElectionID==100,"Latest-election fallback selects highest visible fixture before deletion");
    }
    public static int Main(string[] args)
    {
        try
        {
            using(SqlConnection safety=DatabaseHelper.CreateConnection())Check(safety.Database.StartsWith("STIArchiveDeleteTests_",StringComparison.Ordinal),"Safety: refuse all mutations outside disposable test database");
            if(args[0]=="compat")Compatibility();
            else if(args[0]=="after-browser")
            {
                Check(Scalar("SELECT COUNT(*) FROM dbo.ElectionArchiveDeletions WHERE ElectionID=100")==1,"Browser confirmation appends exactly one deletion audit record");
                Check(ElectionArchiveService.IsArchived(100)&&Scalar("SELECT COUNT(*) FROM dbo.ElectionArchives WHERE ElectionID=100")==1,"Browser deletion preserves original archived snapshot");
                Check(ElectionService.GetVotingElection().ElectionID==70,"Latest-election fallback excludes soft-deleted fixtures without changing remaining election order");
            }
            else {baseUrl=args[1];ServiceTests();WebTests();}
            Console.WriteLine("PASS: "+checks+" assertions. Actual application records were never used for deletion tests.");return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
