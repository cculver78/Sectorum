#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Deploy Sectorum game to IIS on Windows Server 2025
    
.DESCRIPTION
    This script:
    1. Installs IIS and required features
    2. Installs .NET Framework 4.7.2 hosting components
    3. Creates the website and application pool
    4. Configures proper permissions
    5. Deploys the Flutter web frontend and ASP.NET backend
    
.NOTES
    Run this script as Administrator on a fresh Windows Server 2025
    Adjust the paths at the top as needed
#>

# =============================================================================
# CONFIGURATION - ADJUST THESE PATHS
# =============================================================================

# ----- GAME SITE (React root + Flutter classic + ASP.NET API) -----
$GameSiteName = "SectorumGame"
$GameHostName = "game.sectorum.net"
$GameAppPoolName = "SectorumGameAppPool"
$SourcePathBackend = "C:\deploy\SectorumApp\Publish"       # Your published ASP.NET backend
$SourcePathFrontend = "C:\deploy\sectorum\build\web"       # Your Flutter web build
$GameSiteRoot = "C:\inetpub\wwwroot\SectorumGame"          # Game site root
$BackendPath = "$GameSiteRoot\api"                         # Backend at /api
$FlutterTargetPath = "$GameSiteRoot\old"                  # Flutter classic client at /old

# ----- MARKETING SITE (Static HTML) -----
$MarketingSiteName = "SectorumWeb"
$MarketingHostName = "sectorum.net"                        # Main domain
$MarketingHostNameWww = "www.sectorum.net"                 # WWW alias
$MarketingAppPoolName = "SectorumWebAppPool"
$SourcePathMarketing = "C:\deploy\website"                 # Your static website folder
$MarketingSiteRoot = "C:\inetpub\wwwroot\SectorumWeb"      # Marketing site root

# ----- SHARED CONFIG -----
$ConfigPath = "C:\SectorumData"                            # Config folder (referenced in Web.config)
$HttpPort = 80
$HttpsPort = 443
$EnableHttps = $false                                      # Set to $true after you have SSL certificates

# =============================================================================
# STEP 1: INSTALL IIS AND REQUIRED FEATURES
# =============================================================================
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "STEP 1: Installing IIS and Features" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Install IIS with ASP.NET 4.x support
$features = @(
    "Web-Server",                           # IIS Web Server
    "Web-WebServer",                        # Web Server role
    "Web-Common-Http",                      # Common HTTP features
    "Web-Default-Doc",                      # Default Document
    "Web-Dir-Browsing",                     # Directory Browsing
    "Web-Http-Errors",                      # HTTP Errors
    "Web-Static-Content",                   # Static Content
    "Web-Http-Redirect",                    # HTTP Redirect
    "Web-Health",                           # Health and Diagnostics
    "Web-Http-Logging",                     # HTTP Logging
    "Web-Log-Libraries",                    # Logging Tools
    "Web-Request-Monitor",                  # Request Monitor
    "Web-Security",                         # Security
    "Web-Filtering",                        # Request Filtering
    "Web-Basic-Auth",                       # Basic Authentication
    "Web-Windows-Auth",                     # Windows Authentication
    "Web-App-Dev",                          # Application Development
    "Web-Net-Ext45",                        # .NET Extensibility 4.x
    "Web-Asp-Net45",                        # ASP.NET 4.x
    "Web-ISAPI-Ext",                        # ISAPI Extensions
    "Web-ISAPI-Filter",                     # ISAPI Filters
    "Web-WebSockets",                       # WebSockets (for SignalR if needed)
    "Web-Mgmt-Tools",                       # Management Tools
    "Web-Mgmt-Console",                     # IIS Management Console
    "Web-Scripting-Tools",                  # IIS Management Scripts and Tools
    "NET-Framework-45-Features",            # .NET Framework 4.5 Features
    "NET-Framework-45-Core",                # .NET Framework 4.5
    "NET-Framework-45-ASPNET",              # ASP.NET 4.5
    "NET-WCF-Services45",                   # WCF Services
    "NET-WCF-HTTP-Activation45"             # HTTP Activation
)

foreach ($feature in $features) {
    $installed = Get-WindowsFeature -Name $feature
    if (-not $installed.Installed) {
        Write-Host "  Installing $feature..." -ForegroundColor Yellow
        Install-WindowsFeature -Name $feature -IncludeManagementTools | Out-Null
    }
    else {
        Write-Host "  $feature already installed" -ForegroundColor Green
    }
}

