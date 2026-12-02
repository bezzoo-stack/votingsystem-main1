[CmdletBinding()]
param(
    [int]$Port = 8080,
    [switch]$NoBrowser,
    [switch]$Rebuild,
    [switch]$Stop,
    [int]$StartupTimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$siteUrl = "http://localhost:$Port/"

function Get-IisExpressPath {
    $candidates = @(
        (Join-Path $env:ProgramFiles 'IIS Express\iisexpress.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'IIS Express\iisexpress.exe'),
        (Join-Path $env:LOCALAPPDATA 'Temp\opencode\iisexpress\extracted\IIS Express\iisexpress.exe')
    )
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) { return $candidate }
    }
    return $null
}

function Get-EdgePath {
    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'),
        (Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe')
    )
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) { return $candidate }
    }
    return $null
}

function Test-SiteReady([string]$Url) {
    try {
        $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3
        return ($response.StatusCode -ge 200 -and $response.StatusCode -lt 500)
    } catch {
        return $false
    }
}

if ($Stop) {
    $escaped = [Regex]::Escape($projectRoot)
    $processes = Get-CimInstance Win32_Process -Filter "Name = 'iisexpress.exe'" |
        Where-Object { $_.CommandLine -match $escaped -and $_.CommandLine -match "/port:$Port\b" }
    if (-not $processes) {
        Write-Host "No IIS Express process for this project or port $Port was found."
        return
    }
    foreach ($process in $processes) {
        Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue
        Write-Host "Stopped IIS Express PID $($process.ProcessId)."
    }
    return
}

if (-not (Test-SiteReady $siteUrl)) {
    $iisExpress = Get-IisExpressPath
    if (-not $iisExpress) {
        throw "IIS Express was not found. Install IIS Express or run the site manually."
    }

    $assemblyPath = Join-Path $projectRoot 'bin\STIVotingSystem.dll'
    if ($Rebuild -or -not (Test-Path -LiteralPath $assemblyPath)) {
        Write-Host "Building the web project..."
        Push-Location $projectRoot
        try {
            & dotnet build 'STIVotingSystem.csproj' -c Debug --nologo
            if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE." }
        } finally {
            Pop-Location
        }
    }

    $logDir = Join-Path $projectRoot '.iisexpress'
    if (-not (Test-Path -LiteralPath $logDir)) { New-Item -ItemType Directory -Path $logDir | Out-Null }
    $stdoutLog = Join-Path $logDir "stdout-$Port.log"
    $stderrLog = Join-Path $logDir "stderr-$Port.log"

    $arguments = '/path:"{0}" /port:{1} /systray:false' -f $projectRoot, $Port
    Write-Host "Starting IIS Express on $siteUrl ..."
    Start-Process -FilePath $iisExpress -ArgumentList $arguments -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -WindowStyle Hidden | Out-Null

    $deadline = (Get-Date).AddSeconds($StartupTimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        if (Test-SiteReady $siteUrl) { break }
        $errorText = if (Test-Path -LiteralPath $stderrLog) { Get-Content -LiteralPath $stderrLog -Raw } else { '' }
        if ($errorText -match 'Failed to register URL|already in use') {
            throw "IIS Express could not start on port $Port. Another process may be using it. Details: $errorText"
        }
    }
    if (-not (Test-SiteReady $siteUrl)) {
        throw "The site did not become ready at $siteUrl within $StartupTimeoutSeconds seconds. See $stderrLog."
    }
} else {
    Write-Host "Site already responding at $siteUrl."
}

if (-not $NoBrowser) {
    $edge = Get-EdgePath
    if (-not $edge) { throw "Microsoft Edge was not found." }
    Write-Host "Opening Microsoft Edge at $siteUrl ..."
    Start-Process -FilePath $edge -ArgumentList $siteUrl | Out-Null
}
