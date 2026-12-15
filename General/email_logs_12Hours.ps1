###### Make the connection to SQL and pulls the error logs ONLY for the day the script is run (errordate matches today)
###### Display errors and also save as CSV
###### The script then checks if the file exists and is not empty
###### If the file exists and is not empty, it sends an email
###### If the file does not exist, it outputs a message and does not attempt to send the email.


# Replace "file.txt" with actual file path
$attachment = "ErrorLog.csv"  # C:\path\to\your\file.txt


$emailTo = @()


# Email subject
$subject = "Sectorum Game Log Errors"


# Email body
$body = "There were errors during last run, please check attachment for details"


# SQL Server connection details
$configPath = "C:\SectorumData\sectorum.config"
[xml]$serverConfig = Get-Content $configPath
$settings = @{}
foreach ($setting in $serverConfig.appSettings.add) { $settings[$setting.key] = $setting.value }
$emailTo = @($settings["ErrorContactEmail"])
$server = $settings["DatabaseServer"]
$database = $settings["DatabaseName"]
$table = "dbo.ErrorLog"
$user = $settings["DatabaseUser"]
$password = $settings["DatabasePassword"]





###### DO NOT CHANGE ANYTHING BELOW THIS LINE #######






#### SQL CONNECTION SECTION ####
Write-Host "Connecting to SQL"
# Create a connection string
$connectionString = "Server=$server;Database=$database;User Id=$user;Password=$password;"

# Create a SQL connection
$connection = New-Object System.Data.SqlClient.SqlConnection
$connection.ConnectionString = $connectionString

# Open the SQL connection
$connection.Open()

# Get the current date
$currentDate = Get-Date -Format "yyyy-MM-dd"

# Create a SQL command to retrieve entries from the last 12 hours
$command = $connection.CreateCommand()
$command.CommandText = "SELECT * FROM $table WHERE [ErrorDate] >= DATEADD(hour, -12, GETDATE())"

# Execute the SQL command
$result = $command.ExecuteReader()

# Load the result into a DataTable
$table = New-Object System.Data.DataTable
$table.Load($result)

# Close the SQL connection
$connection.Close()

# Display the result
$table | Format-Table -AutoSize

#### EMAIL CONNECTION SECTION ####
if ($table.Rows.Count -gt 0) {
    try {
        # Export the result to a CSV file
        $table | Export-Csv -Path $attachment -NoTypeInformation

        #SMTP server information
        $smtpServer = $settings["SmtpServer"]
        $smtpPort = [int]$settings["SmtpPort"]

        #Email credentials
        $emailFrom = $settings["SmtpFromEmail"]
        $smtpPassword = ConvertTo-SecureString $settings["SmtpPassword"] -AsPlainText -Force
        $credential = New-Object System.Management.Automation.PSCredential($settings["SmtpUsername"], $smtpPassword)

        # Get the contents of the CSV file
        $csvContent = Get-Content $attachment | Out-String

        # Append the CSV content to the email body
        $body += "`n`nCSV Content:`n$csvContent"

        #Sending email
        Write-Host "Sending email."
        Send-MailMessage -SmtpServer $smtpServer -Port $smtpPort -UseSsl -Credential $credential -From $emailFrom -To $emailTo -Subject $subject -Body $body -Attachments $attachment
    }
    finally {
        # Ensure the attachment file is always cleaned up
        if (Test-Path $attachment) {
            Remove-Item $attachment -Force -ErrorAction SilentlyContinue
        }
    }
} else {
    Write-Host "The ErrorLog table contains no errors for the last 12 hours, so no email was sent."
    if (Test-Path $attachment) {
        Remove-Item $attachment -Force -ErrorAction SilentlyContinue
    }
}
