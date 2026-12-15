# =============================================================================
# SECTORUM AI GALAXY DIRECTOR SCHEDULER
# Run every 4 hours at 04:00, 08:00, 12:00, 16:00, 20:00 via Windows Task Scheduler
# (Note: Midnight 00:00 is reserved for Exturn world simulation only)
# =============================================================================

# Configuration
# Scheduler secret must match SchedulerSecret in c:\SectorumData\sectorum.config.
$configPath = "C:\SectorumData\sectorum.config"
[xml]$sectorumConfig = Get-Content $configPath
$schedulerSecret = ($sectorumConfig.appSettings.add | Where-Object { $_.key -eq "SchedulerSecret" }).value
# Windows Task Scheduler and the existing Exturn job use the host's local
# operational clock. Send that wall-clock value to the server unchanged.
$schedulerLocalTime = Get-Date -Format "yyyy-MM-ddTHH:mm:ss"
$headers = @{
    "X-Sectorum-Scheduler-Secret" = $schedulerSecret
    "X-Sectorum-Scheduler-Local-Time" = $schedulerLocalTime
}
$serverUrl = "https://game.sectorum.net/api/server/Command/rungalaxydirector/_"
$logDir = "C:\SectorumData\DirectorLogs"

# Daily Log File
$dateStr = Get-Date -Format 'yyyy-MM-dd'
$dailyLogFile = Join-Path $logDir "director_log_$dateStr.txt"

# Cumulative Log File
$cumulativeLogFile = Join-Path $logDir "scheduled_task_log.txt"

# Buffer for this session's logs
$sessionLogBuffer = New-Object System.Collections.Generic.List[string]

# Ensure log directory exists
if (-not (Test-Path $logDir)) {
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null
}

function Write-Log {
    param([string]$Message)
    $timestamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
    $logEntry = "[$timestamp] $Message"
    
    Add-Content -Path $dailyLogFile -Value $logEntry
    $sessionLogBuffer.Add($logEntry)
    Write-Host $logEntry
}

# Cleanup old daily logs (keep last 30 days)
Get-ChildItem -Path $logDir -Filter "director_log_*.txt" | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-30) } | Remove-Item

Write-Log "=========================================="
Write-Log "GALAXY DIRECTOR SCHEDULED TASK STARTED"
Write-Log "=========================================="

# Retry configuration
$maxRetries = 2
$retryDelaySeconds = 20
$requestTimeoutSeconds = 300
$attempt = 0
$success = $false
$lastSuccessfulGalaxyCount = 0
$lastUnsuccessfulGalaxyCount = 0

