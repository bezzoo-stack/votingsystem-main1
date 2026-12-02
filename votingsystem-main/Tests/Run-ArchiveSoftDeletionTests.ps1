param([switch]$KeepFixtures)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Data
$root=Split-Path $PSScriptRoot -Parent
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
. (Join-Path $PSScriptRoot 'Find-MSBuild.ps1')
$database='STIArchiveDeleteTests_'+[Guid]::NewGuid().ToString('N')
$run=Join-Path "$env:LOCALAPPDATA\Temp\opencode" $database
$site=Join-Path $run 'site'
$server=$null;$created=$false
[xml]$config=Get-Content -LiteralPath (Join-Path $root 'Web.config')
$builder=New-Object System.Data.SqlClient.SqlConnectionStringBuilder($config.configuration.connectionStrings.add.connectionString)
$sqlServer=$builder.DataSource
function Sql([string]$catalog,[string]$text) {
    $b=New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $b['Data Source']=$sqlServer;$b['Initial Catalog']=$catalog;$b['Integrated Security']=$true
    $conn=New-Object System.Data.SqlClient.SqlConnection($b.ConnectionString)
    try{$conn.Open();$cmd=$conn.CreateCommand();$cmd.CommandTimeout=90;$cmd.CommandText=$text;[void]$cmd.ExecuteNonQuery()}finally{$conn.Dispose()}
}
try {
    [void](New-Item -ItemType Directory -Path (Join-Path $run 'build'))
    & $msbuild @msbuildArgs (Join-Path $root 'STIVotingSystem.csproj') /t:Build /p:Configuration=Debug "/p:OutputPath=$run\build\\" "/p:IntermediateOutputPath=$run\obj\\" /restore /nologo /verbosity:minimal
    if($LASTEXITCODE -ne 0){throw 'Build failed.'}
    [void](New-Item -ItemType Directory -Path $site)
    foreach($name in @('Admin','Student','Controls','Content','Web.config','Global.asax','Default.aspx','ErrorPage.htm')){Copy-Item (Join-Path $root $name) $site -Recurse}
    Copy-Item (Join-Path $run 'build') (Join-Path $site 'bin') -Recurse
    Sql 'master' "CREATE DATABASE [$database]";$created=$true
    $schema=Get-Content -LiteralPath (Join-Path $root 'Database\CreateSTIVotingSystem.sql') -Raw
    $start=$schema.IndexOf('CREATE TABLE dbo.Admins');$end=$schema.IndexOf('/* =========================================================================',$start)
    foreach($batch in [regex]::Split($schema.Substring($start,$end-$start),'(?m)^GO\s*$')){if($batch.Trim()){Sql $database $batch}}
    Sql $database (Get-Content -LiteralPath (Join-Path $root 'Database_Scripts\AddElectionArchives.sql') -Raw)
    $builder['Initial Catalog']=$database
    $config.configuration.connectionStrings.add.connectionString=$builder.ConnectionString
    ($config.configuration.appSettings.add|Where-Object {$_.key -eq 'EnableAutomaticElectionArchiving'}).value='false'
    $config.configuration.'system.web'.customErrors.mode='Off'
    $config.Save((Join-Path $site 'Web.config'))
    $exe=Join-Path $run 'ArchiveSoftDeletionTests.exe'
    Copy-Item (Join-Path $run 'build\STIVotingSystem.dll') $run
    & (Join-Path $framework 'csc.exe') /nologo /target:exe "/out:$exe" "/reference:$run\STIVotingSystem.dll" /reference:System.Web.dll /reference:System.Configuration.dll /reference:System.Data.dll /reference:System.Core.dll (Join-Path $root 'Tests\ArchiveSoftDeletionTests.cs')
    if($LASTEXITCODE -ne 0){throw 'Test compilation failed.'}
    $config.Save("$exe.config")
    $env:STI_DELETE_TEST_PASSWORD='Fixture-only!'+[Guid]::NewGuid().ToString('N')
    & $exe compat
    if($LASTEXITCODE -ne 0){throw 'Pre-migration compatibility failed.'}
    $migration=Get-Content -LiteralPath (Join-Path $root 'Database_Scripts\AddElectionArchiveDeletions.sql') -Raw
    Sql $database $migration;Sql $database $migration
    & (Join-Path $framework 'aspnet_compiler.exe') -nologo -errorstack -v / -p $site (Join-Path $run 'compiled')
    if($LASTEXITCODE -ne 0){throw 'ASP.NET compilation failed.'}
    $listener=New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback),0
    $listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
    $server=Start-Process 'C:\Program Files\IIS Express\iisexpress.exe' -ArgumentList "/path:`"$site`"","/port:$port",'/systray:false' -PassThru -RedirectStandardOutput (Join-Path $run 'iis-output.log') -RedirectStandardError (Join-Path $run 'iis-error.log')
    & $exe run "http://localhost:$port"
    if($LASTEXITCODE -ne 0){throw 'Soft-deletion integration tests failed.'}
    & node (Join-Path $PSScriptRoot 'Verify-ArchiveSoftDeletion.cjs') "http://localhost:$port" $run
    if($LASTEXITCODE -ne 0){throw 'Real-browser confirmation tests failed.'}
    & $exe after-browser
    if($LASTEXITCODE -ne 0){throw 'Post-browser audit/selection checks failed.'}
} finally {
    if($server -and !$server.HasExited){Stop-Process -Id $server.Id}
    Remove-Item Env:STI_DELETE_TEST_PASSWORD -ErrorAction SilentlyContinue
    [System.Data.SqlClient.SqlConnection]::ClearAllPools()
    if($created -and !$KeepFixtures){Sql 'master' "ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]"}
    Write-Host "Test artifacts: $run"
}
