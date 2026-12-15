#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Pull latest changes and redeploy Sectorum to IIS
    
.DESCRIPTION
    This script:
    1. Pulls latest changes from git
    2. Rebuilds Flutter web
    3. Copies updated files to IIS sites
    4. Restarts the application pools
    
.NOTES
    Run this script as Administrator after initial deployment
#>

# =============================================================================
# CONFIGURATION - MUST MATCH Deploy-Sectorum-IIS.ps1
# =============================================================================
$RepoPath = "C:\deploy"                                    # Where you cloned the repo

# Source paths (in repo)
$SourcePathBackend = "$RepoPath\SectorumApp\Publish"
$SourcePathFrontend = "$RepoPath\sectorum\build\web"
$SourcePathMarketing = "$RepoPath\website"
$FlutterProjectPath = "$RepoPath\sectorum"

# Destination paths (IIS sites)
$GameSiteRoot = "C:\inetpub\wwwroot\SectorumGame"
$BackendPath = "$GameSiteRoot\api"
$FlutterTargetPath = "$GameSiteRoot\old"
$MarketingSiteRoot = "C:\inetpub\wwwroot\SectorumWeb"

# App pool names
$GameAppPoolName = "SectorumGameAppPool"
$MarketingAppPoolName = "SectorumWebAppPool"

# Config path
$ConfigPath = "C:\SectorumData"

# Options
$RebuildFlutter = $true                                    # Set to $false to skip Flutter build
$RestartAppPools = $true                                   # Restart app pools after deploy

# =============================================================================
# STEP 1: PULL LATEST CHANGES
# =============================================================================
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "STEP 1: Pulling Latest Changes" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

Set-Location $RepoPath

# Check if git is available
if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Write-Host "  ERROR: Git is not installed or not in PATH" -ForegroundColor Red
    exit 1
}

# Pull latest changes
Write-Host "  Fetching from origin..." -ForegroundColor Yellow
git fetch origin

Write-Host 'Resetting local changes and pulling the latest Sectorum updates...' -ForegroundColor Cyan
$resetResult = cmd.exe /c "git reset --hard 2>&1"
$resetResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
$cleanResult = cmd.exe /c "git clean -fd 2>&1"
$cleanResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
$pullResult = cmd.exe /c "git pull --ff-only 2>&1"
Write-Host "  $pullResult" -ForegroundColor Gray

if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Git pull failed!" -ForegroundColor Red
    exit 1
}

Write-Host "  Git pull complete!" -ForegroundColor Green

# =============================================================================
# STEP 2: REBUILD FLUTTER WEB
# =============================================================================
if ($RebuildFlutter) {
    Write-Host "`n========================================" -ForegroundColor Cyan
    Write-Host "STEP 2: Rebuilding Flutter Web" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan

    $RebuildFrontendScript = "$RepoPath\Rebuild-Flutter-Frontend.ps1"
    if (-not (Test-Path $RebuildFrontendScript)) {
        Write-Host "  ERROR: Frontend rebuild script not found at $RebuildFrontendScript" -ForegroundColor Red
        exit 1
    }

    Write-Host "  Running Rebuild-Flutter-Frontend.ps1..." -ForegroundColor Yellow
    & $RebuildFrontendScript

    if ($LASTEXITCODE -ne 0) {
        Write-Host "  ERROR: Frontend rebuild failed!" -ForegroundColor Red
        exit 1
    }

    Write-Host "  Frontend rebuild script complete!" -ForegroundColor Green
}
else {
    Write-Host "`n  [Skipping Flutter rebuild]" -ForegroundColor Gray
}

# =============================================================================
# STEP 3: STOP APP POOLS
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 3: Stopping App Pools" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

Import-Module WebAdministration

if ($RestartAppPools) {
    Stop-WebAppPool -Name $GameAppPoolName -ErrorAction SilentlyContinue
    Stop-WebAppPool -Name $MarketingAppPoolName -ErrorAction SilentlyContinue
    Write-Host "  App pools stopped" -ForegroundColor Green
    
    # Wait for pools to fully stop
    Start-Sleep -Seconds 2
}

# =============================================================================
# STEP 4: DEPLOY UPDATED FILES
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 4: Deploying Updated Files" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Deploy Configurations
Write-Host "`n  [CONFIGURATIONS]" -ForegroundColor Magenta
if (-not (Test-Path $ConfigPath)) {
    New-Item -ItemType Directory -Path $ConfigPath -Force | Out-Null
}
Write-Host "  Copying galaxydefaults.txt..." -ForegroundColor Yellow
Copy-Item -Path "$RepoPath\General\galaxydefaults.txt" -Destination $ConfigPath -Force
Write-Host "  galaxydefaults.txt deployed!" -ForegroundColor Green

Write-Host "  Copying Names folder..." -ForegroundColor Yellow
if (-not (Test-Path "$ConfigPath\Names")) {
    New-Item -ItemType Directory -Path "$ConfigPath\Names" -Force | Out-Null
}
Copy-Item -Path "$RepoPath\General\Names\*" -Destination "$ConfigPath\Names" -Recurse -Force
Write-Host "  Names folder deployed!" -ForegroundColor Green

$targetConfig = "$ConfigPath\sectorum.config"
if (-not (Test-Path $targetConfig)) {
    Write-Host "  sectorum.config not found. Copying template..." -ForegroundColor Yellow
    Copy-Item -Path "$RepoPath\General\sectorum.config" -Destination $targetConfig -Force
    Write-Host "  sectorum.config deployed!" -ForegroundColor Green
} else {
    Write-Host "  sectorum.config already exists. Skipping copy to preserve production credentials." -ForegroundColor Yellow
}

