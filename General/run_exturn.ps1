# =============================================================================
# SECTORUM EXTURN SCHEDULER
# Run this once daily at midnight via Windows Task Scheduler
# =============================================================================

# Configuration
# Scheduler secret must match SchedulerSecret in c:\SectorumData\sectorum.config.
$configPath = "C:\SectorumData\sectorum.config"
[xml]$sectorumConfig = Get-Content $configPath
$schedulerSecret = ($sectorumConfig.appSettings.add | Where-Object { $_.key -eq "SchedulerSecret" }).value
$headers = @{ "X-Sectorum-Scheduler-Secret" = $schedulerSecret }
$serverUrl = "https://game.sectorum.net/api/server/Command/runexturns/full"
$logDir = "C:\SectorumData\ExturnLogs"
# Daily Log File - changes every day
$dateStr = Get-Date -Format 'yyyy-MM-dd'
$dailyLogFile = Join-Path $logDir "exturn_log_$dateStr.txt"

# Cumulative Log File - keeps the last run(s)
$cumulativeLogFile = Join-Path $logDir "scheduled_task_log.txt"

# Buffer for this session's logs (to prepend later)
$sessionLogBuffer = New-Object System.Collections.Generic.List[string]

# Ensure log directory exists
if (-not (Test-Path $logDir)) {
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null
}

function Write-Log {
    param([string]$Message)
    $timestamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
    $logEntry = "[$timestamp] $Message"
    
    # Write to daily log (append as normal)
    Add-Content -Path $dailyLogFile -Value $logEntry
    
    # Add to internal buffer for cumulative log
    $sessionLogBuffer.Add($logEntry)
    
    Write-Host $logEntry
}

# Cleanup old daily logs (keep last 30 days)
Get-ChildItem -Path $logDir -Filter "exturn_log_*.txt" | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-30) } | Remove-Item

Write-Log "=========================================="
Write-Log "EXTURN SCHEDULED TASK STARTED"
Write-Log "=========================================="

# Retry configuration
$maxRetries = 3
$retryDelaySeconds = 30
$attempt = 0
$success = $false

while ($attempt -lt $maxRetries -and -not $success) {
    $attempt++
    
    if ($attempt -gt 1) {
        Write-Log "Retry attempt $attempt of $maxRetries..."
        Start-Sleep -Seconds $retryDelaySeconds
    }

    try {
        # CRITICAL: Force TLS 1.2 - Windows Scheduled Tasks often default to older TLS versions
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        if ($attempt -eq 1) { Write-Log "TLS 1.2 enabled" }
        
        Write-Log "Calling: $serverUrl"
        
        $response = Invoke-WebRequest -Uri $serverUrl -Method Get -Headers $headers -UseBasicParsing -TimeoutSec 600
        
        Write-Log "HTTP Status: $($response.StatusCode)"
        
        # Response may be "1" (with JSON quotes) or just 1
        $content = $response.Content.Trim().Trim('"')
        
        if ($response.StatusCode -eq 200 -and $content -eq "1") {
            Write-Log "Response: $content"
            Write-Log "SUCCESS - Exturn completed successfully"
            $success = $true
        }
        elseif ($content -eq "0") {
            Write-Log "WARNING - Server returned '0'. This likely means the server is not fully initialized yet (common after app pool recycle)."
            Write-Log "Raw Response: $($response.Content)"
        }
        else {
            Write-Log "WARNING - Unexpected response: $($response.Content)"
        }
    }
    catch {
        Write-Log "ERROR (Attempt $attempt): $($_.Exception.Message)"
        Write-Log "Exception Type: $($_.Exception.GetType().FullName)"
        if ($_.Exception.InnerException) {
            Write-Log "Inner Exception: $($_.Exception.InnerException.Message)"
        }
    }
}

if (-not $success) {
    Write-Log "FATAL - Failed to run exturn after $maxRetries attempts."
}

Write-Log "=========================================="
Write-Log "EXTURN SCHEDULED TASK ENDED"
Write-Log ""

# Post-processing: Prepend buffer to cumulative log
try {
    $existingContent = @()
    if (Test-Path $cumulativeLogFile) {
        $existingContent = Get-Content $cumulativeLogFile
    }

    # Combine new logs (buffered) + existing logs
    $newContent = $sessionLogBuffer + $existingContent

    # Trim if too large (keep top 500 lines)
    if ($newContent.Count -gt 500) {
        $newContent = $newContent[0..499]
    }

    Set-Content -Path $cumulativeLogFile -Value $newContent
}
catch {
    Write-Host "Error updating cumulative log: $_"
}

# =============================================================================
# WINDOWS TASK SCHEDULER SETUP INSTRUCTIONS
# =============================================================================
#
# 1. Open Task Scheduler (taskschd.msc)
# 2. Click "Create Task" in the right panel
# 3. General tab:
#    - Name: "Sectorum Exturn (Daily)"
#    - Run whether user is logged on or not
#    - Run with highest privileges
#
# 4. Triggers tab:
#    Click "New" and set:
#    - Begin the task: On a schedule
#    - Daily, recur every 1 day
#    - Start time: 12:00:00 AM (midnight)
#
# 5. Actions tab:
#    Click "New" and set:
#    - Action: Start a program
#    - Program: powershell.exe
#    - Arguments: -ExecutionPolicy Bypass -File "C:\Path\To\run_exturn.ps1"
#
# 6. Settings tab:
#    - Allow task to be run on demand
#    - Stop task if it runs longer than 1 hour
#    - If the task is already running: Do not start a new instance
#
# 7. Click OK and enter credentials when prompted
#
# =============================================================================
# OPTIONAL: Run exturn warning 5 minutes before midnight
# =============================================================================
#
# You can also create a second task for the "exturn warning" that runs at 11:55 PM:
# $warningUrl = "https://game.sectorum.net/api/server/Command/runexturnswarning/full"
# Invoke-WebRequest -Uri $warningUrl -Method Get -Headers $headers -UseBasicParsing -TimeoutSec 30
#
# =============================================================================
