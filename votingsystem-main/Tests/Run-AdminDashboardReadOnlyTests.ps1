param([switch]$BrowserTests)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Data
$root=Split-Path $PSScriptRoot -Parent
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
. (Join-Path $PSScriptRoot 'Find-MSBuild.ps1')
$run=Join-Path "$env:LOCALAPPDATA\Temp\opencode" ('STIAdminDashboardReadOnly_'+[Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path (Join-Path $run 'build'))
[xml]$config=Get-Content -LiteralPath (Join-Path $root 'Web.config')
if (($config.configuration.appSettings.add|Where-Object {$_.key -eq 'EnableAutomaticElectionArchiving'}).value -ne 'false') { throw 'Automatic archiving must remain false.' }
$connection=New-Object System.Data.SqlClient.SqlConnection($config.configuration.connectionStrings.add.connectionString)

function Read-Table([string]$sql) {
    $cmd=$connection.CreateCommand();$cmd.CommandText=$sql
    $adapter=New-Object System.Data.SqlClient.SqlDataAdapter($cmd)
    $table=New-Object System.Data.DataTable
    try { [void]$adapter.Fill($table); return ,$table } finally { $adapter.Dispose();$cmd.Dispose() }
}
function Hash-Table($table,[string]$name) {
    $table.TableName=$name;$table.Locale=[Globalization.CultureInfo]::InvariantCulture
    $writer=New-Object System.IO.StringWriter([Globalization.CultureInfo]::InvariantCulture)
    $sha=[Security.Cryptography.SHA256]::Create()
    try {
        $table.WriteXml($writer,[Data.XmlWriteMode]::WriteSchema,$false)
        return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($writer.ToString())))).Replace('-','')
    } finally { $writer.Dispose();$sha.Dispose() }
}
function Get-Fingerprint {
    $result=@()
    $tables=Read-Table "SELECT name FROM sys.tables WHERE schema_id=SCHEMA_ID('dbo') AND is_ms_shipped=0 ORDER BY name"
    foreach ($row in $tables.Rows) {
        $name=[string]$row.name
        $keys=Read-Table ("SELECT c.name FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE i.is_primary_key=1 AND i.object_id=OBJECT_ID('dbo."+$name.Replace("'","''")+"') ORDER BY ic.key_ordinal")
        $order=(@($keys.Rows|ForEach-Object {'['+([string]$_.name).Replace(']',']]')+']'})) -join ','
        if (!$order) { throw ('Missing primary key: '+$name) }
        $data=Read-Table ('SELECT * FROM dbo.['+$name.Replace(']',']]')+'] ORDER BY '+$order)
        $result += [pscustomobject]@{Name=$name;Rows=$data.Rows.Count;SHA256=Hash-Table $data $name}
    }
    $metadata=Read-Table "SELECT s.name AS SchemaName,o.name AS ObjectName,o.type_desc,o.modify_date,m.definition FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id WHERE o.is_ms_shipped=0 ORDER BY s.name,o.name,o.type_desc"
    return [pscustomobject]@{Tables=$result;SchemaSHA256=Hash-Table $metadata 'SchemaMetadata'}
}
try {
    $connection.Open()
    $before=Get-Fingerprint
    $before|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $run 'before.json') -Encoding UTF8
    & $msbuild @msbuildArgs (Join-Path $root 'STIVotingSystem.csproj') /t:Build /p:Configuration=Debug "/p:OutputPath=$run\build\\" "/p:IntermediateOutputPath=$run\obj\\" /restore /nologo /verbosity:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
    $site=Join-Path $run 'site'
    [void](New-Item -ItemType Directory -Path $site)
    foreach ($name in @('Admin','Student','Controls','Content','Web.config','Global.asax','Default.aspx','ErrorPage.htm')) {
        Copy-Item (Join-Path $root $name) $site -Recurse
    }
    Copy-Item (Join-Path $run 'build') (Join-Path $site 'bin') -Recurse
    & (Join-Path $framework 'aspnet_compiler.exe') -nologo -errorstack -v / -p $site (Join-Path $run 'compiled')
    if ($LASTEXITCODE -ne 0) { throw 'Web Forms precompilation failed.' }
    Copy-Item (Join-Path $run 'build\STIVotingSystem.dll') $run
    $exe=Join-Path $run 'AdminDashboardReadOnlyTests.exe'
    & (Join-Path $framework 'csc.exe') /nologo /target:exe "/out:$exe" "/reference:$run\STIVotingSystem.dll" /reference:System.Web.dll /reference:System.Configuration.dll /reference:System.Data.dll (Join-Path $PSScriptRoot 'AdminDashboardReadOnlyTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Read-only test compilation failed.' }
    $builder=New-Object System.Data.SqlClient.SqlConnectionStringBuilder($config.configuration.connectionStrings.add.connectionString)
    $builder['Application Name']='Admin dashboard SELECT-only verification'
    $builder['ApplicationIntent']='ReadOnly'
    $config.configuration.connectionStrings.add.connectionString=$builder.ConnectionString
    $config.Save("$exe.config")
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Read-only application checks failed.' }
    if ($BrowserTests) {
        & node (Join-Path $PSScriptRoot 'Verify-AdminDashboardReadOnly.cjs') (Join-Path $site 'Admin\Dashboard-preview.html') $run
        if ($LASTEXITCODE -ne 0) { throw 'Offline dashboard layout checks failed.' }
    }
} finally {
    if ($connection.State -eq [Data.ConnectionState]::Open -and $null -ne $before) {
        $after=Get-Fingerprint
        $after|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $run 'after.json') -Encoding UTF8
        if (($before|ConvertTo-Json -Depth 6 -Compress) -ne ($after|ConvertTo-Json -Depth 6 -Compress)) {
            $connection.Dispose()
            throw 'Database data/schema fingerprints changed during verification; investigate concurrent changes.'
        }
        Write-Host ('PASS: All '+$after.Tables.Count+' table fingerprints and schema metadata are unchanged, including Elections #1/#4, votes and archives.')
    }
    $connection.Dispose()
    Write-Host "Read-only test artifacts: $run"
}