Write-Host "`nIIS Features installation complete!" -ForegroundColor Green

# =============================================================================
# STEP 2: VERIFY/INSTALL .NET FRAMEWORK 4.7.2
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 2: Checking .NET Framework 4.7.2" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Check .NET Framework version
$ndpKey = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue
if ($ndpKey -and $ndpKey.Release -ge 461808) {
    Write-Host "  .NET Framework 4.7.2 or higher is installed (Release: $($ndpKey.Release))" -ForegroundColor Green
}
else {
    Write-Host "  .NET Framework 4.7.2 not found!" -ForegroundColor Red
    Write-Host "  Downloading .NET Framework 4.7.2 installer..." -ForegroundColor Yellow
    
    $installerUrl = "https://go.microsoft.com/fwlink/?LinkId=863262"
    $installerPath = "$env:TEMP\ndp472-kb4054530-x86-x64-allos-enu.exe"
    
    try {
        Invoke-WebRequest -Uri $installerUrl -OutFile $installerPath
        Write-Host "  Running .NET Framework 4.7.2 installer (this may take several minutes)..." -ForegroundColor Yellow
        Start-Process -FilePath $installerPath -ArgumentList "/quiet /norestart" -Wait
        Write-Host "  .NET Framework 4.7.2 installed successfully!" -ForegroundColor Green
        Write-Host "  NOTE: A server restart may be required." -ForegroundColor Yellow
    }
    catch {
        Write-Host "  ERROR: Could not download/install .NET Framework 4.7.2" -ForegroundColor Red
        Write-Host "  Please install manually from: https://dotnet.microsoft.com/download/dotnet-framework/net472" -ForegroundColor Yellow
    }
}

# =============================================================================
# STEP 3: CREATE DIRECTORIES AND CONFIG FOLDER
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 3: Creating Directories" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Create all directories
$directories = @($GameSiteRoot, $BackendPath, $FlutterTargetPath, $MarketingSiteRoot, $ConfigPath)
foreach ($dir in $directories) {
    if (-not (Test-Path $dir)) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        Write-Host "  Created: $dir" -ForegroundColor Green
    }
    else {
        Write-Host "  Exists: $dir" -ForegroundColor Yellow
    }
}

# Create placeholder config file if it doesn't exist
$configFile = "$ConfigPath\sectorum.config"
if (-not (Test-Path $configFile)) {
    @"
<?xml version="1.0" encoding="utf-8"?>
<appSettings>
    <!-- Add your Sectorum configuration settings here -->
    <!-- Example: <add key="DatabaseConnectionString" value="your-connection-string" /> -->
</appSettings>
"@ | Out-File -FilePath $configFile -Encoding utf8
    Write-Host "  Created placeholder config: $configFile" -ForegroundColor Green
    Write-Host "  IMPORTANT: Edit this file with your actual settings!" -ForegroundColor Yellow
}

# =============================================================================
# STEP 4: IMPORT IIS MODULE AND CREATE APP POOLS
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 4: Configuring IIS Application Pools" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

Import-Module WebAdministration

# Function to create an application pool
function New-SectorumAppPool {
    param($PoolName, $DotNetVersion)
    
    if (Test-Path "IIS:\AppPools\$PoolName") {
        Remove-WebAppPool -Name $PoolName
        Write-Host "  Removed existing app pool: $PoolName" -ForegroundColor Yellow
    }
    
    New-WebAppPool -Name $PoolName
    Set-ItemProperty "IIS:\AppPools\$PoolName" -Name "managedRuntimeVersion" -Value $DotNetVersion
    Set-ItemProperty "IIS:\AppPools\$PoolName" -Name "managedPipelineMode" -Value "Integrated"
    Set-ItemProperty "IIS:\AppPools\$PoolName" -Name "enable32BitAppOnWin64" -Value $false
    Set-ItemProperty "IIS:\AppPools\$PoolName" -Name "startMode" -Value "AlwaysRunning"
    Set-ItemProperty "IIS:\AppPools\$PoolName" -Name "processModel.identityType" -Value "ApplicationPoolIdentity"
    
    Write-Host "  Created Application Pool: $PoolName (.NET $DotNetVersion)" -ForegroundColor Green
}

# Create Game App Pool (.NET 4.0 for ASP.NET backend)
New-SectorumAppPool -PoolName $GameAppPoolName -DotNetVersion "v4.0"

