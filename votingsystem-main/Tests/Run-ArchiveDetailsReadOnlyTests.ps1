param([string]$Backup = 'Backups\ArchiveDetails-20261126-202517')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$root = Split-Path $PSScriptRoot -Parent
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
. (Join-Path $PSScriptRoot 'Find-MSBuild.ps1')
$run = Join-Path "$env:LOCALAPPDATA\Temp\opencode" ('STIArchiveDetailsReadOnly_' + [Guid]::NewGuid().ToString('N'))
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
    $backupPath = (Resolve-Path (Join-Path $root $Backup)).Path
    foreach ($file in Get-ChildItem $backupPath -File -Recurse) {
        $relative = $file.FullName.Substring($backupPath.Length + 1)
        if ($relative -match '^bin\\|^Admin\\ElectionArchives\.aspx(\.cs)?$|^Content\\ElectionArchives\.css$|^STIVotingSystem\.csproj$') { continue }
        if ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash (Join-Path $root $relative)).Hash) { throw "Protected file changed: $relative" }
    }
    Write-Host 'PASS: All other pages, Results reference CSS/JS, shared typography/icons/header/sidebar, services, existing tests and configuration byte-identical to backup.'
    $connection.Open(); $before = Get-Fingerprint
    $before | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $run 'before.json') -Encoding UTF8
    & $msbuild @msbuildArgs (Join-Path $root 'STIVotingSystem.csproj') /t:Build /p:Configuration=Debug "/p:OutputPath=$run\build\\" "/p:IntermediateOutputPath=$run\obj\\" /restore /nologo /verbosity:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
    [void](New-Item -ItemType Directory -Path $site)
    foreach ($name in @('Admin','Student','Controls','Content','Web.config','Global.asax','Default.aspx','ErrorPage.htm')) { Copy-Item (Join-Path $root $name) $site -Recurse }
    Copy-Item (Join-Path $run 'build') (Join-Path $site 'bin') -Recurse
    $baseline = Join-Path $site 'ArchiveBaseline'
    [void](New-Item -ItemType Directory -Path (Join-Path $baseline 'Admin'))
    Copy-Item (Join-Path $backupPath 'Admin\ElectionArchives.aspx') (Join-Path $baseline 'Admin\ElectionArchives.aspx')
    Copy-Item (Join-Path $backupPath 'Content') $baseline -Recurse
    # List/header baseline retains its original markup/CSS. Independent SQL below
    # checks details fields rather than relying on old formatting in this baseline.
    $token = [Guid]::NewGuid().ToString('N')
    $probe = Get-Content (Join-Path $PSScriptRoot 'ArchiveDetailsReadOnlyProbe.txt') -Raw
    $probe.Replace('__TOKEN__', $token) | Set-Content (Join-Path $site 'ArchiveDetailsTestSession.aspx') -Encoding UTF8
    # In-memory test-only archive previews render unavailable/zero eligibility and
    # switching without restoring the soft-deleted historical archive or writing DB.
    $preview = Get-Content (Join-Path $site 'Admin\ElectionArchives.aspx') -Raw
    $preview = $preview.Replace('AutoEventWireup="true"', 'AutoEventWireup="true" OnLoadComplete="Preview_LoadComplete"')
    $preview += @'
<script runat="server">
protected void Preview_LoadComplete(object sender, System.EventArgs e) {
    if(!Request.IsLocal || Request.QueryString["token"]!="__TOKEN__") { Response.StatusCode=404; return; }
    System.Data.DataTable table=STIVotingSystem.Classes.ElectionArchiveService.GetAll();
    if(table.Rows.Count==0) throw new System.Exception("No existing visible archive for test-only shape");
    System.Data.DataRow row=table.Rows[0];
    row["ElectionID"]=int.MaxValue; row["ElectionTitle"]="In-memory archive rendering fixture";
    row["TotalVoted"]=0;
    bool unavailable=Request.QueryString["mode"]=="unavailable";
    row["TotalEligible"]=unavailable?(object)System.DBNull.Value:0;
    row["TotalNotVoted"]=unavailable?(object)System.DBNull.Value:0;
    row["ParticipationPercentage"]=unavailable?(object)System.DBNull.Value:0m;
    if(unavailable) row["EligibilityCapturedAt"]=System.DBNull.Value;
    GetType().BaseType.GetMethod("LoadDetails",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(this,new object[]{row,int.MaxValue});
    pnlList.Visible=false;
}
</script>
'@
    $preview.Replace('__TOKEN__', $token) | Set-Content (Join-Path $site 'Admin\ArchiveDetailsPreview.aspx') -Encoding UTF8
    & (Join-Path $framework 'aspnet_compiler.exe') -nologo -errorstack -v / -p $site (Join-Path $run 'compiled')
    if ($LASTEXITCODE -ne 0) { throw 'Web Forms precompilation failed.' }
    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback), 0
    $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()
    $server = Start-Process 'C:\Program Files\IIS Express\iisexpress.exe' -ArgumentList "/path:`"$site`"", "/port:$port", '/systray:false' -PassThru -RedirectStandardOutput (Join-Path $run 'iis-output.log') -RedirectStandardError (Join-Path $run 'iis-error.log')
    & node (Join-Path $PSScriptRoot 'Verify-ArchiveDetailsReadOnly.cjs') "http://localhost:$port" $token $run $backupPath
    if ($LASTEXITCODE -ne 0) { throw 'Archive details browser checks failed.' }
} finally {
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id }
    if ($connection.State -eq [Data.ConnectionState]::Open -and $null -ne $before) {
        $after = Get-Fingerprint
        $after | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $run 'after.json') -Encoding UTF8
        if (($before | ConvertTo-Json -Depth 6 -Compress) -ne ($after | ConvertTo-Json -Depth 6 -Compress)) { $connection.Dispose(); throw 'Database/schema fingerprints changed; investigate concurrent activity.' }
        Write-Host ('PASS: All '+$after.Tables.Count+' database table fingerprints and schema metadata unchanged.')
    }
    $connection.Dispose()
    Write-Host "Archive details verification artifacts: $run"
}
