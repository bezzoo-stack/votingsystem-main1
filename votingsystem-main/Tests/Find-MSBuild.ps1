# Locates a modern MSBuild that can load SDK-style projects.
# Dot-source this file from a runner script: . (Join-Path $PSScriptRoot 'Find-MSBuild.ps1')
# It defines $msbuild and $msbuildArgs for use as: & $msbuild @msbuildArgs <project> ...

$msbuild = $null
$msbuildArgs = @()

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path -LiteralPath $vswhere) {
    $candidate = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
    if ($candidate) { $candidate = ([string]$candidate).Trim() }
    if ($candidate -and (Test-Path -LiteralPath $candidate)) { $msbuild = $candidate }
}

if (-not $msbuild) {
    $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($dotnet) {
        $msbuild = $dotnet.Source
        $msbuildArgs = @('msbuild')
    }
}

if (-not $msbuild) {
    throw 'MSBuild was not found. Install Visual Studio Build Tools (with MSBuild) or the .NET SDK.'
}
