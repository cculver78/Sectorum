param (
    [Parameter(Mandatory = $true)]
    [string]$ConfigPath,

    [Parameter(Mandatory = $true)]
    [string]$SqlInstance,

    [Parameter(Mandatory = $true)]
    [string]$AdminEmail,

    [Parameter(Mandatory = $true)]
    [string]$DatabasePassword
)

if (-not (Test-Path $ConfigPath)) {
    Write-Error "Config file not found: $ConfigPath"
    exit 1
}

try {
    [xml]$xml = Get-Content $ConfigPath
} catch {
    Write-Error "Failed to load XML from $ConfigPath"
    exit 1
}

# Handle both:
# <appSettings>...</appSettings>
# and
# <configuration><appSettings>...</appSettings></configuration>

if ($xml.appSettings) {
    $settings = $xml.appSettings.add
}
elseif ($xml.configuration -and $xml.configuration.appSettings) {
    $settings = $xml.configuration.appSettings.add
}
else {
    Write-Error "appSettings section not found in config"
    exit 1
}

foreach ($node in $settings) {
    switch ($node.key) {
        "DatabaseServer" {
            $node.value = $SqlInstance
        }
        "DatabasePassword" {
            $node.value = $DatabasePassword
        }
        "DefaultFromAddress" {
            $node.value = $AdminEmail
        }
        "ErrorContactEmail" {
            $node.value = $AdminEmail
        }
    }
}

try {
    $xml.Save($ConfigPath)
} catch {
    Write-Error "Failed to save updated config file"
    exit 1
}

Write-Host "sectorum.config updated successfully"
Write-Host "  DatabaseServer = $SqlInstance"
Write-Host "  DefaultFromAddress = $AdminEmail"
Write-Host "  ErrorContactEmail = $AdminEmail"
