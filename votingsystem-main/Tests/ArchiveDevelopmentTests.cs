using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;
using System.Xml;
using STIVotingSystem.Classes;

internal static class ArchiveDevelopmentTests
{
    private static string url, configPath, token;
    private static int checks, position, expired, expiredCandidate, alreadyClosed;
    private static string originalFingerprint;
    private static readonly string Password="Fixture-only!" + Guid.NewGuid().ToString("N");

    private static int Main(string[] args)
    {
        try
        {
            url=args[0]; configPath=Path.GetFullPath(args[1]); token=args[2];
            string expected=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"site","Web.config"));
            if (!string.Equals(configPath,expected,StringComparison.OrdinalIgnoreCase))
                throw new Exception("Refusing to modify any config outside the runner's copied test site.");
            using (SqlConnection conn=DatabaseHelper.CreateConnection())
            {
                conn.Open();
                if (!conn.Database.StartsWith("STIVotingTests_",StringComparison.Ordinal))
                    throw new Exception("Refusing to seed a non-disposable database.");
            }
            TestPolicyMatrix();
            Seed();
            if (args[3] == "Release") TestReleaseBuild();
            else
            {
                TestLocalPause();
                TestManualCloseAndVotingSecurity();
                TestProductionFallbackAndReenable();
            }
            Console.WriteLine("PASS: {0} automatic-archive development-policy assertions ({1}); actual STIVotingSystem untouched.",checks,args[3]);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static void Check(bool condition,string label)
    {
        if (!condition) throw new Exception("FAIL: " + label);
        checks++; Console.WriteLine("PASS: " + label);
    }

    private static void TestPolicyMatrix()
    {
        MethodInfo policy=typeof(ElectionArchiveService).GetMethod("EvaluateAutomaticArchivingPolicy",BindingFlags.NonPublic|BindingFlags.Static);
        Check(policy != null,"Central development-only policy exists");
        Func<string,bool[],bool> enabled=delegate(string value,bool[] flags) {
            return (bool)policy.Invoke(null,new object[] {value,flags[0],flags[1],flags[2],flags[3],flags[4],flags[5]});
        };
        bool[] local={true,true,true,true,true,false};
        Check(!enabled("false",local),"Explicit false pauses only a verified local Debug/IIS Express context");
        Check(enabled("true",local),"True always enables automatic archiving");
        foreach (string value in new string[] {null,"","invalid","0"})
            Check(enabled(value,local),"Missing/invalid configuration defaults to enabled: " + (value ?? "missing"));
        string[] labels={"Release build","debug=false","full IIS / other process","remote request","non-loopback host/server","forwarded/proxy request"};
        for (int i=0;i<local.Length;i++)
        {
            bool[] flags=(bool[])local.Clone(); flags[i]=!flags[i];
            Check(enabled("false",flags),"False cannot disable automatic archiving for " + labels[i]);
        }
        Check(ElectionArchiveService.AutomaticArchivingEnabled,"No HTTP context (service/job) cannot pause archiving");
    }

    private static void Seed()
    {
        Check(ElectionArchiveService.IsInstalled(),"Migration installed ONLY in disposable test database");
        foreach (string id in new[] {"policy-voter","policy-nonvoter"})
            Check(StudentService.Insert(new Student {StudentID=id,FullName=id,IsActive=true},Password),"Create isolated account " + id);
        DatabaseHelper.ExecuteNonQuery("INSERT dbo.Admins (Username,PasswordHash,FullName) VALUES ('policy-admin',@Hash,'Policy Admin')",
            DatabaseHelper.Parameter("@Hash",PasswordHelper.HashPassword(Password)));
        position=ElectionService.CreatePosition(new Position {PositionName="Policy President",MaxVotes=1,IsActive=true});
        expired=NewElection("Existing expired Open fixture");
        expiredCandidate=AddCandidate(expired);
        Check(ElectionService.SetStatus(expired,"Open"),"Open isolated fixture and capture its electorate");
        Check(VotingService.CastVote("policy-voter",expired,Ballot(expiredCandidate)) == VoteResult.Success,"Save a fixture vote before its deadline");
        // Change only disposable fixture dates to simulate the user's overdue election.
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET EndDateTime=DATEADD(day,-1,GETDATE()) WHERE ElectionID=@ID",DatabaseHelper.Parameter("@ID",expired));
        alreadyClosed=NewElection("Existing stored Closed fixture");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET Status='Closed' WHERE ElectionID=@ID",DatabaseHelper.Parameter("@ID",alreadyClosed));
        originalFingerprint=Fingerprint();
    }

