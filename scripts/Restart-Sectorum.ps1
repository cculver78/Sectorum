#Requires -RunAsAdministrator
<##
.SYNOPSIS
    Restarts the Sectorum services and IIS applications.

.DESCRIPTION
    Restarts IIS, the Sectorum game application pool, and the Sectorum game
    website. Missing optional services, sites, or pools are reported and skipped.
#>

$IisServiceNames = @('WAS', 'W3SVC')

$AppPoolNames = @(
    'SectorumGameAppPool'
)

$WebsiteNames = @(
    'SectorumGame'
)

function Restart-ExistingService {
    param([Parameter(Mandatory)][string]$Name)

    $service = Get-Service -Name $Name -ErrorAction SilentlyContinue
    if ($null -eq $service) {
        Write-Host "Skipping service '$Name' (not installed)." -ForegroundColor Yellow
        return
    }

    Write-Host "Restarting service '$Name'..." -ForegroundColor Cyan
    Restart-Service -Name $Name -Force -ErrorAction Stop
    Write-Host "  $Name is $((Get-Service -Name $Name).Status)." -ForegroundColor Green
}

Import-Module WebAdministration -ErrorAction Stop

Write-Host 'Restarting Sectorum services and IIS applications...' -ForegroundColor White

foreach ($serviceName in $IisServiceNames) {
    Restart-ExistingService -Name $serviceName
}

foreach ($poolName in $AppPoolNames) {
    if (-not (Test-Path "IIS:\AppPools\$poolName")) {
        Write-Host "Skipping app pool '$poolName' (not found)." -ForegroundColor Yellow
        continue
    }

    Write-Host "Restarting app pool '$poolName'..." -ForegroundColor Cyan
    Restart-WebAppPool -Name $poolName -ErrorAction Stop
    Write-Host "  $poolName restarted." -ForegroundColor Green
}

foreach ($websiteName in $WebsiteNames) {
    $website = Get-Website -Name $websiteName -ErrorAction SilentlyContinue
    if ($null -eq $website) {
        Write-Host "Skipping website '$websiteName' (not found)." -ForegroundColor Yellow
        continue
    }

    Write-Host "Restarting website '$websiteName'..." -ForegroundColor Cyan
    Stop-Website -Name $websiteName -ErrorAction Stop
    Start-Website -Name $websiteName -ErrorAction Stop
    Write-Host "  $websiteName started." -ForegroundColor Green
}

Write-Host 'Sectorum restart complete.' -ForegroundColor Green
