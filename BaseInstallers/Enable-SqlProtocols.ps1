# Enable SQL Server network protocols for SQLEXPRESS

$instanceName = "SQLEXPRESS"
$baseNamespace = "root\Microsoft\SqlServer"
$cmNamespace = $null

Get-WmiObject -Namespace $baseNamespace -Class __NAMESPACE | ForEach-Object {
    if ($_.Name -like "ComputerManagement*") {
        $cmNamespace = "$baseNamespace\$($_.Name)"
    }
}

if (-not $cmNamespace) {
    Write-Error "SQL Server WMI namespace not found"
    exit 1
}

Write-Host "Using WMI namespace $cmNamespace"

$protocols = Get-WmiObject -Namespace $cmNamespace -Class ServerNetworkProtocol |
    Where-Object { $_.InstanceName -eq $instanceName }

foreach ($proto in $protocols) {
    Write-Host "Protocol $($proto.ProtocolName) ($($proto.ProtocolDisplayName)) Enabled=$($proto.IsEnabled)"

    if ($proto.ProtocolName -in @("Tcp", "Sm", "Np")) {
        if (-not $proto.IsEnabled) {
            Write-Host "Enabling $($proto.ProtocolDisplayName)..."
            $proto.SetEnable()
        }
    }
}

# Restart SQL Server service
$sqlService = "MSSQL`$$instanceName"
Write-Host "Restarting $sqlService"
Restart-Service -Name $sqlService -Force

# Start SQL Browser (optional but recommended)
$browser = Get-Service SQLBrowser -ErrorAction SilentlyContinue
if ($browser -and $browser.Status -ne "Running") {
    Write-Host "Starting SQL Browser"
    Start-Service SQLBrowser
}

Write-Host "SQL Server protocols enabled successfully"
