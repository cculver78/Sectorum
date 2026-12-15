#Requires -Version 5.1
<##
.SYNOPSIS
    Build and safely deploy the React production frontend to the game-site root.

.DESCRIPTION
    This script owns root client files under C:\inetpub\wwwroot\SectorumGame.
    It preserves the Flutter classic client under /old/ and the ASP.NET API
    application under /api/.
#>

$ErrorActionPreference = 'Stop'

function Assert-IisUrlRewriteModule {
    try {
        Import-Module WebAdministration -ErrorAction Stop
    }
    catch {
        throw 'IIS WebAdministration is required before deploying the HTTPS redirect configuration.'
    }

    $rewriteModule = Get-WebGlobalModule -Name 'RewriteModule' -ErrorAction SilentlyContinue
    if (-not $rewriteModule) {
        throw 'IIS URL Rewrite Module is required before deploying. Install it from https://www.iis.net/downloads/microsoft/url-rewrite, then rerun the deployment.'
    }
}

Assert-IisUrlRewriteModule

$RepoPath = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectPath = Join-Path $RepoPath 'react-client'
$SourcePath = Join-Path $ProjectPath 'dist'
$GameSiteRoot = 'C:\inetpub\wwwroot\SectorumGame'
$TargetPath = $GameSiteRoot
$ExpectedTargetPath = [System.IO.Path]::GetFullPath($GameSiteRoot).TrimEnd('\')

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'Git was not found in PATH. The React deployment requires git to pull the latest source first.'
}

Push-Location $RepoPath
try {
    Write-Host 'Resetting local changes and pulling the latest React source...' -ForegroundColor Cyan
    $resetResult = cmd.exe /c "git reset --hard 2>&1"
    $resetResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
    $cleanResult = cmd.exe /c "git clean -fd 2>&1"
    $cleanResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
    $pullResult = cmd.exe /c "git pull --ff-only 2>&1"
    $pullResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
    if ($LASTEXITCODE -ne 0) {
        throw 'git pull failed. Resolve local changes or branch divergence before deploying the React frontend.'
    }
} finally {
    Pop-Location
}

if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    throw 'Node.js was not found in PATH. Install Node.js 24 LTS before deploying the React frontend.'
}

$nodeVersion = (& node --version 2>$null).ToString().Trim()
if ($LASTEXITCODE -ne 0 -or $nodeVersion -notmatch '^v24\.') {
    throw "Node.js 24 LTS is required for the React frontend deployment. Found: $nodeVersion"
}

if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    throw 'npm was not found in PATH. Install npm with Node.js 24 LTS before deploying the React frontend.'
}

$resolvedTarget = [System.IO.Path]::GetFullPath($TargetPath).TrimEnd('\')
$resolvedGameRoot = [System.IO.Path]::GetFullPath($GameSiteRoot).TrimEnd('\')
if ($resolvedTarget -ne $ExpectedTargetPath -or $resolvedTarget -ne $resolvedGameRoot) {
    throw "Refusing to deploy because the target path is not exactly the game-site root: $resolvedTarget"
}

Push-Location $ProjectPath
try {
    # Older TypeScript configurations emitted ignored vite.config.js files at
    # project root. Vite can prefer those stale files over vite.config.ts.
    @('vite.config.js', 'vite.config.cjs', 'vite.config.mjs', 'vite.config.d.ts') |
        ForEach-Object {
            $staleConfigPath = Join-Path $ProjectPath $_
            if (Test-Path -LiteralPath $staleConfigPath) {
                Remove-Item -LiteralPath $staleConfigPath -Force
                Write-Host "Removed stale generated Vite config: $_" -ForegroundColor Yellow
            }
        }

    Write-Host 'Installing locked React dependencies...' -ForegroundColor Cyan
    npm ci
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }

    Write-Host 'Building React frontend...' -ForegroundColor Cyan
    
    $sectorumConfigPath = 'C:\SectorumData\sectorum.config'
    if (Test-Path $sectorumConfigPath) {
        [xml]$sectorumConfig = Get-Content $sectorumConfigPath
        $googleClientIdNode = $sectorumConfig.appSettings.add | Where-Object { $_.key -eq "GoogleClientId" } | Select-Object -First 1
        $googleClientId = if ($googleClientIdNode) { $googleClientIdNode.value } else { "" }
        if (-not [string]::IsNullOrWhiteSpace($googleClientId)) {
            $env:VITE_GOOGLE_CLIENT_ID = $googleClientId
            Write-Host 'Injected VITE_GOOGLE_CLIENT_ID from sectorum.config.' -ForegroundColor Gray
        }
    }

    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'React frontend build failed.' }
} finally {
    Pop-Location
}

