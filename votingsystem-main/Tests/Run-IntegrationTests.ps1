param(
    [string]$SqlServer = 'localhost',
    [string]$IisExpress = 'C:\Program Files\IIS Express\iisexpress.exe',
    [switch]$BrowserTests,
    [switch]$MotionBrowserTests,
    [switch]$PositionBrowserTests,
    [switch]$ArchiveTests,
    [switch]$LiveSchema,
    [switch]$ArchiveDevelopmentTests,
    [switch]$ReleaseBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
. (Join-Path $PSScriptRoot 'Find-MSBuild.ps1')
$database = 'STIVotingTests_' + [Guid]::NewGuid().ToString('N')
$tempRoot = Join-Path $env:LOCALAPPDATA 'Temp\opencode'
$run = Join-Path $tempRoot $database
$site = Join-Path $run 'site'
$build = Join-Path $run 'build'
$server = $null
$created = $false
$probeToken = [Guid]::NewGuid().ToString('N')

function Invoke-Sql([string]$catalog, [string]$sql) {
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = $SqlServer
    $builder['Initial Catalog'] = $catalog
    $builder['Integrated Security'] = $true
    $connection = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandText = $sql
        $command.CommandTimeout = 60
        [void]$command.ExecuteNonQuery()
    } finally { $connection.Dispose() }
}

