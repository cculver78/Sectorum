#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Rebuild and redeploy ASP.NET backend for Sectorum
#>

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Rebuilding ASP.NET Backend" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

$projectPath = "C:\deploy\SectorumApp\Sectorum"
$apiPath = "C:\inetpub\wwwroot\SectorumGame\api"
$appPoolName = "SectorumGameAppPool"

# Step 1: Pull latest
Write-Host "`n[1] Pulling latest changes..." -ForegroundColor Yellow
Set-Location $projectPath
git pull

# Step 2: Copy specific config files
Write-Host "`n[2] Copying configuration files..." -ForegroundColor Yellow

$productionConfigPath = "C:\SectorumData\sectorum.config"
$templateConfigPath = "C:\deploy\general\sectorum.config"

if (-not (Test-Path -LiteralPath $productionConfigPath)) {
    Copy-Item -Path $templateConfigPath -Destination $productionConfigPath
    Write-Host "  Created sectorum.config from the repository template. Populate local credentials before starting the application." -ForegroundColor Yellow
} else {
    Write-Host "  Preserving the existing machine-local sectorum.config and its credentials." -ForegroundColor Green
}

# OAuth tokens are DPAPI-protected at machine scope, so restrict access to the app pool and administrators.
[xml]$credentialConfig = Get-Content $productionConfigPath
$credentialSettings = if ($credentialConfig.appSettings) {
    $credentialConfig.appSettings
} elseif ($credentialConfig.configuration -and $credentialConfig.configuration.appSettings) {
    $credentialConfig.configuration.appSettings
} else {
    throw "Production config does not contain an appSettings section: $productionConfigPath"
}
$chatGptDirectorySetting = @($credentialSettings.add) | Where-Object { $_.key -eq "ChatGptDataDirectory" } | Select-Object -First 1
$dataDirectorySetting = @($credentialSettings.add) | Where-Object { $_.key -eq "DataDirectory" } | Select-Object -First 1
if ($chatGptDirectorySetting -and -not [string]::IsNullOrWhiteSpace($chatGptDirectorySetting.value)) {
    $chatGptDataPath = $chatGptDirectorySetting.value
} elseif ($dataDirectorySetting -and -not [string]::IsNullOrWhiteSpace($dataDirectorySetting.value)) {
    $chatGptDataPath = Join-Path $dataDirectorySetting.value "chatgpt"
} else {
    $chatGptDataPath = "C:\SectorumData\chatgpt"
}
$chatGptDataPath = [System.IO.Path]::GetFullPath($chatGptDataPath)
New-Item -ItemType Directory -Force -Path $chatGptDataPath | Out-Null
$chatGptCliUser = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$chatGptCliUserSid = $chatGptCliUser.User.Value
& icacls.exe $chatGptDataPath /inheritance:r /grant:r `
    "*S-1-5-18:(OI)(CI)F" `
    "*S-1-5-32-544:(OI)(CI)F" `
    "*${chatGptCliUserSid}:(OI)(CI)M" `
    "IIS AppPool\${appPoolName}:(OI)(CI)M" | Out-Null
if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Could not secure ChatGPT credential storage at $chatGptDataPath" -ForegroundColor Red
    exit 1
}
$chatGptExistingItems = @(Get-ChildItem -LiteralPath $chatGptDataPath -Force -Recurse)
foreach ($chatGptItem in $chatGptExistingItems) {
    & icacls.exe $chatGptItem.FullName /reset | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host "  ERROR: Could not apply the credential folder ACL to $($chatGptItem.FullName)" -ForegroundColor Red
        exit 1
    }
}
Write-Host "  ChatGPT credential storage ACL restricted to SYSTEM, Administrators, $($chatGptCliUser.Name), and $appPoolName at $chatGptDataPath." -ForegroundColor Green

Copy-Item -Path "C:\deploy\general\galaxydefaults.txt" -Destination "C:\SectorumData" -Force
$crewMembersJson = "C:\deploy\BaseInstallers\crewmembers.json"
if (Test-Path $crewMembersJson) {
    Copy-Item -Path $crewMembersJson -Destination "C:\SectorumData" -Force
    Write-Host "  crewmembers.json copied" -ForegroundColor Green
} else {
    Write-Host "  WARNING: crewmembers.json not found at $crewMembersJson" -ForegroundColor Yellow
}