if (-not (Test-Path -LiteralPath (Join-Path $SourcePath 'index.html'))) {
    throw "React build output was not found at $SourcePath"
}

function Assert-ReactBundleComplete {
    param([string]$BundlePath)

    $indexPath = Join-Path $BundlePath 'index.html'
    $indexHtml = Get-Content -LiteralPath $indexPath -Raw
    $retiredPathMatches = [regex]::Matches($indexHtml, '(?:src|href)="(/new/[^"]*)"')
    if ($retiredPathMatches.Count -gt 0) {
        $retiredPaths = ($retiredPathMatches | ForEach-Object { $_.Groups[1].Value }) -join ', '
        throw "React index still references retired /new/ resources ($retiredPaths). Confirm react-client/vite.config.ts contains base: '/' and that the server pulled the 2.0.0 source. Index: $indexPath"
    }

    $assetMatches = [regex]::Matches($indexHtml, '(?:src|href)="(/assets/[^"]+)"')
    if ($assetMatches.Count -eq 0) {
        throw "React index contains no root /assets references: $indexPath"
    }

    foreach ($match in $assetMatches) {
        $relativeAssetPath = $match.Groups[1].Value.TrimStart('/').Replace('/', [System.IO.Path]::DirectorySeparatorChar)
        $assetPath = Join-Path $BundlePath $relativeAssetPath
        if (-not (Test-Path -LiteralPath $assetPath)) {
            throw "React index references a missing bundle asset: $assetPath"
        }
    }
}

Assert-ReactBundleComplete -BundlePath $SourcePath

if (-not (Test-Path -LiteralPath (Join-Path $GameSiteRoot 'old\index.html'))) {
    throw 'Flutter classic client is missing at /old/. Run Rebuild-Flutter-Frontend.ps1 and verify /old/ before promoting React to the site root.'
}

if (-not (Test-Path -LiteralPath $TargetPath)) {
    New-Item -ItemType Directory -Path $TargetPath -Force | Out-Null
}

Write-Host "Replacing React files at $TargetPath while preserving /api, /old, and prior hashed assets ..." -ForegroundColor Yellow
$preservedGameDirectories = @('api', 'old', 'assets', 'swarm')
Get-ChildItem -LiteralPath $TargetPath -Force |
    Where-Object { $_.Name -notin $preservedGameDirectories } |
    Remove-Item -Recurse -Force

# Keep previous hashed assets so cached HTML remains usable, and publish the
# new index only after every file it references is in place.
Get-ChildItem -LiteralPath $SourcePath -Force |
    Where-Object { $_.Name -ne 'index.html' } |
    Copy-Item -Destination $TargetPath -Recurse -Force
Copy-Item -LiteralPath (Join-Path $SourcePath 'index.html') -Destination (Join-Path $TargetPath 'index.html') -Force

Assert-ReactBundleComplete -BundlePath $TargetPath

Write-Host 'React frontend deployed to https://game.sectorum.net/' -ForegroundColor Green
Write-Host 'Flutter /old/ files and /api/ were not modified.' -ForegroundColor Green
