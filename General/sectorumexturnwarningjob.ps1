$client = new-object System.Net.WebClient
[xml]$sectorumConfig = Get-Content "C:\SectorumData\sectorum.config"
$schedulerSecret = ($sectorumConfig.appSettings.add | Where-Object { $_.key -eq "SchedulerSecret" }).value
$client.Headers.Add("X-Sectorum-Scheduler-Secret", $schedulerSecret)
$client.DownloadString("https://localhost:44379/api/server/Command/runexturnswarning/full")