# Create Marketing App Pool (No managed code - static files only)
New-SectorumAppPool -PoolName $MarketingAppPoolName -DotNetVersion ""
Write-Host "    (No managed code - static files only)" -ForegroundColor Gray

# =============================================================================
# STEP 5: CREATE WEBSITES
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 5: Creating IIS Websites" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Remove default website if needed
$defaultSite = Get-Website -Name "Default Web Site" -ErrorAction SilentlyContinue
if ($defaultSite) {
    Write-Host "  Stopping Default Web Site..." -ForegroundColor Yellow
    Stop-Website -Name "Default Web Site"
}

# ----- GAME SITE -----
Write-Host "`n  [GAME SITE]" -ForegroundColor Magenta

$existingSite = Get-Website -Name $GameSiteName -ErrorAction SilentlyContinue
if ($existingSite) {
    Remove-Website -Name $GameSiteName
    Write-Host "  Removed existing website: $GameSiteName" -ForegroundColor Yellow
}

New-Website -Name $GameSiteName `
    -PhysicalPath $GameSiteRoot `
    -ApplicationPool $GameAppPoolName `
    -Port $HttpPort `
    -HostHeader $GameHostName `
    -Force

Write-Host "  Created Website: $GameSiteName" -ForegroundColor Green
Write-Host "    - HTTP: http://$GameHostName" -ForegroundColor Gray

if ($EnableHttps) {
    New-WebBinding -Name $GameSiteName -Protocol "https" -Port $HttpsPort -HostHeader $GameHostName
    Write-Host "    - HTTPS: https://$GameHostName" -ForegroundColor Gray
}

# ----- MARKETING SITE -----
Write-Host "`n  [MARKETING SITE]" -ForegroundColor Magenta

$existingMarketingSite = Get-Website -Name $MarketingSiteName -ErrorAction SilentlyContinue
if ($existingMarketingSite) {
    Remove-Website -Name $MarketingSiteName
    Write-Host "  Removed existing website: $MarketingSiteName" -ForegroundColor Yellow
}

New-Website -Name $MarketingSiteName `
    -PhysicalPath $MarketingSiteRoot `
    -ApplicationPool $MarketingAppPoolName `
    -Port $HttpPort `
    -HostHeader $MarketingHostName `
    -Force

Write-Host "  Created Website: $MarketingSiteName" -ForegroundColor Green
Write-Host "    - HTTP: http://$MarketingHostName" -ForegroundColor Gray

# Add www binding
New-WebBinding -Name $MarketingSiteName -Protocol "http" -Port $HttpPort -HostHeader $MarketingHostNameWww
Write-Host "    - HTTP: http://$MarketingHostNameWww" -ForegroundColor Gray

if ($EnableHttps) {
    New-WebBinding -Name $MarketingSiteName -Protocol "https" -Port $HttpsPort -HostHeader $MarketingHostName
    New-WebBinding -Name $MarketingSiteName -Protocol "https" -Port $HttpsPort -HostHeader $MarketingHostNameWww
    Write-Host "    - HTTPS: https://$MarketingHostName" -ForegroundColor Gray
    Write-Host "    - HTTPS: https://$MarketingHostNameWww" -ForegroundColor Gray
}

# =============================================================================
# STEP 6: CREATE BACKEND APPLICATION (/api)
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 6: Creating Backend Application (/api)" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Create the backend as a sub-application under /api on the game site
New-WebApplication -Name "api" `
    -Site $GameSiteName `
    -PhysicalPath $BackendPath `
    -ApplicationPool $GameAppPoolName

Write-Host "  Created sub-application: http://$GameHostName/api" -ForegroundColor Green

# =============================================================================
# STEP 7: SET PERMISSIONS
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 7: Setting Permissions" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Function to set folder permissions
function Set-FolderPermission {
    param($Path, $Identity, $Rights)
    
    if (Test-Path $Path) {
        $acl = Get-Acl $Path
        $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
            $Identity, $Rights, "ContainerInherit,ObjectInherit", "None", "Allow")
        $acl.SetAccessRule($rule)
        Set-Acl $Path $acl
        Write-Host "  Set permissions on: $Path" -ForegroundColor Green
    }
}

# Set permissions for Game site
$gamePoolIdentity = "IIS AppPool\$GameAppPoolName"
Set-FolderPermission -Path $GameSiteRoot -Identity $gamePoolIdentity -Rights "ReadAndExecute"
Set-FolderPermission -Path $ConfigPath -Identity $gamePoolIdentity -Rights "Read"