# Step 3: Rebuild
Write-Host "`n[3] Rebuilding project..." -ForegroundColor Yellow
# Find MSBuild
$msBuildPath = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe | Select-Object -First 1

if (-not $msBuildPath) {
    Write-Host "  Trying standard paths..." -ForegroundColor Gray
    $paths = @(
        "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe",
        "C:\Program Files\Microsoft Visual Studio\2026\Community\MSBuild\Current\Bin\MSBuild.exe",
        "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
        "C:\Program Files\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe",
        "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe"
    )
    
    foreach ($path in $paths) {
        if (Test-Path $path) {
            $msBuildPath = $path
            break
        }
    }
}

if (-not $msBuildPath) {
    Write-Host "ERROR: Could not find MSBuild.exe!" -ForegroundColor Red
    exit 1
}

Write-Host "  Using MSBuild at: $msBuildPath" -ForegroundColor Gray

# Restore NuGet packages
Write-Host "  Restoring NuGet packages..." -ForegroundColor Gray
$nugetExe = "nuget.exe"
if (-not (Get-Command $nugetExe -ErrorAction SilentlyContinue)) {
    $nugetExe = "$projectPath\nuget.exe"
    if ((Test-Path $nugetExe) -and ((Get-Item $nugetExe).Length -lt 100000)) {
        Write-Host "  Removing invalid/corrupted nuget.exe..." -ForegroundColor Gray
        Remove-Item $nugetExe -Force -ErrorAction SilentlyContinue
    }
    if (-not (Test-Path $nugetExe)) {
        Write-Host "  Downloading nuget.exe..." -ForegroundColor Gray
        try {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest -Uri "https://dist.nuget.org/win-x86-commandline/latest/nuget.exe" -OutFile $nugetExe -UseBasicParsing
        }
        catch {
            Write-Host "  Failed to download nuget.exe: $_" -ForegroundColor Red
        }
    }
}

$restoreSuccess = $false
if (Test-Path $nugetExe) {
    Write-Host "  Running nuget restore..." -ForegroundColor Gray
    try {
        & $nugetExe restore Sectorum.sln
        if ($LASTEXITCODE -eq 0) { $restoreSuccess = $true }
    } catch {
        Write-Host "  nuget.exe failed to execute, attempting MSBuild restore fallback..." -ForegroundColor Yellow
        Remove-Item $nugetExe -Force -ErrorAction SilentlyContinue
    }
}

if (-not $restoreSuccess) {
    Write-Host "  Running MSBuild /t:Restore..." -ForegroundColor Gray
    & $msBuildPath Sectorum.sln /t:Restore /v:minimal
    if ($LASTEXITCODE -ne 0) {
        Write-Host "  ERROR: Package restore failed!" -ForegroundColor Red
        exit 1
    }
}

& $msBuildPath Sectorum.csproj /p:Configuration=Debug /t:Rebuild /v:minimal

if ($LASTEXITCODE -ne 0) {
    Write-Host "BUILD FAILED!" -ForegroundColor Red
    exit 1
}
Write-Host "  Build succeeded!" -ForegroundColor Green

# Build Sectorum.ChatGPTAuth CLI utility
$authProjectPath = Join-Path (Split-Path $projectPath -Parent) "Sectorum.ChatGPTAuth\Sectorum.ChatGPTAuth.csproj"
if (-not (Test-Path $authProjectPath)) {
    Write-Host "  ERROR: Sectorum.ChatGPTAuth project was not found: $authProjectPath" -ForegroundColor Red
    exit 1
}
Write-Host "  Building Sectorum.ChatGPTAuth CLI..." -ForegroundColor Gray
& $msBuildPath $authProjectPath /p:Configuration=Debug /t:Rebuild /v:minimal
if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Sectorum.ChatGPTAuth build failed; deployment stopped." -ForegroundColor Red
    exit 1
}
Write-Host "  Sectorum.ChatGPTAuth build succeeded!" -ForegroundColor Green

# Step 5: Stop app pool
Write-Host "`n[5] Stopping app pool..." -ForegroundColor Yellow
Import-Module WebAdministration
Stop-WebAppPool -Name $appPoolName -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

