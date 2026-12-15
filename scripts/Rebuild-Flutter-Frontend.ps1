#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Rebuild and redeploy the Flutter web frontend for Sectorum
    
.DESCRIPTION
    This script:
    1. Pulls the latest changes from git
    2. Runs flutter build web --release
    3. Stops the game app pool
    4. Copies the built files to the IIS /old classic-client folder
    5. Restarts the game app pool
    
.NOTES
    Run this script as Administrator. Flutter must be in PATH.
#>

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Rebuilding Flutter Frontend" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

$RepoPath = "C:\deploy"
$FlutterProjectPath = "$RepoPath\sectorum"
$SourcePathFrontend = "$FlutterProjectPath\build\web"
$GameSiteRoot = "C:\inetpub\wwwroot\SectorumGame"
$FlutterTargetPath = Join-Path $GameSiteRoot 'old'
$appPoolName = "SectorumGameAppPool"
$sectorumConfigPath = "C:\SectorumData\sectorum.config"

# Step 1: Pull latest changes
Write-Host "`n[1] Pulling latest changes..." -ForegroundColor Yellow

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Write-Host "  ERROR: Git is not installed or not in PATH" -ForegroundColor Red
    exit 1
}

Set-Location $RepoPath
git fetch origin
if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Git fetch failed!" -ForegroundColor Red
    exit 1
}

Write-Host 'Resetting local changes and pulling the latest Sectorum source...' -ForegroundColor Cyan
$resetResult = cmd.exe /c "git reset --hard 2>&1"
$resetResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
$cleanResult = cmd.exe /c "git clean -fd 2>&1"
$cleanResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
$pullResult = cmd.exe /c "git pull --ff-only 2>&1"
$pullResult | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Git pull failed. Resolve local changes or branch divergence before rebuilding." -ForegroundColor Red
    exit 1
}

Write-Host "  Git pull complete!" -ForegroundColor Green

# Step 2: Build Flutter
Write-Host "`n[2] Building Flutter web..." -ForegroundColor Yellow

if (-not (Get-Command flutter -ErrorAction SilentlyContinue)) {
    Write-Host "  ERROR: Flutter is not installed or not in PATH" -ForegroundColor Red
    exit 1
}

Set-Location $FlutterProjectPath

if (-not (Test-Path $sectorumConfigPath)) {
    Write-Host "  ERROR: Sectorum config not found at $sectorumConfigPath" -ForegroundColor Red
    exit 1
}

[xml]$sectorumConfig = Get-Content $sectorumConfigPath
$googleClientIdNode = $sectorumConfig.appSettings.add | Where-Object { $_.key -eq "GoogleClientId" } | Select-Object -First 1
$googleClientId = if ($googleClientIdNode) { $googleClientIdNode.value } else { "" }
if ([string]::IsNullOrWhiteSpace($googleClientId)) {
    Write-Host "  ERROR: GoogleClientId is missing from $sectorumConfigPath" -ForegroundColor Red
    exit 1
}

flutter build web --release --base-href "/old/" --dart-define="GOOGLE_CLIENT_ID=$googleClientId"

if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Flutter build failed!" -ForegroundColor Red
    exit 1
}

Write-Host "  Flutter build complete!" -ForegroundColor Green

# Step 3: Stop app pool
Write-Host "`n[3] Stopping app pool..." -ForegroundColor Yellow
Import-Module WebAdministration
Stop-WebAppPool -Name $appPoolName -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

# Step 4: Deploy to IIS
Write-Host "`n[4] Copying to IIS..." -ForegroundColor Yellow

if (Test-Path $SourcePathFrontend) {
    if (-not (Test-Path -LiteralPath $FlutterTargetPath)) {
        New-Item -ItemType Directory -Path $FlutterTargetPath -Force | Out-Null
    }
    Get-ChildItem -LiteralPath $FlutterTargetPath -Force | Remove-Item -Recurse -Force
    Get-ChildItem -Path $SourcePathFrontend | Copy-Item -Destination $FlutterTargetPath -Recurse -Force
    Write-Host "  Flutter classic client deployed to /old/. React root and /api were not modified." -ForegroundColor Green
}
else {
    Write-Host "  ERROR: Frontend build not found at $SourcePathFrontend" -ForegroundColor Red
    exit 1
}

# Step 5: Start app pool (with retry logic)
Write-Host "`n[5] Starting app pool..." -ForegroundColor Yellow

$maxRetries = 5
$retryDelay = 3

for ($i = 1; $i -le $maxRetries; $i++) {
    $waitAttempts = 0
    while ($waitAttempts -lt 10) {
        $poolState = (Get-WebAppPoolState -Name $appPoolName).Value
        if ($poolState -eq "Stopped" -or $poolState -eq "Started") { break }
        Write-Host "  App pool state is '$poolState', waiting..." -ForegroundColor Gray
        Start-Sleep -Seconds 2
        $waitAttempts++
    }

    if ($poolState -eq "Started") {
        Write-Host "  App pool is already running." -ForegroundColor Green
        break
    }

    try {
        Start-WebAppPool -Name $appPoolName -ErrorAction Stop
        Write-Host "  App pool started!" -ForegroundColor Green
        break
    }
    catch {
        Write-Host "  Attempt $i/$maxRetries failed: $($_.Exception.Message)" -ForegroundColor Yellow
        if ($i -lt $maxRetries) {
            Start-Sleep -Seconds $retryDelay
            $retryDelay += 2
        }
    }
}

Write-Host "`n========================================" -ForegroundColor Green
Write-Host "Frontend Rebuild Complete!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "Test: http://game.sectorum.net" -ForegroundColor Cyan
Set-Location "C:\deploy"
