# =============================================================================
# SECTORUM TURN TICK SCHEDULER
# Run this every 30 minutes via Windows Task Scheduler
# =============================================================================

# Scheduler secret must match SchedulerSecret in c:\SectorumData\sectorum.config.
$configPath = "C:\SectorumData\sectorum.config"
[xml]$sectorumConfig = Get-Content $configPath
$schedulerSecret = ($sectorumConfig.appSettings.add | Where-Object { $_.key -eq "SchedulerSecret" }).value
$headers = @{ "X-Sectorum-Scheduler-Secret" = $schedulerSecret }
$serverUrl = "https://game.sectorum.net/api/server/Command/runturntick/_"

try {
    $response = Invoke-WebRequest -Uri $serverUrl -Method Get -Headers $headers -UseBasicParsing -TimeoutSec 30
    
    if ($response.StatusCode -eq 200 -and $response.Content -eq "1") {
        Write-Host "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') - Turn tick completed successfully"
    }
    else {
        Write-Host "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') - Turn tick returned: $($response.Content)"
    }
    
    # Calculate next run time (current time + 30 minutes)
    $nextRunTime = (Get-Date).AddMinutes(30)
    $nextRunTimeStr = $nextRunTime.ToString("yyyy-MM-dd HH:mm:ss")
    $flagFile = "C:\SectorumData\next_tick.txt"
    
    try {
        if (!(Test-Path "C:\SectorumData")) {
             New-Item -ItemType Directory -Force -Path "C:\SectorumData"
        }
        Set-Content -Path $flagFile -Value $nextRunTimeStr
        Write-Host "Next tick time ($nextRunTimeStr) written to $flagFile"
    }
    catch {
            Write-Host "ERROR writing to $flagFile : $($_.Exception.Message)"
    }
}
catch {
    Write-Host "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') - ERROR: $($_.Exception.Message)"
}

# =============================================================================
# WINDOWS TASK SCHEDULER SETUP INSTRUCTIONS
# =============================================================================
#
# 1. Open Task Scheduler (taskschd.msc)
# 2. Click "Create Task" in the right panel
# 3. General tab:
#    - Name: "Sectorum Turn Tick"
#    - Run whether user is logged on or not
#    - Run with highest privileges
#
# 4. Triggers tab:
#    Click "New" and set:
#    - Begin the task: On a schedule
#    - Daily, recur every 1 day
#    - Start time: 12:00:00 AM
#    - Repeat task every: 30 minutes
#    - For a duration of: 1 day
#
# 5. Actions tab:
#    Click "New" and set:
#    - Action: Start a program
#    - Program: powershell.exe
#    - Arguments: -ExecutionPolicy Bypass -File "C:\Path\To\run_turn_tick.ps1"
#
# 6. Settings tab:
#    - Allow task to be run on demand
#    - Stop task if it runs longer than 1 hour
#    - If the task is already running: Do not start a new instance
#
# 7. Click OK and enter credentials when prompted
#
# =============================================================================
