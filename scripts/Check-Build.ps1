#Requires -Version 5.1
<#
.SYNOPSIS
    Build the Sectorum server and maintained client targets without deploying.

.DESCRIPTION
    Builds the ASP.NET solution and test project, Flutter web and Windows,
    React web, and the SWARM web client. Source control and deployed files
    are not modified.

.PARAMETER SkipDesktop
    Skip the Flutter Windows desktop build.

.PARAMETER SkipFlutter
    Skip all Flutter builds (both web and Windows desktop).

.PARAMETER SkipReact
    Skip the React web client build.

.PARAMETER SkipSwarm
    Skip the SWARM web client build.
#>

[CmdletBinding()]
param(
    [switch]$SkipDesktop,
    [switch]$SkipFlutter,
    [switch]$SkipReact,
    [switch]$SkipSwarm
)

$ErrorActionPreference = 'Stop'

$repoPath = Split-Path -Parent $MyInvocation.MyCommand.Path
$backendPath = Join-Path $repoPath 'SectorumApp/Sectorum'
$solutionPath = Join-Path $backendPath 'Sectorum.sln'
$testProjectPath = Join-Path $repoPath 'SectorumApp/Sectorum.Tests/Sectorum.Tests.csproj'
$flutterPath = Join-Path $repoPath 'sectorum'
$reactPath = Join-Path $repoPath 'react-client'
$swarmPath = Join-Path $repoPath 'swarm-client'

function Resolve-MSBuildPath {
    $command = Get-Command msbuild.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    $programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    $vswherePath = if ($programFilesX86) {
        Join-Path $programFilesX86 'Microsoft Visual Studio/Installer/vswhere.exe'
    }

    if ($vswherePath -and (Test-Path -LiteralPath $vswherePath)) {
        $foundPath = & $vswherePath -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' |
            Select-Object -First 1
        if ($foundPath -and (Test-Path -LiteralPath $foundPath)) { return $foundPath }
    }

    $fallbackPaths = @(
        'C:/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Current/Bin/MSBuild.exe',
        'C:/Program Files/Microsoft Visual Studio/2026/Community/MSBuild/Current/Bin/MSBuild.exe',
        'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe',
        'C:/Program Files/Microsoft Visual Studio/2019/Community/MSBuild/Current/Bin/MSBuild.exe',
        'C:/Program Files (x86)/Microsoft Visual Studio/2019/Community/MSBuild/Current/Bin/MSBuild.exe'
    )

    foreach ($path in $fallbackPaths) {
        if (Test-Path -LiteralPath $path) { return $path }
    }

    throw 'MSBuild.exe was not found. Install Visual Studio Build Tools with the .NET Framework build tools.'
}

function Resolve-NuGetPath {
    $command = Get-Command nuget.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    $repoNuGet = Join-Path $backendPath 'nuget.exe'
    if (Test-Path -LiteralPath $repoNuGet) {
        if ((Get-Item -LiteralPath $repoNuGet).Length -ge 100000) { return $repoNuGet }
        Remove-Item -LiteralPath $repoNuGet -Force
    }

    $programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    $vswherePath = if ($programFilesX86) {
        Join-Path $programFilesX86 'Microsoft Visual Studio/Installer/vswhere.exe'
    }
    if ($vswherePath -and (Test-Path -LiteralPath $vswherePath)) {
        $foundPath = & $vswherePath -latest -products '*' -find 'Common7\IDE\CommonExtensions\Microsoft\NuGet\NuGet.exe' |
            Select-Object -First 1
        if ($foundPath -and (Test-Path -LiteralPath $foundPath)) {
            Copy-Item -LiteralPath $foundPath -Destination $repoNuGet -Force
            return $repoNuGet
        }
    }

    $downloadPath = $repoNuGet
    Write-Host 'NuGet CLI not found; downloading it to the ignored backend-project nuget.exe for reuse by Rebuild-Backend.ps1.' -ForegroundColor Gray
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri 'https://dist.nuget.org/win-x86-commandline/latest/nuget.exe' -OutFile $downloadPath -UseBasicParsing
    }
    catch {
        throw "Could not obtain nuget.exe for package restore: $($_.Exception.Message)"
    }
    return $downloadPath
}

function Invoke-BuildCommand {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][string]$Executable,
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [Parameter(Mandatory = $true)][string]$WorkingDirectory
    )

    Write-Host "`n$Label" -ForegroundColor Yellow
    Push-Location $WorkingDirectory
    try {
        & $Executable @Arguments
        $exitCode = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }

    if ($exitCode -ne 0) {
        throw "$Label failed with exit code $exitCode."
    }
}

function Assert-CommandAvailable {
    param([Parameter(Mandatory = $true)][string]$Name)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "$Name was not found in PATH. Install the required build tool and rerun Check-Build.ps1."
    }
}

