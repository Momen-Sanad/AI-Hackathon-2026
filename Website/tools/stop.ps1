# STOP-GAME.cmd runs this. It ends exactly the programs that START-GAME.cmd started, and no others.
# Nothing is lost: each save is on the disk before the player sees "saved".
$notes = Join-Path $PSScriptRoot 'running.json'
if (-not (Test-Path $notes)) { Write-Host 'The game is not running.' -ForegroundColor Green; exit 0 }

$stopped = 0
# The first one watches over the others and would start them again, so it goes first.
foreach ($one in (Get-Content $notes -Raw | ConvertFrom-Json)) {
    $process = Get-Process -Id $one.id -ErrorAction SilentlyContinue
    if (-not $process -or $process.StartTime.ToFileTimeUtc().ToString() -ne $one.started) { continue }
    Stop-Process -Id $one.id -Force
    [void]$process.WaitForExit(5000)
    $stopped++
}
Remove-Item $notes
Write-Host "Stopped. $stopped programs were ended and their memory is free. All stories are saved." -ForegroundColor Green
