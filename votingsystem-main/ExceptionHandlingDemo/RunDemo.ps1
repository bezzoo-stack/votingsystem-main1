param([switch]$NoPause, [switch]$WaitForDebugger)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'ExceptionHandlingDemo.csproj'
$webProject = Join-Path $PSScriptRoot '..\STIVotingSystem.csproj'
$run = Join-Path $env:LOCALAPPDATA ('Temp\opencode\IT1811_ExceptionDemo_' + [Guid]::NewGuid().ToString('N'))
$webBuild = Join-Path $run 'web-build'
$demoBuild = Join-Path $run 'demo-build'

. (Join-Path $PSScriptRoot '..\Tests\Find-MSBuild.ps1')

# Compile current source and matching PDBs outside the running site's bin/obj.
# No IIS requests, SQL commands, migrations, configuration changes, or deployment.
New-Item -ItemType Directory -Path $webBuild, $demoBuild -Force | Out-Null
& $msbuild @msbuildArgs $webProject /t:Build /restore /p:Configuration=Debug "/p:OutputPath=$webBuild\\" "/p:IntermediateOutputPath=$run\web-obj\\" /nologo /verbosity:minimal
if ($LASTEXITCODE -ne 0) { throw 'Isolated application build failed.' }
$dll = Join-Path $webBuild 'STIVotingSystem.dll'
& $msbuild @msbuildArgs $project /t:Build /restore /p:Configuration=Debug /p:UseIsolatedVotingSystemDll=true "/p:STIVotingSystemDllPath=$dll" "/p:OutputPath=$demoBuild\\" "/p:IntermediateOutputPath=$run\demo-obj\\" /nologo /verbosity:minimal
if ($LASTEXITCODE -ne 0) { throw 'Isolated demo build failed.' }

$exe = Join-Path $demoBuild 'ExceptionHandlingDemo.exe'
Write-Host "Isolated demo: $exe"
$demoArguments = @()
if ($NoPause) { $demoArguments += '--no-pause' }
if ($WaitForDebugger) { $demoArguments += '--wait-for-debugger' }
& $exe @demoArguments
if ($LASTEXITCODE -ne 0) { throw 'Exception handling demo reported FAIL.' }