# Set permissions for Marketing site
$marketingPoolIdentity = "IIS AppPool\$MarketingAppPoolName"
Set-FolderPermission -Path $MarketingSiteRoot -Identity $marketingPoolIdentity -Rights "ReadAndExecute"

Write-Host "  Permissions configured" -ForegroundColor Green

# =============================================================================
# STEP 8: CONFIGURE MIME TYPES FOR FLUTTER
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 8: Configuring MIME Types for Flutter" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Add required MIME types for Flutter web (on Game site)
$mimeTypes = @(
    @{Extension = ".json"; MimeType = "application/json" },
    @{Extension = ".wasm"; MimeType = "application/wasm" },
    @{Extension = ".js"; MimeType = "application/javascript" },
    @{Extension = ".ttf"; MimeType = "font/ttf" },
    @{Extension = ".otf"; MimeType = "font/otf" },
    @{Extension = ".woff2"; MimeType = "font/woff2" }
)

$gameSitePath = "IIS:\Sites\$GameSiteName"

foreach ($mime in $mimeTypes) {
    try {
        Remove-WebConfigurationProperty -PSPath $gameSitePath `
            -Filter "system.webServer/staticContent" `
            -Name "." `
            -AtElement @{fileExtension = $mime.Extension } `
            -ErrorAction SilentlyContinue
        
        Add-WebConfigurationProperty -PSPath $gameSitePath `
            -Filter "system.webServer/staticContent" `
            -Name "." `
            -Value @{fileExtension = $mime.Extension; mimeType = $mime.MimeType }
        
        Write-Host "  Added MIME type: $($mime.Extension) -> $($mime.MimeType)" -ForegroundColor Green
    }
    catch {
        Write-Host "  MIME type $($mime.Extension) already configured" -ForegroundColor Yellow
    }
}

# =============================================================================
# STEP 9: DEPLOY APPLICATION FILES
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 9: Deploying Application Files" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# ----- GAME SITE FILES -----
Write-Host "`n  [GAME SITE FILES]" -ForegroundColor Magenta

# Deploy ASP.NET Backend
if (Test-Path $SourcePathBackend) {
    Write-Host "  Copying ASP.NET backend to $BackendPath..." -ForegroundColor Yellow
    Copy-Item -Path "$SourcePathBackend\*" -Destination $BackendPath -Recurse -Force
    Write-Host "  Backend deployed!" -ForegroundColor Green
}
else {
    Write-Host "  WARNING: Backend source not found at $SourcePathBackend" -ForegroundColor Red
}

# Deploy Flutter Web Classic Client
if (Test-Path $SourcePathFrontend) {
    Write-Host "  Copying Flutter classic client to $FlutterTargetPath..." -ForegroundColor Yellow
    Get-ChildItem -Path $SourcePathFrontend | Copy-Item -Destination $FlutterTargetPath -Recurse -Force
    Write-Host "  Flutter classic client deployed!" -ForegroundColor Green
}
else {
    Write-Host "  WARNING: Frontend source not found at $SourcePathFrontend" -ForegroundColor Red
    Write-Host "  Run: flutter build web --release --base-href /old/ --dart-define=GOOGLE_CLIENT_ID=YOUR_CLIENT_ID.apps.googleusercontent.com" -ForegroundColor Yellow
}

# ----- MARKETING SITE FILES -----
Write-Host "`n  [MARKETING SITE FILES]" -ForegroundColor Magenta

if (Test-Path $SourcePathMarketing) {
    Write-Host "  Copying marketing website to $MarketingSiteRoot..." -ForegroundColor Yellow
    Copy-Item -Path "$SourcePathMarketing\*" -Destination $MarketingSiteRoot -Recurse -Force
    Write-Host "  Marketing site deployed!" -ForegroundColor Green
}
else {
    Write-Host "  WARNING: Marketing source not found at $SourcePathMarketing" -ForegroundColor Red
}

# =============================================================================
# STEP 10: START THE WEBSITES
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 10: Starting Websites" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

Start-WebAppPool -Name $GameAppPoolName
Start-WebAppPool -Name $MarketingAppPoolName
Start-Website -Name $GameSiteName
Start-Website -Name $MarketingSiteName

Write-Host "  All websites started!" -ForegroundColor Green

# =============================================================================
# STEP 11: CONFIGURE WINDOWS FIREWALL
# =============================================================================
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "STEP 11: Configuring Windows Firewall" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# Add firewall rule for HTTP
$ruleName = "Sectorum Web (HTTP)"
$existingRule = Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue
if (-not $existingRule) {
    New-NetFirewallRule -DisplayName $ruleName `
        -Direction Inbound `
        -Protocol TCP `
        -LocalPort $HttpPort `
        -Action Allow
    Write-Host "  Created firewall rule for port $HttpPort" -ForegroundColor Green
}
else {
    Write-Host "  Firewall rule already exists" -ForegroundColor Yellow
}

# Add firewall rule for HTTPS
if ($EnableHttps) {
    $httpsRuleName = "Sectorum Web (HTTPS)"
    $existingHttpsRule = Get-NetFirewallRule -DisplayName $httpsRuleName -ErrorAction SilentlyContinue
    if (-not $existingHttpsRule) {
        New-NetFirewallRule -DisplayName $httpsRuleName `
            -Direction Inbound `
            -Protocol TCP `
            -LocalPort $HttpsPort `
            -Action Allow
        Write-Host "  Created firewall rule for port $HttpsPort" -ForegroundColor Green
    }
}

# =============================================================================
# SUMMARY
# =============================================================================
Write-Host "`n" -NoNewline
Write-Host "========================================" -ForegroundColor Green
Write-Host "     DEPLOYMENT COMPLETE!" -ForegroundColor Green  
Write-Host "========================================" -ForegroundColor Green

Write-Host "`nSITES CONFIGURED:" -ForegroundColor White
Write-Host "  [GAME]      http://$GameHostName" -ForegroundColor Cyan
Write-Host "              http://$GameHostName/api  (ASP.NET Backend)" -ForegroundColor Gray
Write-Host "  [MARKETING] http://$MarketingHostName" -ForegroundColor Cyan
Write-Host "              http://$MarketingHostNameWww" -ForegroundColor Gray

if ($EnableHttps) {
    Write-Host "`nHTTPS BINDINGS:" -ForegroundColor White
    Write-Host "  https://$GameHostName" -ForegroundColor Cyan
    Write-Host "  https://$MarketingHostName" -ForegroundColor Cyan
    Write-Host "  https://$MarketingHostNameWww" -ForegroundColor Cyan
}

Write-Host "`nPATHS:" -ForegroundColor White
Write-Host "  Game Frontend:    $GameSiteRoot" -ForegroundColor Gray
Write-Host "  Classic Client:   $FlutterTargetPath" -ForegroundColor Gray
Write-Host "  Game Backend:     $BackendPath" -ForegroundColor Gray
Write-Host "  Marketing Site:   $MarketingSiteRoot" -ForegroundColor Gray
Write-Host "  App Config:       $ConfigPath\sectorum.config" -ForegroundColor Gray

Write-Host "`nNEXT STEPS:" -ForegroundColor Yellow
Write-Host "  1. Point DNS A records to this server's IP:" -ForegroundColor Gray
Write-Host "     - $GameHostName" -ForegroundColor Gray
Write-Host "     - $MarketingHostName" -ForegroundColor Gray
Write-Host "     - $MarketingHostNameWww" -ForegroundColor Gray
Write-Host "  2. Edit $ConfigPath\sectorum.config with your database settings" -ForegroundColor Gray
Write-Host "  3. (Recommended) Install SSL certificates for HTTPS" -ForegroundColor Gray
Write-Host ""

# Check deployment status
Write-Host "DEPLOYMENT STATUS:" -ForegroundColor White
if (Test-Path "$BackendPath\Web.config") {
    Write-Host "  [OK] Backend deployed" -ForegroundColor Green
}
else {
    Write-Host "  [!] Backend Web.config not found - deploy Publish folder!" -ForegroundColor Red
}

if (Test-Path "$FlutterTargetPath\index.html") {
    Write-Host "  [OK] Flutter classic client deployed" -ForegroundColor Green
}
else {
    Write-Host "  [!] Flutter /old/index.html not found - build with --base-href /old/!" -ForegroundColor Red
}

if (Test-Path "$MarketingSiteRoot\index.html") {
    Write-Host "  [OK] Marketing site deployed" -ForegroundColor Green
}
else {
    Write-Host "  [!] Marketing index.html not found - deploy website folder!" -ForegroundColor Red
}
