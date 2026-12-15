#Requires -Version 5.1
<##
.SYNOPSIS
    Build and safely deploy the SWARM frontend to the /swarm/ subdirectory.

.DESCRIPTION
    This script owns client files under C:\inetpub\wwwroot\SectorumGame\swarm.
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
$ProjectPath = Join-Path $RepoPath 'swarm-client'
$SourcePath = Join-Path $ProjectPath 'dist'
$GameSiteRoot = 'C:\inetpub\wwwroot\SectorumGame'
$TargetPath = Join-Path $GameSiteRoot 'swarm'
$ExpectedTargetPath = [System.IO.Path]::GetFullPath('C:\inetpub\wwwroot\SectorumGame\swarm').TrimEnd('\')

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'Git was not found in PATH. The SWARM deployment requires git to pull the latest source first.'
}

Push-Location $RepoPath
try {
    Write-Host 'Resetting local changes and pulling the latest SWARM source...' -ForegroundColor Cyan
    $resetResult = cmd.exe /c "git reset --hard 2>&1"
    $resetResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
    $cleanResult = cmd.exe /c "git clean -fd 2>&1"
    $cleanResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
    $pullResult = cmd.exe /c "git pull --ff-only 2>&1"
    $pullExitCode = $LASTEXITCODE
    $pullResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
    if ($pullExitCode -ne 0) {
        throw 'git pull failed. Resolve branch divergence before deploying the SWARM frontend.'
    }
} finally {
    Pop-Location
}

if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    throw 'Node.js was not found in PATH. Install Node.js 24 LTS before deploying the SWARM frontend.'
}

$nodeVersion = (& node --version 2>$null).ToString().Trim()
if ($LASTEXITCODE -ne 0 -or $nodeVersion -notmatch '^v24\.') {
    throw "Node.js 24 LTS is required for the SWARM frontend deployment. Found: $nodeVersion"
}

if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    throw 'npm was not found in PATH. Install npm with Node.js 24 LTS before deploying the SWARM frontend.'
}

$resolvedTarget = [System.IO.Path]::GetFullPath($TargetPath).TrimEnd('\')
if ($resolvedTarget -ne $ExpectedTargetPath) {
    throw "Refusing to deploy because the target path is not the expected SWARM directory: $resolvedTarget"
}

Push-Location $ProjectPath
try {
    # Older TypeScript configurations emitted ignored vite.config.js files at
    # project root. Vite can prefer those stale files over vite.config.ts.
    @('vite.config.js', 'vite.config.cjs', 'vite.config.mjs', 'vite.config.d.ts') |
        ForEach-Object {
            $staleConfigPath = Join-Path $ProjectPath $_
            if (Test-Path -LiteralPath $staleConfigPath) {
                throw "Refusing to build while a stale generated Vite config exists: $staleConfigPath. Review and remove it manually."
            }
        }

    Write-Host 'Installing locked SWARM dependencies without lifecycle scripts...' -ForegroundColor Cyan
    npm ci --ignore-scripts
    if ($LASTEXITCODE -ne 0) { throw 'npm ci --ignore-scripts failed.' }

    Write-Host 'Building SWARM frontend...' -ForegroundColor Cyan

    $sectorumConfigPath = 'C:\SectorumData\sectorum.config'
    if (-not (Test-Path $sectorumConfigPath)) {
        throw "Production config was not found: $sectorumConfigPath"
    }

    [xml]$sectorumConfig = Get-Content $sectorumConfigPath
    $googleClientIdNode = $sectorumConfig.appSettings.add | Where-Object { $_.key -eq "GoogleClientId" } | Select-Object -First 1
    $googleClientId = if ($googleClientIdNode) { $googleClientIdNode.value.Trim() } else { "" }
    if ([string]::IsNullOrWhiteSpace($googleClientId)) {
        throw "GoogleClientId is missing from $sectorumConfigPath"
    }

    # Do not allow a stale shell environment variable to silently inject a
    # different OAuth client into the production bundle.
    $env:VITE_GOOGLE_CLIENT_ID = $googleClientId
    Write-Host 'Injected VITE_GOOGLE_CLIENT_ID from sectorum.config.' -ForegroundColor Gray

    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'SWARM frontend build failed.' }

    $bundleMatches = @(Get-ChildItem -LiteralPath (Join-Path $SourcePath 'assets') -Filter '*.js' -File |
        Select-String -SimpleMatch -Pattern $googleClientId)
    if ($bundleMatches.Count -eq 0) {
        throw 'The built SWARM bundle does not contain the GoogleClientId from production configuration.'
    }
} finally {
    Pop-Location
}