# Step 6: Copy files
Write-Host "`n[6] Copying to IIS..." -ForegroundColor Yellow
Copy-Item -Path "$projectPath\bin\*" -Destination "$apiPath\bin\" -Recurse -Force
$deployedWebConfigPath = Join-Path $apiPath "Web.config"
Copy-Item -Path "$projectPath\Web.config" -Destination $deployedWebConfigPath -Force
[xml]$deployedWebConfig = Get-Content -LiteralPath $deployedWebConfigPath
$compilationConfig = $deployedWebConfig.configuration.'system.web'.compilation
if (-not $compilationConfig) {
    throw "The deployed Web.config is missing system.web/compilation: $deployedWebConfigPath"
}
# ASP.NET enforces httpRuntime executionTimeout only when compilation debug mode is off.
$compilationConfig.SetAttribute("debug", "false")
$deployedWebConfig.Save($deployedWebConfigPath)
Write-Host "  Set the deployed ASP.NET application to debug=false so request executionTimeout is enforced." -ForegroundColor Green
if (-not (Test-Path "$apiPath\Views")) {
    New-Item -ItemType Directory -Force -Path "$apiPath\Views"
}
Copy-Item -Path "$projectPath\Views\*" -Destination "$apiPath\Views" -Recurse -Force
Write-Host "  Files copied!" -ForegroundColor Green

# Copy Sectorum.ChatGPTAuth to C:\deploy\ and C:\SectorumData\ for easy administrative execution
$authParent = Split-Path $projectPath -Parent
$candidateAuthDirs = @(
    "$authParent\Sectorum.ChatGPTAuth\bin\Debug\net472",
    "$authParent\Sectorum.ChatGPTAuth\bin\Debug",
    "$authParent\Sectorum.ChatGPTAuth\bin"
)
foreach ($dir in $candidateAuthDirs) {
    if (Test-Path "$dir\Sectorum.ChatGPTAuth.exe") {
        Copy-Item -Path "$dir\*" -Destination "C:\deploy\" -Force -ErrorAction SilentlyContinue
        Copy-Item -Path "$dir\*" -Destination "C:\SectorumData\" -Force -ErrorAction SilentlyContinue
        Write-Host "  Sectorum.ChatGPTAuth.exe deployed to C:\deploy\ and C:\SectorumData\" -ForegroundColor Green
        break
    }
}

# Step 7: Start app pool (with retry logic)
Write-Host "`n[7] Starting app pool..." -ForegroundColor Yellow

$maxRetries = 5
$retryDelay = 3  # seconds
$started = $false

for ($i = 1; $i -le $maxRetries; $i++) {
    # Wait for the app pool to leave any transitional state (e.g. Stopping)
    $waitAttempts = 0
    while ($waitAttempts -lt 10) {
        $poolState = (Get-WebAppPoolState -Name $appPoolName).Value
        if ($poolState -eq "Stopped" -or $poolState -eq "Started") {
            break
        }
        Write-Host "  App pool state is '$poolState', waiting..." -ForegroundColor Gray
        Start-Sleep -Seconds 2
        $waitAttempts++
    }

    # If already started (e.g. IIS auto-started it), we're done
    if ($poolState -eq "Started") {
        Write-Host "  App pool is already running." -ForegroundColor Green
        $started = $true
        break
    }

    try {
        Start-WebAppPool -Name $appPoolName -ErrorAction Stop
        Write-Host "  App pool started successfully!" -ForegroundColor Green
        $started = $true
        break
    }
    catch {
        Write-Host "  Attempt $i/$maxRetries failed: $($_.Exception.Message)" -ForegroundColor Yellow
        if ($i -lt $maxRetries) {
            Write-Host "  Retrying in $retryDelay seconds..." -ForegroundColor Yellow
            Start-Sleep -Seconds $retryDelay
            $retryDelay = $retryDelay + 2  # back off a bit each retry
        }
    }
}

if (-not $started) {
    Write-Host "  ERROR: Failed to start app pool '$appPoolName' after $maxRetries attempts!" -ForegroundColor Red
    Write-Host "  The game may be inaccessible. Try manually: Start-WebAppPool -Name $appPoolName" -ForegroundColor Red
    exit 1
}

Write-Host "`n========================================" -ForegroundColor Green
Write-Host "Backend Rebuild Complete!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "Test: http://game.sectorum.net/api/server/Command/getserverversion" -ForegroundColor Cyan
Set-Location "C:\deploy"
