param([string]$Backup = 'Backups\ManageCandidates-20261126-141854')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
. (Join-Path $PSScriptRoot 'Find-MSBuild.ps1')
$run = Join-Path "$env:LOCALAPPDATA\Temp\opencode" ('STICandidatesReadOnly_' + [Guid]::NewGuid().ToString('N'))
$site = Join-Path $run 'site'
$server = $null
$before = $null
[void](New-Item -ItemType Directory -Path (Join-Path $run 'build'))
[xml]$config = Get-Content -LiteralPath (Join-Path $root 'Web.config')
if (($config.configuration.appSettings.add | Where-Object { $_.key -eq 'EnableAutomaticElectionArchiving' }).value -ne 'false') { throw 'Automatic archiving must stay paused for read-only verification.' }
$connection = New-Object System.Data.SqlClient.SqlConnection($config.configuration.connectionStrings.add.connectionString)
function Read-Table([string]$sql) {
    $cmd = $connection.CreateCommand(); $cmd.CommandText = $sql
    $adapter = New-Object System.Data.SqlClient.SqlDataAdapter($cmd); $table = New-Object System.Data.DataTable
    try { [void]$adapter.Fill($table); return ,$table } finally { $adapter.Dispose(); $cmd.Dispose() }
}
function Hash-Table($table, [string]$name) {
    $table.TableName = $name; $table.Locale = [Globalization.CultureInfo]::InvariantCulture
    $writer = New-Object System.IO.StringWriter([Globalization.CultureInfo]::InvariantCulture); $sha = [Security.Cryptography.SHA256]::Create()
    try { $table.WriteXml($writer, [Data.XmlWriteMode]::WriteSchema, $false); return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($writer.ToString())))).Replace('-', '') }
    finally { $writer.Dispose(); $sha.Dispose() }
}
function Get-Fingerprint {
    $result = @()
    $tables = Read-Table "SELECT name FROM sys.tables WHERE schema_id=SCHEMA_ID('dbo') AND is_ms_shipped=0 ORDER BY name"
    foreach ($row in $tables.Rows) {
        $name = [string]$row.name
        $keys = Read-Table ("SELECT c.name FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE i.is_primary_key=1 AND i.object_id=OBJECT_ID('dbo." + $name.Replace("'", "''") + "') ORDER BY ic.key_ordinal")
        $order = (@($keys.Rows | ForEach-Object { '[' + ([string]$_.name).Replace(']', ']]') + ']' })) -join ','
        if (!$order) { throw ('Missing primary key: ' + $name) }
        $data = Read-Table ('SELECT * FROM dbo.[' + $name.Replace(']', ']]') + '] ORDER BY ' + $order)
        $result += [pscustomobject]@{ Name = $name; Rows = $data.Rows.Count; SHA256 = Hash-Table $data $name }
    }
    $metadata = Read-Table "SELECT s.name AS SchemaName,o.name AS ObjectName,o.type_desc,o.modify_date,m.definition FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id WHERE o.is_ms_shipped=0 ORDER BY s.name,o.name,o.type_desc"
    return [pscustomobject]@{ Tables = $result; SchemaSHA256 = Hash-Table $metadata 'SchemaMetadata' }
}
try {
    & node (Join-Path $PSScriptRoot 'Verify-ManageCandidatesScope.cjs') $Backup
    if ($LASTEXITCODE -ne 0) { throw 'Scope/business-handler preservation failed.' }
    $connection.Open(); $before = Get-Fingerprint
    $before | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $run 'before.json') -Encoding UTF8
    & $msbuild @msbuildArgs (Join-Path $root 'STIVotingSystem.csproj') /t:Build /p:Configuration=Debug "/p:OutputPath=$run\build\\" "/p:IntermediateOutputPath=$run\obj\\" /restore /nologo /verbosity:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
    [void](New-Item -ItemType Directory -Path $site)
    foreach ($name in @('Admin','Student','Controls','Content','Web.config','Global.asax','Default.aspx','ErrorPage.htm','Uploads')) {
        if (Test-Path (Join-Path $root $name)) { Copy-Item (Join-Path $root $name) $site -Recurse }
    }
    Copy-Item (Join-Path $run 'build') (Join-Path $site 'bin') -Recurse
    $baseline = Join-Path $site 'CandidateBaseline'
    [void](New-Item -ItemType Directory -Path (Join-Path $baseline 'Admin'))
    Copy-Item (Join-Path $root "$Backup\Admin\ManageCandidates.aspx") (Join-Path $baseline 'Admin\ManageCandidates.aspx')
    Copy-Item (Join-Path $root "$Backup\Content") $baseline -Recurse
    $token = [Guid]::NewGuid().ToString('N')
    # These two token-gated helpers exist ONLY in the copied temporary site.
    # They set a test session/read existing records. No accounts/records are created.
    $probe = @'