if (-not (Test-Path -LiteralPath (Join-Path $SourcePath 'index.html'))) {
    throw "SWARM build output was not found at $SourcePath"
}

function Assert-SwarmBundleComplete {
    param([string]$BundlePath)

    $indexPath = Join-Path $BundlePath 'index.html'
    if (-not (Test-Path -LiteralPath $indexPath)) {
        throw "SWARM build output is missing index.html: $indexPath"
    }

    $indexHtml = Get-Content -LiteralPath $indexPath -Raw

    $assetMatches = [regex]::Matches($indexHtml, '(?:src|href)="(?<asset>(?:/swarm/|\./)?assets/[^"]+)"')
    if ($assetMatches.Count -eq 0) {
        throw "SWARM index contains no /swarm/assets references: $indexPath"
    }

    foreach ($match in $assetMatches) {
        $relativeAssetPath = $match.Groups['asset'].Value -replace '^/swarm/', '' -replace '^\./', ''
        $relativeAssetPath = $relativeAssetPath.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
        $assetPath = Join-Path $BundlePath $relativeAssetPath
        if (-not (Test-Path -LiteralPath $assetPath)) {
            throw "SWARM index references a missing bundle asset: $assetPath"
        }
    }

    $securityConfigPath = Join-Path $BundlePath 'web.config'
    if (-not (Test-Path -LiteralPath $securityConfigPath)) {
        throw "SWARM bundle is missing its IIS security configuration: $securityConfigPath"
    }

    $securityConfig = Get-Content -LiteralPath $securityConfigPath -Raw
    $requiredSecurityMarkers = @(
        'https://game.sectorum.net/swarm/{R:1}',
        'Strict-Transport-Security',
        'X-Content-Type-Options',
        'X-Frame-Options',
        'Content-Security-Policy',
        "object-src 'none'",
        "frame-ancestors 'none'",
        'Access-Control-Allow-Origin'
    )
    foreach ($marker in $requiredSecurityMarkers) {
        if (-not $securityConfig.Contains($marker)) {
            throw "SWARM IIS security configuration is missing required protection '$marker': $securityConfigPath"
        }
    }
    if ($securityConfig -match 'name="Access-Control-Allow-Origin"\s+value="\*"') {
        throw "SWARM IIS security configuration must not allow wildcard CORS: $securityConfigPath"
    }
    if ($securityConfig -match 'unsafe-eval') {
        throw "SWARM Content Security Policy must not allow unsafe-eval: $securityConfigPath"
    }
}

Assert-SwarmBundleComplete -BundlePath $SourcePath
if (-not (Test-Path -LiteralPath $TargetPath)) {
    New-Item -ItemType Directory -Path $TargetPath -Force | Out-Null
}

Write-Host "Replacing SWARM files at $TargetPath while preserving prior hashed assets ..." -ForegroundColor Yellow
Get-ChildItem -LiteralPath $TargetPath -Force |
    Where-Object { $_.Name -ne 'assets' } |
    Remove-Item -Recurse -Force

# Keep previous hashed assets so cached HTML remains usable, and publish the
# new index only after every file it references is in place.
Get-ChildItem -LiteralPath $SourcePath -Force |
    Where-Object { $_.Name -ne 'index.html' } |
    Copy-Item -Destination $TargetPath -Recurse -Force
Copy-Item -LiteralPath (Join-Path $SourcePath 'index.html') -Destination (Join-Path $TargetPath 'index.html') -Force

Assert-SwarmBundleComplete -BundlePath $TargetPath

Write-Host 'SWARM frontend deployed to https://game.sectorum.net/swarm/' -ForegroundColor Green