while ($attempt -lt $maxRetries -and -not $success) {
    $attempt++
    
    if ($attempt -gt 1) {
        Write-Log "Retry attempt $attempt of $maxRetries..."
        Start-Sleep -Seconds $retryDelaySeconds
    }

    try {
        # CRITICAL: Force TLS 1.2
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        if ($attempt -eq 1) { Write-Log "TLS 1.2 enabled" }
        
        Write-Log "Calling: $serverUrl"
        
        $response = Invoke-WebRequest -Uri $serverUrl -Method Get -Headers $headers -UseBasicParsing -TimeoutSec $requestTimeoutSeconds
        
        Write-Log "HTTP Status: $($response.StatusCode)"
        $content = $response.Content.Trim()
        
        if ($response.StatusCode -eq 200) {
            try {
                $resultJson = $content
                $parsedResult = ConvertFrom-Json -InputObject $resultJson -ErrorAction Stop
                if ($parsedResult -is [string]) {
                    # ASP.NET serializes this command's JSON string as a JSON string value.
                    # Decode that wrapper so cycle results are inspected as objects.
                    $resultJson = $parsedResult
                    $parsedResult = ConvertFrom-Json -InputObject $resultJson -ErrorAction Stop
                }

                if ($resultJson.Trim() -eq "[]") {
                    $results = @()
                }
                elseif ($null -eq $parsedResult) {
                    throw "Director response did not contain a result object or array."
                }
                else {
                    $results = @($parsedResult)
                }

                $failedResults = @()
                $successfulResults = @()
                foreach ($result in $results) {
                    if ($null -eq $result -or $result -isnot [pscustomobject]) {
                        $failedResults += "Malformed cycle result"
                        continue
                    }

                    $successProperty = $result.PSObject.Properties["Success"]
                    $statusProperty = $result.PSObject.Properties["Status"]
                    if (($null -eq $successProperty -and $null -eq $statusProperty) -or
                        ($null -ne $successProperty -and $successProperty.Value -eq $false) -or
                        ($null -ne $statusProperty -and $statusProperty.Value -in @("Rejected", "Failed", "Disabled"))) {
                        $failedResults += $result
                    }
                    else {
                        $successfulResults += $result
                    }
                }

                $lastSuccessfulGalaxyCount = $successfulResults.Count
                $lastUnsuccessfulGalaxyCount = $failedResults.Count

                if ($failedResults.Count -eq 0) {
                    Write-Log "Director Result: $resultJson"
                    Write-Log "SUCCESS - Galaxy Director cycle completed or was safely skipped"
                    $success = $true
                }
                else {
                    Write-Log "PARTIAL - $($successfulResults.Count) galaxy cycle(s) completed or were safely skipped; $($failedResults.Count) rejected or failed. Results: $resultJson"
                    foreach ($failedResult in $failedResults) {
                        $galaxyIdProperty = $failedResult.PSObject.Properties["GalaxyId"]
                        $galaxyLabel = if ($null -ne $galaxyIdProperty) { "galaxy $($galaxyIdProperty.Value)" } else { "an unknown galaxy" }
                        $statusProperty = $failedResult.PSObject.Properties["Status"]
                        $statusLabel = if ($null -ne $statusProperty) { $statusProperty.Value } else { "unknown status" }
                        $messageProperty = $failedResult.PSObject.Properties["Message"]
                        $failureMessage = if ($null -ne $messageProperty) { $messageProperty.Value } else { "no result message" }
                        Write-Log "Cycle issue for $galaxyLabel ($statusLabel): $failureMessage"
                        $warningsProperty = $failedResult.PSObject.Properties["ValidationWarnings"]
                        if ($null -ne $warningsProperty -and $null -ne $warningsProperty.Value) {
                            foreach ($warning in $warningsProperty.Value) {
                                Write-Log "  $warning"
                            }
                        }
                    }
                }
            }
            catch {
                Write-Log "FAILED - Server returned an invalid Director result: $content"
            }
        }
        else {
            Write-Log "WARNING - Unexpected HTTP response: $($response.StatusCode)"
        }
    }
    catch {
        Write-Log "ERROR (Attempt $attempt): $($_.Exception.Message)"
        if ($_.Exception.InnerException) {
            Write-Log "Inner Exception: $($_.Exception.InnerException.Message)"
        }
    }
}

if (-not $success) {
    if ($lastSuccessfulGalaxyCount -gt 0) {
        Write-Log "PARTIAL - Galaxy Director exhausted $maxRetries attempts with $lastSuccessfulGalaxyCount cycle(s) completed or safely skipped and $lastUnsuccessfulGalaxyCount rejected or failed."
    }
    else {
        Write-Log "FAILED - Galaxy Director failed after $maxRetries attempts"
    }
}

Write-Log "=========================================="
Write-Log "GALAXY DIRECTOR SCHEDULED TASK COMPLETED"
Write-Log "=========================================="

# Prepend session logs to cumulative log file
try {
    $existingLogs = ""
    if (Test-Path $cumulativeLogFile) {
        $existingLogs = Get-Content -Path $cumulativeLogFile -Raw
    }
    $newSessionContent = ($sessionLogBuffer -join "`r`n") + "`r`n`r`n"
    Set-Content -Path $cumulativeLogFile -Value ($newSessionContent + $existingLogs)
}
catch {
    Write-Host "Warning: Could not update cumulative log: $($_.Exception.Message)"
}

if (-not $success) {
    exit 1
}

# =============================================================================
# WINDOWS TASK SCHEDULER SETUP INSTRUCTIONS
# =============================================================================
#
# 1. Open Task Scheduler (taskschd.msc)
# 2. Click "Create Task" in the right panel
# 3. General tab:
#    - Name: "Sectorum Galaxy Director"
#    - Run whether user is logged on or not
#    - Run with highest privileges
#
# 4. Triggers tab:
#    Click "New" and set:
#    - Begin the task: On a schedule
#    - Daily, recur every 1 day
#    - Start time: 04:00:00 AM in the Windows host's local time zone
#    - Repeat task every: 4 hours
#    - For a duration of: 17 hours (covers 04:00, 08:00, 12:00, 16:00, 20:00)
#    - Stops before 00:00:00 AM (midnight is reserved for Exturn)
#
# 5. Actions tab:
#    - Action: Start a program
#    - Program/script: powershell.exe
#    - Add arguments: -ExecutionPolicy Bypass -File "C:\deploy\General\run_galaxy_director.ps1"
#