<%@ Page Language="C#" %>
<%@ Import Namespace="STIVotingSystem.Classes" %>
<%@ Import Namespace="System.Data" %>
<script runat="server">
protected void Page_Load(object sender, System.EventArgs e) {
    if (!Request.IsLocal || Request.QueryString["token"] != "__TOKEN__") { Response.StatusCode=404; return; }
    if (ElectionArchiveService.AutomaticArchivingEnabled) throw new System.Exception("Read-only guard: automatic archiving must be paused.");
    Session[SecurityHelper.AdminLoggedIn]="true";
    Session[SecurityHelper.AdminName]="Read-only candidate verification";
    Election current=ElectionService.GetVotingElection();
    var records=new System.Collections.Generic.List<object>();
    foreach(DataRow row in CandidateService.GetAdminGrid().Rows) {
        Candidate detail=CandidateService.GetById((int)row["CandidateID"]);
        records.Add(new { CandidateID=(int)row["CandidateID"], ElectionID=(int)row["ElectionID"], PositionID=detail.PositionID,
            CandidateName=System.Convert.ToString(row["CandidateName"]), ElectionTitle=System.Convert.ToString(row["ElectionTitle"]),
            PositionName=System.Convert.ToString(row["PositionName"]), PartyName=System.Convert.ToString(row["PartyName"]),
            Program=System.Convert.ToString(row["Program"]), YearLevel=System.Convert.ToString(row["YearLevel"]),
            StudentID=System.Convert.ToString(row["StudentID"]), Status=System.Convert.ToString(row["Status"]),
            Platform=detail.Platform??"", PhotoPath=detail.PhotoPath??"", CanEdit=!ElectionArchiveService.IsArchived(detail.ElectionID) });
    }
    Response.ContentType="application/json";
    Response.Write(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {
        caption=current==null?"No active election":current.ElectionTitle,
        status=current==null?"":ElectionService.EffectiveStatus(current), records=records
    }));
}
</script>
'@
    $probe.Replace('__TOKEN__', $token) | Set-Content (Join-Path $site 'CandidateTestSession.aspx') -Encoding UTF8
    # If the real visible rows are archived, exercise the EXISTING read-only Edit
    # handler through a test-only preview. Production buttons remain hidden by
    # the unchanged CanEdit policy. Never invoke valid Save or Toggle on real data.
    $preview = Get-Content (Join-Path $site 'Admin\ManageCandidates.aspx') -Raw
    $preview = $preview.Replace('AutoEventWireup="true"', 'AutoEventWireup="true" OnLoadComplete="Preview_LoadComplete"')
    $preview += @'
<script runat="server">
protected void Preview_LoadComplete(object sender, System.EventArgs e) {
    if(!Request.IsLocal || Request.QueryString["token"]!="__TOKEN__") { Response.StatusCode=404; return; }
    if(IsPostBack) return;
    int id; if(!int.TryParse(Request.QueryString["id"],out id)) return;
    gvCandidates_RowCommand(gvCandidates,new System.Web.UI.WebControls.GridViewCommandEventArgs(gvCandidates,
        new System.Web.UI.WebControls.CommandEventArgs("EditRow",id.ToString(System.Globalization.CultureInfo.InvariantCulture))));
}
</script>
'@
    $preview.Replace('__TOKEN__', $token) | Set-Content (Join-Path $site 'Admin\CandidateEditPreview.aspx') -Encoding UTF8
    & (Join-Path $framework 'aspnet_compiler.exe') -nologo -errorstack -v / -p $site (Join-Path $run 'compiled')
    if ($LASTEXITCODE -ne 0) { throw 'Web Forms precompilation failed.' }
    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback), 0
    $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()
    $server = Start-Process 'C:\Program Files\IIS Express\iisexpress.exe' -ArgumentList "/path:`"$site`"", "/port:$port", '/systray:false' -PassThru -RedirectStandardOutput (Join-Path $run 'iis-output.log') -RedirectStandardError (Join-Path $run 'iis-error.log')
    & node (Join-Path $PSScriptRoot 'Verify-ManageCandidatesReadOnly.cjs') "http://localhost:$port" $token $run
    if ($LASTEXITCODE -ne 0) { throw 'Candidate browser checks failed.' }
    # Side-by-side visual review artifact: original reference vs actual DB-backed
    # page. Do not substitute fixture names/photos just to mimic the reference.
    $reference = [Drawing.Image]::FromFile((Join-Path $root 'UI-References\Admin Portal - Manage Candidates.png'))
    $actual = [Drawing.Image]::FromFile((Join-Path $run 'candidates-1300.png'))
    $canvas = New-Object Drawing.Bitmap ($reference.Width + $actual.Width), ([Math]::Max($reference.Height,$actual.Height))
    $graphics = [Drawing.Graphics]::FromImage($canvas)
    try {
        $graphics.Clear([Drawing.Color]::White)
        $graphics.DrawImage($reference,0,0,$reference.Width,$reference.Height)
        $graphics.DrawImage($actual,$reference.Width,0,$actual.Width,$actual.Height)
        $canvas.Save((Join-Path $run 'candidates-reference-side-by-side.png'),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose();$canvas.Dispose();$actual.Dispose();$reference.Dispose() }
} finally {
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id }
    if ($connection.State -eq [Data.ConnectionState]::Open -and $null -ne $before) {
        $after = Get-Fingerprint
        $after | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $run 'after.json') -Encoding UTF8
        if (($before | ConvertTo-Json -Depth 6 -Compress) -ne ($after | ConvertTo-Json -Depth 6 -Compress)) { $connection.Dispose(); throw 'Database/schema fingerprints changed; investigate concurrent activity.' }
        Write-Host ('PASS: All '+$after.Tables.Count+' database table fingerprints and schema metadata are unchanged.')
    }
    $connection.Dispose()
    Write-Host "Candidate verification artifacts: $run"
}