try {
    # Build outside the running site: do not replace its DLL or restart its sessions.
    New-Item -ItemType Directory -Path $build -Force | Out-Null
    $configuration = if ($ReleaseBuild) { 'Release' } else { 'Debug' }
    & $msbuild @msbuildArgs (Join-Path $root 'STIVotingSystem.csproj') /t:Build "/p:Configuration=$configuration" "/p:OutputPath=$build\\" "/p:IntermediateOutputPath=$run\obj\\" /restore /nologo /verbosity:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
    New-Item -ItemType Directory -Path $site -Force | Out-Null
    foreach ($name in @('Admin', 'Student', 'Controls', 'Content', 'Web.config', 'Global.asax', 'Default.aspx', 'ErrorPage.htm')) {
        Copy-Item (Join-Path $root $name) $site -Recurse
    }
    Copy-Item $build (Join-Path $site 'bin') -Recurse

    # Only create/drop the uniquely named test database, never the application's database.
    Invoke-Sql 'master' "CREATE DATABASE [$database]"
    $created = $true
    if ($LiveSchema) {
        $schema = Get-Content (Join-Path $root 'Database\CreateSTIVotingSystem.sql') -Raw
        $start = $schema.IndexOf('CREATE TABLE dbo.Admins')
        $end = $schema.IndexOf('/* =========================================================================', $start)
    } else {
        $schema = Get-Content (Join-Path $root 'Database_Scripts\Schema.sql') -Raw
        $start = $schema.IndexOf('CREATE TABLE dbo.Elections')
        $end = $schema.IndexOf('-- ============================ SEED DATA')
    }
    foreach ($batch in [regex]::Split($schema.Substring($start, $end - $start), '(?m)^GO\s*$')) {
        if ($batch.Trim()) { Invoke-Sql $database $batch }
    }

    if ($ArchiveTests -or $ArchiveDevelopmentTests) {
        # Seed BEFORE migration to prove it adds schema without backfilling/reclassifying history.
        Invoke-Sql $database "INSERT dbo.Elections (ElectionTitle, StartDateTime, EndDateTime, Status) VALUES ('Pre-migration election', DATEADD(day,-2,GETDATE()), DATEADD(day,-1,GETDATE()), 'Open')"
        $migration = Get-Content (Join-Path $root 'Database_Scripts\AddElectionArchives.sql') -Raw
        Invoke-Sql $database $migration
        Invoke-Sql $database $migration
    }

    $configPath = Join-Path $site 'Web.config'
    [xml]$config = Get-Content $configPath
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = $SqlServer
    $builder['Initial Catalog'] = $database
    $builder['Integrated Security'] = $true
    $builder['MultipleActiveResultSets'] = $true
    $config.configuration.connectionStrings.add.connectionString = $builder.ConnectionString
    $config.configuration.'system.web'.customErrors.mode = 'Off'
    # Existing archive suite verifies enabled behaviour; the new suite verifies the pause.
    $automatic = $config.configuration.appSettings.add | Where-Object { $_.key -eq 'EnableAutomaticElectionArchiving' }
    $automatic.value = if ($ArchiveTests -and !$ArchiveDevelopmentTests) { 'true' } else { 'false' }
    $config.Save($configPath)

    if ($ArchiveDevelopmentTests) {
        # Test-only probe in the disposable copied site. Never copied into the real site.
        # A per-run token prevents other local requests from exercising fixture mutations.
        $probe = @'
<%@ Page Language="C#" EnableSessionState="False" %>
<%@ Import Namespace="STIVotingSystem.Classes" %>
<script runat="server">
protected void Page_Load(object sender, EventArgs e)
{
    if (Request.QueryString["token"] != "__TOKEN__") { Response.StatusCode=404; return; }
    Response.ContentType="text/plain";
    Response.Write("AutomaticEnabled=" + (ElectionArchiveService.AutomaticArchivingEnabled ? "true" : "false"));
    int id;
    if (!int.TryParse(Request.QueryString["id"], out id)) return;
    string operation=Request.QueryString["operation"];
    bool result=false;
    if (operation == "reconcile") ElectionArchiveService.ReconcileExpiredElections();
    else if (operation == "archive") result=ElectionArchiveService.ArchiveElection(id);
    else if (operation == "edit-election") {
        Election election=ElectionService.GetById(id);
        election.ElectionTitle="This expired fixture must not change";
        result=ElectionService.UpdateElection(election);
    }
    else if (operation == "set-open") result=ElectionService.SetStatus(id, "Open");
    else if (operation == "candidate-toggle") result=CandidateService.SetActive(id, false);
    else if (operation == "candidate-edit") {
        Candidate candidate=CandidateService.GetById(id);
        candidate.CandidateName="This expired candidate must not change";
        result=CandidateService.Update(candidate);
    }
    else if (operation == "candidate-insert") {
        Candidate candidate=CandidateService.GetById(id);
        candidate.CandidateID=0;
        candidate.CandidateName="Must not be inserted into an expired election";
        result=CandidateService.Insert(candidate);
    }
    Response.Write(";Result=" + (result ? "true" : "false"));
}
</script>
'@
        $probe.Replace('__TOKEN__', $probeToken) | Set-Content -LiteralPath (Join-Path $site 'ArchivePolicyProbe.aspx') -Encoding UTF8
    }

    $exe = Join-Path $run 'IntegrationTests.exe'
    $testSource = if ($ArchiveDevelopmentTests) { 'ArchiveDevelopmentTests.cs' } elseif ($ArchiveTests) { 'ArchiveIntegrationTests.cs' } else { 'IntegrationTests.cs' }
    & (Join-Path $framework 'csc.exe') /nologo /target:exe "/out:$exe" "/reference:$(Join-Path $build 'STIVotingSystem.dll')" /reference:System.Web.dll /reference:System.Configuration.dll /reference:System.Data.dll (Join-Path $PSScriptRoot $testSource)
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    Copy-Item (Join-Path $build 'STIVotingSystem.dll') $run
    $config.Save("$exe.config")

    & (Join-Path $framework 'aspnet_compiler.exe') -nologo -errorstack -v / -p $site (Join-Path $run 'compiled')
    if ($LASTEXITCODE -ne 0) { throw 'Web Forms page compilation failed.' }

    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback), 0
    $listener.Start()
    $port = $listener.LocalEndpoint.Port
    $listener.Stop()
    $server = Start-Process $IisExpress -ArgumentList "/path:`"$site`"", "/port:$port", '/systray:false' -PassThru -RedirectStandardOutput (Join-Path $run 'iis-output.log') -RedirectStandardError (Join-Path $run 'iis-error.log')
    if ($ArchiveDevelopmentTests) {
        & $exe "http://localhost:$port" $configPath $probeToken $configuration
    } elseif ($MotionBrowserTests) {
        & $exe "http://localhost:$port" (Join-Path $PSScriptRoot 'Verify-UIMotion.cjs')
    } elseif ($PositionBrowserTests) {
        & $exe "http://localhost:$port" (Join-Path $PSScriptRoot 'Verify-ManagePositions.cjs')
    } elseif ($BrowserTests) {
        & $exe "http://localhost:$port" (Join-Path $PSScriptRoot 'Verify-LoginModals.cjs')
    } else {
        & $exe "http://localhost:$port"
    }
    if ($LASTEXITCODE -ne 0) { throw "Integration tests failed. Logs: $run" }
} finally {
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id }
    [System.Data.SqlClient.SqlConnection]::ClearAllPools()
    if ($created) {
        Invoke-Sql 'master' "ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]"
    }
    Write-Host "Test artifacts: $run"
}