$pathsToCheck = @($solutionPath, $testProjectPath)
if (-not $SkipFlutter) {
    $pathsToCheck += $flutterPath
}
if (-not $SkipReact) {
    $pathsToCheck += $reactPath
}
if (-not $SkipSwarm) {
    $pathsToCheck += $swarmPath
}

foreach ($requiredPath in $pathsToCheck) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Required Sectorum project path was not found: $requiredPath"
    }
}

$msBuildPath = Resolve-MSBuildPath
$nugetPath = Resolve-NuGetPath

if (-not $SkipFlutter) {
    Assert-CommandAvailable 'flutter'
}

if (-not ($SkipReact -and $SkipSwarm)) {
    Assert-CommandAvailable 'node'
    Assert-CommandAvailable 'npm'

    $nodeVersion = (& node --version).ToString().Trim()
    if ($LASTEXITCODE -ne 0 -or $nodeVersion -notmatch '^v24\.') {
        throw "Node.js 24 is required for the React and SWARM clients. Found: $nodeVersion"
    }
    $npmVersion = (& npm --version).ToString().Trim()
    if ($LASTEXITCODE -ne 0 -or [int]$npmVersion.Split('.')[0] -lt 10) {
        throw "npm 10 or newer is required for the React and SWARM clients. Found: $npmVersion"
    }
}

Write-Host '========================================' -ForegroundColor Cyan
Write-Host 'Building Sectorum Server and Clients' -ForegroundColor Cyan
Write-Host "Repository: $repoPath" -ForegroundColor Gray
Write-Host 'No git pull or deployment will be performed.' -ForegroundColor Gray
Write-Host '========================================' -ForegroundColor Cyan

# Restore packages.config dependencies for the legacy ASP.NET project.
Invoke-BuildCommand -Label 'Restoring ASP.NET solution packages...' `
    -Executable $nugetPath `
    -Arguments @('restore', $solutionPath, '-NonInteractive') `
    -WorkingDirectory $backendPath

# The solution contains the web server and ChatGPT auth CLI. Compile the test
# project separately; this script intentionally does not execute test suites.
Invoke-BuildCommand -Label 'Building ASP.NET server and ChatGPT auth CLI (Release)...' `
    -Executable $msBuildPath `
    -Arguments @($solutionPath, '/t:Rebuild', '/p:Configuration=Release', '/v:minimal') `
    -WorkingDirectory $backendPath
Invoke-BuildCommand -Label 'Building the backend test project (Release)...' `
    -Executable $msBuildPath `
    -Arguments @($testProjectPath, '/restore', '/t:Build', '/p:Configuration=Release', '/v:minimal') `
    -WorkingDirectory $repoPath

if (-not $SkipFlutter) {
    Invoke-BuildCommand -Label 'Building Flutter web client for /old/... ' `
        -Executable 'flutter' `
        -Arguments @('build', 'web', '--release', '--base-href', '/old/') `
        -WorkingDirectory $flutterPath

    if (-not $SkipDesktop) {
        Invoke-BuildCommand -Label 'Building Flutter Windows desktop client (Release)...' `
            -Executable 'flutter' `
            -Arguments @('build', 'windows', '--release') `
            -WorkingDirectory $flutterPath
    }
    else {
        Write-Host "`nSkipping Flutter Windows desktop build (-SkipDesktop specified)..." -ForegroundColor Gray
    }
}
else {
    Write-Host "`nSkipping Flutter builds (-SkipFlutter specified)..." -ForegroundColor Gray
}

if (-not $SkipReact) {
    Invoke-BuildCommand -Label 'Installing locked React dependencies...' `
        -Executable 'npm' `
        -Arguments @('ci') `
        -WorkingDirectory $reactPath
    Invoke-BuildCommand -Label 'Building React web client...' `
        -Executable 'npm' `
        -Arguments @('run', 'build') `
        -WorkingDirectory $reactPath
}
else {
    Write-Host "`nSkipping React web client build (-SkipReact specified)..." -ForegroundColor Gray
}

if (-not $SkipSwarm) {
    Invoke-BuildCommand -Label 'Installing locked SWARM dependencies...' `
        -Executable 'npm' `
        -Arguments @('ci', '--ignore-scripts') `
        -WorkingDirectory $swarmPath
    Invoke-BuildCommand -Label 'Building SWARM web client...' `
        -Executable 'npm' `
        -Arguments @('run', 'build') `
        -WorkingDirectory $swarmPath
}
else {
    Write-Host "`nSkipping SWARM web client build (-SkipSwarm specified)..." -ForegroundColor Gray
}

Write-Host "`n========================================" -ForegroundColor Green
Write-Host 'All requested server and client builds succeeded.' -ForegroundColor Green
Write-Host 'Build outputs were left in their project build directories; nothing was deployed.' -ForegroundColor Green
Write-Host '========================================' -ForegroundColor Green
