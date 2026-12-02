param(
    [string]$Backup = 'Backups\AdminHeader-20261126-132919',
    [switch]$TypographyTests,
    [string]$TypographyBackup = 'Backups\AdminTypography-20261126-134816'
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$root = Split-Path $PSScriptRoot -Parent
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
. (Join-Path $PSScriptRoot 'Find-MSBuild.ps1')
$run = Join-Path "$env:LOCALAPPDATA\Temp\opencode" ('STIAdminHeaderReadOnly_' + [Guid]::NewGuid().ToString('N'))
$site = Join-Path $run 'site'
$server = $null
$before = $null
[void](New-Item -ItemType Directory -Path (Join-Path $run 'build'))
[xml]$config = Get-Content -LiteralPath (Join-Path $root 'Web.config')
if (($config.configuration.appSettings.add | Where-Object { $_.key -eq 'EnableAutomaticElectionArchiving' }).value -ne 'false') {
    throw 'Automatic archiving must remain false for read-only verification.'
}
$connection = New-Object System.Data.SqlClient.SqlConnection($config.configuration.connectionStrings.add.connectionString)
function Read-Table([string]$sql) {
    $cmd = $connection.CreateCommand(); $cmd.CommandText = $sql
    $adapter = New-Object System.Data.SqlClient.SqlDataAdapter($cmd)
    $table = New-Object System.Data.DataTable
    try { [void]$adapter.Fill($table); return ,$table } finally { $adapter.Dispose(); $cmd.Dispose() }
}
function Hash-Table($table, [string]$name) {
    $table.TableName = $name; $table.Locale = [Globalization.CultureInfo]::InvariantCulture
    $writer = New-Object System.IO.StringWriter([Globalization.CultureInfo]::InvariantCulture)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $table.WriteXml($writer, [Data.XmlWriteMode]::WriteSchema, $false)
        return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($writer.ToString())))).Replace('-', '')
    } finally { $writer.Dispose(); $sha.Dispose() }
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
    $connection.Open()
    $before = Get-Fingerprint
    $before | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $run 'before.json') -Encoding UTF8
    & $msbuild @msbuildArgs (Join-Path $root 'STIVotingSystem.csproj') /t:Build /p:Configuration=Debug "/p:OutputPath=$run\build\\" "/p:IntermediateOutputPath=$run\obj\\" /restore /nologo /verbosity:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    [void](New-Item -ItemType Directory -Path $site)
    foreach ($name in @('Admin', 'Student', 'Controls', 'Content', 'Web.config', 'Global.asax', 'Default.aspx', 'ErrorPage.htm')) {
        Copy-Item (Join-Path $root $name) $site -Recurse
    }
    Copy-Item (Join-Path $run 'build') (Join-Path $site 'bin') -Recurse
    # Render the untouched pre-implementation page/CSS as the visual oracle.
    $original = Get-Content (Join-Path $root "$Backup\Admin\ManagePositions.aspx") -Raw
    $original.Replace('ManagePositions.css?v=20261125-cleanup-1', 'ManagePositions.original.css') | Set-Content (Join-Path $site 'Admin\OriginalManagePositions.aspx') -Encoding UTF8
    Copy-Item (Join-Path $root "$Backup\Content\ManagePositions.css") (Join-Path $site 'Content\ManagePositions.original.css')
    if ($TypographyTests) {
        # Complete pre-typography styles/page markup, in the test copy only.
        # Relative CSS/font/script URLs resolve to the untouched baseline assets.
        $baseline = Join-Path $site 'TypographyBaseline'
        [void](New-Item -ItemType Directory -Path $baseline)
        foreach ($name in @('Admin', 'Content')) {
            Copy-Item (Join-Path $root "$TypographyBackup\$name") $baseline -Recurse
        }
    }
    $token = [Guid]::NewGuid().ToString('N')
    # Session-only test harness, ONLY in the temporary copy. No credentials/accounts
    # are created, and no deployed authentication or application source is changed.
    $probe = @'
<%@ Page Language="C#" %>
<%@ Import Namespace="STIVotingSystem.Classes" %>
<script runat="server">
protected void Page_Load(object sender, System.EventArgs e) {
    if (!Request.IsLocal || Request.QueryString["token"] != "__TOKEN__") { Response.StatusCode=404; return; }
    if (ElectionArchiveService.AutomaticArchivingEnabled) throw new System.Exception("Read-only guard: automatic archiving must be paused.");
    Session[SecurityHelper.AdminLoggedIn]="true";
    Session[SecurityHelper.AdminName]="Read-only header verification";
    Election current=ElectionService.GetVotingElection();
    Response.ContentType="application/json";
    Response.Write(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {
        caption=current == null ? "No active election" : current.ElectionTitle,
        status=current == null ? "" : ElectionService.EffectiveStatus(current),
        electionId=current == null ? 0 : current.ElectionID
    }));
}
</script>
'@
    $probe.Replace('__TOKEN__', $token) | Set-Content (Join-Path $site 'HeaderTestSession.aspx') -Encoding UTF8
    & (Join-Path $framework 'aspnet_compiler.exe') -nologo -errorstack -v / -p $site (Join-Path $run 'compiled')
    if ($LASTEXITCODE -ne 0) { throw 'Web Forms precompilation failed.' }
    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback), 0
    $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()
    $server = Start-Process 'C:\Program Files\IIS Express\iisexpress.exe' -ArgumentList "/path:`"$site`"", "/port:$port", '/systray:false' -PassThru -RedirectStandardOutput (Join-Path $run 'iis-output.log') -RedirectStandardError (Join-Path $run 'iis-error.log')
    $mode = if ($TypographyTests) { 'typography' } else { 'header' }
    & node (Join-Path $PSScriptRoot 'Verify-AdminHeaderReadOnly.cjs') "http://localhost:$port" $token $run $mode
    if ($LASTEXITCODE -ne 0) { throw 'Header browser verification failed.' }
    # Build/precompile outside bin so verification cannot recycle live sessions.
} finally {
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id }
    if ($connection.State -eq [Data.ConnectionState]::Open -and $null -ne $before) {
        $after = Get-Fingerprint
        $after | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $run 'after.json') -Encoding UTF8
        if (($before | ConvertTo-Json -Depth 6 -Compress) -ne ($after | ConvertTo-Json -Depth 6 -Compress)) {
            $connection.Dispose()
            throw 'Database data/schema fingerprints changed; investigate concurrent activity.'
        }
        Write-Host ('PASS: All ' + $after.Tables.Count + ' table fingerprints and schema metadata are unchanged.')
    }
    $connection.Dispose()
    Write-Host "Header verification artifacts: $run"
}
