# SQL Server connection details
$configPath = "C:\SectorumData\sectorum.config"
[xml]$serverConfig = Get-Content $configPath
$settings = @{}
foreach ($setting in $serverConfig.appSettings.add) { $settings[$setting.key] = $setting.value }
$server = $settings["DatabaseServer"]
$database = $settings["DatabaseName"]
$sqlTable = "dbo.ErrorLog"
$user = $settings["DatabaseUser"]
$password = $settings["DatabasePassword"]


#### SQL CONNECTION SECTION ####
Write-Host "Connecting to SQL"

# Create connection string
$connectionString = "Server=$server;Database=$database;User Id=$user;Password=$password;"

# Create SQL connection
$connection = New-Object System.Data.SqlClient.SqlConnection
$connection.ConnectionString = $connectionString

try {
    # Open SQL connection
    $connection.Open()

    # Create SQL command
    $command = $connection.CreateCommand()

    # Pull errors from the last 10 minutes
    $command.CommandText = @"
SELECT *
FROM $sqlTable
WHERE ErrorDate >= DATEADD(MINUTE, -10, GETDATE())
ORDER BY ErrorDate DESC
"@

    # Execute query
    $result = $command.ExecuteReader()

    # Load results into DataTable
    $data = New-Object System.Data.DataTable
    $data.Load($result)

    # Display results
    if ($data.Rows.Count -gt 0) {
        Write-Host ""
        Write-Host "Errors from the last 10 minutes:"
        Write-Host ""

        $data | Format-Table -AutoSize
    }
    else {
        Write-Host "No errors found in the last 10 minutes."
    }
}
catch {
    Write-Host "SQL Error: $($_.Exception.Message)"
}
finally {
    # Close SQL connection
    if ($connection.State -eq "Open") {
        $connection.Close()
    }
}