    private static int NewElection(string title)
    {
        return ElectionService.CreateElection(new Election {ElectionTitle=title,Status="Draft",StartDateTime=DateTime.Now.AddDays(-2),
            EndDateTime=DateTime.Now.AddHours(2),ResultReleaseRule="AfterClose"});
    }

    private static int AddCandidate(int electionId)
    {
        Check(CandidateService.Insert(new Candidate {ElectionID=electionId,PositionID=position,CandidateName="Policy Candidate",IsActive=true}),"Create isolated candidate");
        return Convert.ToInt32(DatabaseHelper.ExecuteScalar("SELECT MAX(CandidateID) FROM dbo.Candidates"));
    }

    private static Dictionary<int,List<int>> Ballot(int candidateId)
    {
        return new Dictionary<int,List<int>> {{position,new List<int> {candidateId}}};
    }

    private static string Fingerprint()
    {
        DataTable table=DatabaseHelper.GetDataTable(@"SELECT e.ElectionTitle,e.Status,e.StartDateTime,e.EndDateTime,
            (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(*)) FROM dbo.Candidates WHERE ElectionID=@ID) AS Candidates,
            (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(*)) FROM dbo.Votes WHERE ElectionID=@ID) AS Votes,
            (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(vd.VoteDetailID,vd.VoteID,vd.PositionID,vd.CandidateID)) FROM dbo.VoteDetails vd JOIN dbo.Votes v ON v.VoteID=vd.VoteID WHERE v.ElectionID=@ID) AS Details
            FROM dbo.Elections e WHERE e.ElectionID=@ID",DatabaseHelper.Parameter("@ID",expired));
        List<string> fields=new List<string>();
        foreach (object value in table.Rows[0].ItemArray)
            fields.Add(value is DateTime ? ((DateTime)value).Ticks.ToString() : Convert.ToString(value));
        return string.Join("|",fields.ToArray());
    }

    private static Reply Probe(string operation,int id)
    {
        return new Browser().Get("/ArchivePolicyProbe.aspx?token=" + token + "&operation=" + operation + "&id=" + id);
    }

    private static void WaitForPolicy(bool enabled)
    {
        string expected="AutomaticEnabled=" + (enabled ? "true" : "false");
        for (int attempt=0;attempt<40;attempt++)
        {
            try
            {
                Reply reply=Probe("read",expired);
                if (reply.Status == 200 && reply.Body.Contains(expected)) return;
                if (reply.Status == 500) throw new Exception("Probe failed: " + reply.Body);
            }
            catch (WebException) { }
            Thread.Sleep(250); // Only wait for this disposable IIS application's startup/recycle.
        }
        throw new Exception("IIS Express policy did not become " + expected);
    }

    private static Browser LoginAdmin()
    {
        Browser admin=new Browser(); Reply page=admin.Get("/Admin/Login.aspx");
        Check(admin.Post("/Admin/Login.aspx",page.Body,new Dictionary<string,string> {
            {"txtUsername","policy-admin"},{"txtPassword",Password},{"btnLogin","Log In"}
        }).Location == "/Admin/Dashboard.aspx","Existing admin login works with local pause");
        return admin;
    }

    private static void TestLocalPause()
    {
        WaitForPolicy(false);
        Check(Probe("read",expired).Body.Contains("AutomaticEnabled=false"),"Actual debug-enabled loopback IIS Express request honours false");
        Browser admin=LoginAdmin();
        foreach (string page in new[] {"Dashboard","ManageElections","ManageCandidates","ManageStudents","Results","ElectionArchives"})
            Check(admin.Get("/Admin/" + page + ".aspx").Status == 200,"Admin page remains accessible during pause: " + page);
        Check(admin.Get("/Admin/ElectionArchives.aspx").Body.Contains("automatic archiving is paused"),"Archive page explains local pause instead of disabling access");
        Check(new Browser().Get("/Default.aspx").Status == 200,"Public page remains accessible during pause");
        foreach (string operation in new[] {"reconcile","archive","edit-election","set-open"})
        {
            Reply reply=Probe(operation,expired);
            Check(reply.Status == 200 && reply.Body.Contains("Result=false"),"No automatic archive via service path: " + operation);
        }
        foreach (string operation in new[] {"candidate-toggle","candidate-edit","candidate-insert"})
        {
            Reply reply=Probe(operation,expiredCandidate);
            Check(reply.Status == 200 && reply.Body.Contains("Result=false"),"Finished candidate remains protected without implicit archiving: " + operation);
        }
        Check(Probe("archive",alreadyClosed).Body.Contains("Result=false"),"Automatic direct archive of already Closed election also respects pause");
        Check(!ElectionArchiveService.IsArchived(expired) && !ElectionArchiveService.IsArchived(alreadyClosed)
            && ElectionService.GetById(expired).Status == "Open" && ElectionService.GetById(alreadyClosed).Status == "Closed"
            && originalFingerprint == Fingerprint(),"All entry points preserve original test election status/dates/candidates/votes/details");
        Check(VotingService.CastVote("policy-nonvoter",expired,Ballot(expiredCandidate)) == VoteResult.ElectionNotOpen,
            "Pause never bypasses the expired voting deadline");
        Check(VotingService.CastVote("policy-voter",expired,Ballot(expiredCandidate)) == VoteResult.AlreadyVoted,
            "Existing duplicate-vote prevention remains intact");
    }

    private static void TestManualCloseAndVotingSecurity()
    {
        int manual=NewElection("Separate manual-close fixture"); int candidate=AddCandidate(manual);
        Check(ElectionService.SetStatus(manual,"Open"),"Open a separate active fixture for manual close");
        Check(StudentService.Insert(new Student {StudentID="policy-late",FullName="Late student",IsActive=true},Password),"Register a late fixture student");
        Check(VotingService.CastVote("policy-late",manual,Ballot(candidate)) == VoteResult.StudentInactive,"Pause never bypasses the frozen eligibility cutoff");
        Check(VotingService.CastVote("policy-voter",manual,Ballot(candidate)) == VoteResult.Success,"Eligible student can still vote in an active election");
        Check(VotingService.CastVote("policy-voter",manual,Ballot(candidate)) == VoteResult.AlreadyVoted,"Duplicate ballot still rejected in active election");
        Browser admin=LoginAdmin(); Reply page=admin.Get("/Admin/ManageElections.aspx");
        Match row=Regex.Match(page.Body,@"<tr\b[^>]*>\s*<td>" + manual + @"</td>.*?</tr>",RegexOptions.Singleline);
        Match close=Regex.Match(row.Value,"name=\"([^\"]*btnClose)\"");
        Check(close.Success,"Authorized admin retains manual Close action during pause");
        Reply result=admin.Post("/Admin/ManageElections.aspx",page.Body,new Dictionary<string,string> {{HttpUtility.HtmlDecode(close.Groups[1].Value),"Close"}});
        Check(result.Status == 200 && result.Body.Contains("Election closed and archived") && ElectionArchiveService.IsArchived(manual),
            "Actual admin Close still closes AND archives despite automatic pause");
        Check(VotingService.CastVote("policy-nonvoter",manual,Ballot(candidate)) == VoteResult.ElectionNotOpen,"Manual closure still prevents subsequent votes");
        Reply details=admin.Get("/Admin/ElectionArchives.aspx?electionId=" + manual);
        Check(details.Status == 200 && details.Body.Contains("policy-voter") && details.Body.Contains("policy-nonvoter") && details.Body.Contains("Winner"),
            "Existing archive details remain accessible with voters/non-voters/results during pause");
        Check(!ElectionArchiveService.IsArchived(expired) && originalFingerprint == Fingerprint(),"Manual close of another election does not touch existing expired test election");
        Check(new Browser().Get("/Admin/ElectionArchives.aspx").Location == "/Admin/Login.aspx","Pause does not bypass admin-only archives");
    }

    private static void SetConfig(string automatic,bool debug)
    {
        XmlDocument document=new XmlDocument(); document.Load(configPath);
        document.SelectSingleNode("/configuration/appSettings/add[@key='EnableAutomaticElectionArchiving']/@value").Value=automatic;
        document.SelectSingleNode("/configuration/system.web/compilation/@debug").Value=debug ? "true" : "false";
        document.Save(configPath);
    }

    private static void TestProductionFallbackAndReenable()
    {
        SetConfig("false",false);
        WaitForPolicy(true);
        Check(ElectionArchiveService.IsArchived(expired) && ElectionArchiveService.IsArchived(alreadyClosed),
            "Production-like debug=false ignores false and automatically archives expired/closed fixtures");
        Check(ElectionService.GetById(expired).Status == "Closed" && VotingService.HasVoted("policy-voter",expired),"Production fallback preserves ballots while finalizing election");

        SetConfig("false",true); WaitForPolicy(false);
        int enabled=NewElection("Explicit re-enable fixture");
        DatabaseHelper.ExecuteNonQuery("UPDATE dbo.Elections SET EndDateTime=DATEADD(day,-1,GETDATE()) WHERE ElectionID=@ID",DatabaseHelper.Parameter("@ID",enabled));
        Check(new Browser().Get("/Default.aspx").Status == 200 && !ElectionArchiveService.IsArchived(enabled),"Local pause resumes only in approved Debug context");
        SetConfig("true",true); WaitForPolicy(true);
        Check(ElectionArchiveService.IsArchived(enabled) && ElectionService.GetById(enabled).Status == "Closed", "Changing to true restores automatic catch-up on next page request");

        SetConfig("missing-invalid-value",true); WaitForPolicy(true);
        Check(Probe("read",enabled).Body.Contains("AutomaticEnabled=true"),"Actual HTTP invalid configuration fails safe to enabled");
    }

    private static void TestReleaseBuild()
    {
        // The copied Web.config explicitly says false and debug=true. The DLL is Release.
        WaitForPolicy(true);
        Check(Probe("read",expired).Body.Contains("AutomaticEnabled=true"),"Actual Release DLL cannot pause even with false, debug=true and localhost IIS Express");
        Check(ElectionArchiveService.IsArchived(expired) && ElectionArchiveService.IsArchived(alreadyClosed)
            && ElectionService.GetById(expired).Status == "Closed", "Release build performs automatic expiry/closed reconciliation");
        Check(VotingService.HasVoted("policy-voter",expired),"Release reconciliation preserves original voting record");
    }

    private sealed class Reply { public int Status; public string Body,Location; }
    private sealed class Browser
    {
        private readonly CookieContainer cookies=new CookieContainer();
        public Reply Get(string path) { return Send(path,null); }
        public Reply Post(string path,string html,Dictionary<string,string> fields)
        {
            Dictionary<string,string> form=new Dictionary<string,string>();
            foreach (Match input in Regex.Matches(html,"<input\\b[^>]*>",RegexOptions.IgnoreCase))
            {
                if (!Regex.IsMatch(input.Value,"type=\"hidden\"",RegexOptions.IgnoreCase)) continue;
                Match name=Regex.Match(input.Value,"name=\"([^\"]+)\""); Match value=Regex.Match(input.Value,"value=\"([^\"]*)\"");
                if (name.Success) form[HttpUtility.HtmlDecode(name.Groups[1].Value)]=HttpUtility.HtmlDecode(value.Groups[1].Value);
            }
            foreach (KeyValuePair<string,string> field in fields) form[field.Key]=field.Value;
            List<string> encoded=new List<string>();
            foreach (KeyValuePair<string,string> field in form) encoded.Add(HttpUtility.UrlEncode(field.Key) + "=" + HttpUtility.UrlEncode(field.Value));
            return Send(path,string.Join("&",encoded.ToArray()));
        }
        private Reply Send(string path,string form)
        {
            HttpWebRequest request=(HttpWebRequest)WebRequest.Create(url + path); request.CookieContainer=cookies; request.AllowAutoRedirect=false; request.Timeout=30000;
            if (form != null)
            {
                request.Method="POST"; request.ContentType="application/x-www-form-urlencoded"; byte[] bytes=Encoding.UTF8.GetBytes(form); request.ContentLength=bytes.Length;
                using (Stream stream=request.GetRequestStream()) stream.Write(bytes,0,bytes.Length);
            }
            HttpWebResponse response;
            try { response=(HttpWebResponse)request.GetResponse(); }
            catch (WebException ex) { response=ex.Response as HttpWebResponse; if (response == null) throw; }
            using (response) using (StreamReader reader=new StreamReader(response.GetResponseStream()))
                return new Reply {Status=(int)response.StatusCode,Body=reader.ReadToEnd(),Location=response.Headers["Location"]};
        }
    }
}
