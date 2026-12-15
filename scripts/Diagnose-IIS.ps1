#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Diagnose IIS configuration for Sectorum API
#>

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Sectorum IIS Diagnostic" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

$apiPath = "C:\inetpub\wwwroot\SectorumGame\api"

# 1. Check if files exist
Write-Host "`n[1] Checking API Files..." -ForegroundColor Yellow
$requiredFiles = @(
    "$apiPath\Web.config",
    "$apiPath\Global.asax",
    "$apiPath\bin\Sectorum.dll"
)

foreach ($file in $requiredFiles) {
    if (Test-Path $file) {
        Write-Host "  [OK] $file" -ForegroundColor Green
    }
    else {
        Write-Host "  [MISSING] $file" -ForegroundColor Red
    }
}

# 2. Check IIS Application
Write-Host "`n[2] Checking IIS Configuration..." -ForegroundColor Yellow
Import-Module WebAdministration

$app = Get-WebApplication -Site "SectorumGame" -Name "api" -ErrorAction SilentlyContinue
if ($app) {
    Write-Host "  [OK] /api sub-application exists" -ForegroundColor Green
    Write-Host "       Physical Path: $($app.PhysicalPath)" -ForegroundColor Gray
    Write-Host "       App Pool: $($app.applicationPool)" -ForegroundColor Gray
}
else {
    Write-Host "  [MISSING] /api sub-application not found!" -ForegroundColor Red
    Write-Host "  Creating it now..." -ForegroundColor Yellow
    New-WebApplication -Name "api" -Site "SectorumGame" -PhysicalPath $apiPath -ApplicationPool "SectorumGameAppPool"
}

# 3. Check App Pool
Write-Host "`n[3] Checking App Pool..." -ForegroundColor Yellow
$poolState = Get-WebAppPoolState -Name "SectorumGameAppPool" -ErrorAction SilentlyContinue
if ($poolState) {
    Write-Host "  State: $($poolState.Value)" -ForegroundColor $(if ($poolState.Value -eq "Started") { "Green" } else { "Red" })
    
    $pool = Get-ItemProperty "IIS:\AppPools\SectorumGameAppPool"
    Write-Host "  .NET Runtime: $($pool.managedRuntimeVersion)" -ForegroundColor Gray
    Write-Host "  Pipeline Mode: $($pool.managedPipelineMode)" -ForegroundColor Gray
}
else {
    Write-Host "  [ERROR] App pool not found!" -ForegroundColor Red
}

# 4. Check ASP.NET Registration
Write-Host "`n[4] Checking ASP.NET 4.x Registration..." -ForegroundColor Yellow
$aspnetPath = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\aspnet_regiis.exe"
if (Test-Path $aspnetPath) {
    Write-Host "  [OK] ASP.NET 4.x framework found" -ForegroundColor Green
}
else {
    Write-Host "  [WARNING] aspnet_regiis.exe not found at expected location" -ForegroundColor Yellow
}

# Check handler mappings
$handlers = Get-WebHandler -PSPath "IIS:\Sites\SectorumGame\api" -ErrorAction SilentlyContinue | Where-Object { $_.Name -like "*Extensionless*" }
if ($handlers) {
    Write-Host "  [OK] ExtensionlessUrlHandler found" -ForegroundColor Green
}
else {
    Write-Host "  [WARNING] ExtensionlessUrlHandler not found - ASP.NET may not be registered" -ForegroundColor Red
}

# 5. Check Permissions
Write-Host "`n[5] Checking Permissions..." -ForegroundColor Yellow
$acl = Get-Acl $apiPath
$identity = "IIS AppPool\SectorumGameAppPool"
$hasPermission = $acl.Access | Where-Object { $_.IdentityReference -like "*SectorumGameAppPool*" }
if ($hasPermission) {
    Write-Host "  [OK] App pool identity has permissions" -ForegroundColor Green
}
else {
    Write-Host "  [WARNING] App pool identity may not have permissions" -ForegroundColor Yellow
    Write-Host "  Adding permissions..." -ForegroundColor Yellow
    $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
        $identity, "ReadAndExecute", "ContainerInherit,ObjectInherit", "None", "Allow")
    $acl.SetAccessRule($rule)
    Set-Acl $apiPath $acl
}

# 6. Check config file
Write-Host "`n[6] Checking sectorum.config..." -ForegroundColor Yellow
$configPath = "C:\SectorumData\sectorum.config"
if (Test-Path $configPath) {
    Write-Host "  [OK] Config file exists" -ForegroundColor Green
    $content = Get-Content $configPath -Raw
    if ($content -match "DatabaseServer" -or $content -match "DatabaseConnectionString") {
        Write-Host "  [OK] Has database configuration" -ForegroundColor Green
    }
    else {
        Write-Host "  [WARNING] No database configuration found!" -ForegroundColor Yellow
    }
}
else {
    Write-Host "  [MISSING] $configPath" -ForegroundColor Red
}

# 7. Try to fix common issues
Write-Host "`n[7] Attempting Fixes..." -ForegroundColor Yellow

# Re-register ASP.NET if available
if (Test-Path $aspnetPath) {
    Write-Host "  Re-registering ASP.NET with IIS..." -ForegroundColor Yellow
    & $aspnetPath -i -enable 2>&1 | Out-Null
}

# Restart app pool
Write-Host "  Restarting app pool..." -ForegroundColor Yellow
Restart-WebAppPool -Name "SectorumGameAppPool" -ErrorAction SilentlyContinue

Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "Diagnostic Complete" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Final test
Write-Host "`nTesting API..." -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "http://game.sectorum.net/api/server/Command/getserverversion" -UseBasicParsing -TimeoutSec 5
    Write-Host "[SUCCESS] API responded: $($response.Content)" -ForegroundColor Green
}
catch {
    Write-Host "[FAILED] API test failed: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "`nCheck the Windows Event Viewer for ASP.NET errors:" -ForegroundColor Yellow
    Write-Host "  Event Viewer > Windows Logs > Application" -ForegroundColor Gray
}