# Deploy Backend
Write-Host "`n  [BACKEND]" -ForegroundColor Magenta
if (Test-Path $SourcePathBackend) {
    Write-Host "  Copying ASP.NET backend..." -ForegroundColor Yellow
    Copy-Item -Path "$SourcePathBackend\*" -Destination $BackendPath -Recurse -Force
    Write-Host "  Backend deployed!" -ForegroundColor Green
}
else {
    Write-Host "  WARNING: Backend not found at $SourcePathBackend" -ForegroundColor Red
}

# Deploy Flutter Frontend
Write-Host "`n  [FLUTTER FRONTEND]" -ForegroundColor Magenta
if (Test-Path $SourcePathFrontend) {
    Write-Host "  Copying Flutter frontend to /old/..." -ForegroundColor Yellow
    if (-not (Test-Path -LiteralPath $FlutterTargetPath)) {
        New-Item -ItemType Directory -Path $FlutterTargetPath -Force | Out-Null
    }
    Get-ChildItem -LiteralPath $FlutterTargetPath -Force | Remove-Item -Recurse -Force
    Get-ChildItem -Path $SourcePathFrontend | Copy-Item -Destination $FlutterTargetPath -Recurse -Force
    Write-Host "  Flutter classic client deployed to /old/." -ForegroundColor Green
}
else {
    Write-Host "  WARNING: Frontend not found at $SourcePathFrontend" -ForegroundColor Red
}

# Deploy Marketing Site
Write-Host "`n  [MARKETING SITE]" -ForegroundColor Magenta
if (Test-Path $SourcePathMarketing) {
    Write-Host "  Copying marketing website..." -ForegroundColor Yellow
    Copy-Item -Path "$SourcePathMarketing\*" -Destination $MarketingSiteRoot -Recurse -Force
    Write-Host "  Marketing site deployed!" -ForegroundColor Green
}
else {
    Write-Host "  WARNING: Marketing site not found at $SourcePathMarketing" -ForegroundColor Red
}

# =============================================================================
# STEP 5: RESTART APP POOLS
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 5: Restarting App Pools" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

if ($RestartAppPools) {
    # Helper function to reliably start an app pool with retry logic
    function Start-AppPoolReliably {
        param([string]$PoolName)
        
        $maxRetries = 5
        $retryDelay = 3
        
        for ($i = 1; $i -le $maxRetries; $i++) {
            # Wait for pool to leave transitional state
            $waitAttempts = 0
            while ($waitAttempts -lt 10) {
                $poolState = (Get-WebAppPoolState -Name $PoolName).Value
                if ($poolState -eq "Stopped" -or $poolState -eq "Started") { break }
                Write-Host "  $PoolName state is '$poolState', waiting..." -ForegroundColor Gray
                Start-Sleep -Seconds 2
                $waitAttempts++
            }
            
            if ($poolState -eq "Started") {
                Write-Host "  $PoolName is already running." -ForegroundColor Green
                return $true
            }
            
            try {
                Start-WebAppPool -Name $PoolName -ErrorAction Stop
                Write-Host "  $PoolName started!" -ForegroundColor Green
                return $true
            }
            catch {
                Write-Host "  Attempt $i/$maxRetries to start $PoolName failed: $($_.Exception.Message)" -ForegroundColor Yellow
                if ($i -lt $maxRetries) {
                    Start-Sleep -Seconds $retryDelay
                    $retryDelay += 2
                }
            }
        }
        
        Write-Host "  ERROR: Failed to start $PoolName after $maxRetries attempts!" -ForegroundColor Red
        return $false
    }
    
    $gameOk = Start-AppPoolReliably -PoolName $GameAppPoolName
    $marketingOk = Start-AppPoolReliably -PoolName $MarketingAppPoolName
    
    if (-not $gameOk -or -not $marketingOk) {
        Write-Host "  WARNING: One or more app pools failed to start!" -ForegroundColor Red
    } else {
        Write-Host "  App pools restarted!" -ForegroundColor Green
    }
}

# =============================================================================
# STEP 6: REBUILD BACKEND
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 6: Running Backend Rebuild Script" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

$RebuildBackendScript = "$RepoPath\Rebuild-Backend.ps1"
if (-not (Test-Path $RebuildBackendScript)) {
    Write-Host "  ERROR: Backend rebuild script not found at $RebuildBackendScript" -ForegroundColor Red
    exit 1
}

Write-Host "  Running Rebuild-Backend.ps1..." -ForegroundColor Yellow
& $RebuildBackendScript

if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Backend rebuild failed!" -ForegroundColor Red
    exit 1
}

Write-Host "  Backend rebuild script complete!" -ForegroundColor Green

# =============================================================================
# STEP 7: REBUILD REACT FRONTEND
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 7: Running React Frontend Rebuild Script" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

$RebuildReactScript = "$RepoPath\Rebuild-React-Frontend.ps1"
if (-not (Test-Path $RebuildReactScript)) {
    Write-Host "  ERROR: React frontend rebuild script not found at $RebuildReactScript" -ForegroundColor Red
    exit 1
}

Write-Host "  Running Rebuild-React-Frontend.ps1..." -ForegroundColor Yellow
& $RebuildReactScript

if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: React frontend rebuild failed!" -ForegroundColor Red
    exit 1
}

Write-Host "  React frontend rebuild script complete!" -ForegroundColor Green

# =============================================================================
# COMPLETE
# =============================================================================
Write-Host "`n" -NoNewline
Write-Host "========================================" -ForegroundColor Green
Write-Host "     UPDATE COMPLETE!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "Sites updated:" -ForegroundColor White
Write-Host "  - http://game.sectorum.net" -ForegroundColor Cyan
Write-Host "  - http://sectorum.net" -ForegroundColor Cyan
Write-Host ""
