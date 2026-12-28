# START-GAME.cmd runs this. It starts the website with the game, connects it to the internet when tools\tunnel.yml is there
# (from setup-tunnel.ps1) or tools\tunnel.token and tools\tunnel.address (a tunnel made on Cloudflare's website),
# opens the browser, keeps the laptop awake, and starts the server again if it stops by accident.
#   -NoBrowser  do not open the browser
#   -HomeOnly   this laptop only: no Wi-Fi, no internet
#   -PublicLink a temporary internet address from Cloudflare, without a domain. It is a new one at each start.
param([switch]$NoBrowser, [switch]$HomeOnly, [switch]$PublicLink, [int]$Port = 8080)
$site = Split-Path $PSScriptRoot
$here = "http://localhost:$Port"
$notes = Join-Path $PSScriptRoot 'running.json'
$config = Join-Path $PSScriptRoot 'tunnel.yml'

function Stop-WithMessage([string]$text) { Write-Host "`n$text" -ForegroundColor Yellow; exit 1 }
function Test-Site([string]$address) {
    try { return (Invoke-RestMethod "$address/api/health" -TimeoutSec 4).ok -eq $true } catch { return $false }
}

if (Test-Site $here) {
    Write-Host "The game is running already: $here" -ForegroundColor Green
    if (-not $NoBrowser) { Start-Process $here }
    Start-Sleep 3
    exit 0
}
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { Stop-WithMessage 'Node.js is missing. Install version 24 or newer from https://nodejs.org and try again.' }
if ([int]((& node --version) -replace '^v(\d+).*', '$1') -lt 24) { Stop-WithMessage 'Node.js is too old. Install version 24 or newer from https://nodejs.org and try again.' }
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) { Stop-WithMessage "Another program uses port $Port. Close it and try again." }

$token = Join-Path $PSScriptRoot 'tunnel.token'
$tunnel = -not $HomeOnly -and ((Test-Path $token) -or (Test-Path $config))
$quick = $PublicLink -and -not $HomeOnly -and -not $tunnel
$log = Join-Path $PSScriptRoot 'tunnel.log'
$wifi = -not $HomeOnly -and -not $tunnel
$env:PORT = $Port
$env:HOST = if ($wifi) { '0.0.0.0' } else { '127.0.0.1' }
# Everybody in one hall shares one address.
$env:LIMIT_REGISTRATIONS = 300
$env:LIMIT_LOGINS = 300

# 0x80000001: Windows does not go to sleep while this window is open. The screen may still switch off.
Add-Type -Namespace Win -Name Power -MemberDefinition '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);'
[void][Win.Power]::SetThreadExecutionState([uint32]'0x80000001')

$server = $null; $cloud = $null
# STOP-GAME.cmd reads these. The start time tells our programs from later ones with the same number.
function Save-Notes {
    $all = @((Get-Process -Id $PID), $server, $cloud) | Where-Object { $_ -and -not $_.HasExited } |
        ForEach-Object { @{ id = $_.Id; started = $_.StartTime.ToFileTimeUtc().ToString() } }
    ConvertTo-Json @($all) | Out-File $notes -Encoding ascii
}
function Start-Server { Start-Process node -ArgumentList "`"$(Join-Path $site 'server\index.js')`"" -NoNewWindow -PassThru }
function Start-Cloud {
    $what = if ($quick) { 'tunnel', '--url', "http://127.0.0.1:$Port" } elseif (Test-Path $token) { 'tunnel', 'run', '--token-file', "`"$token`"" }
        else { 'tunnel', '--config', "`"$config`"", 'run' }
    Start-Process cloudflared -ArgumentList $what -NoNewWindow -PassThru -RedirectStandardError $log
}
function Show-Link {
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep 1
        $link = [regex]::Match([string](Get-Content $log -Raw -ErrorAction SilentlyContinue), 'https://[a-z0-9]+(-[a-z0-9]+)+\.trycloudflare\.com').Value
        if ($link) { Write-Host "  For everybody:      $link" -ForegroundColor Cyan; return }
    }
    Write-Host '  Cloudflare gave no internet address. Look at Website\tools\tunnel.log.' -ForegroundColor Yellow
}

try {
    $server = Start-Server
    Save-Notes
    for ($i = 0; $i -lt 40 -and -not (Test-Site $here); $i++) { Start-Sleep -Milliseconds 500 }
    if (-not (Test-Site $here)) { Stop-WithMessage 'The server did not start. The lines above say why.' }

    $builds = Invoke-RestMethod "$here/api/build"
    if (-not $builds.desktop.ready) { Write-Host 'The game for computers is missing in Builds\Web\desktop.' -ForegroundColor Yellow }
    if (-not $builds.phone.ready) { Write-Host 'The game for phones is missing in Builds\Web\phone.' -ForegroundColor Yellow }

    Write-Host "`nThe game is ready." -ForegroundColor Green
    Write-Host "  On this laptop:     $here" -ForegroundColor Cyan
    if ($wifi) {
        Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.PrefixOrigin -eq 'Dhcp' } |
            ForEach-Object { Write-Host "  In the same Wi-Fi:  http://$($_.IPAddress):$Port" -ForegroundColor Cyan }
    }
    if ($tunnel) {
        $public = 'https://' + $(if (Test-Path $token) { (Get-Content (Join-Path $PSScriptRoot 'tunnel.address') -TotalCount 1).Trim() }
            else { [regex]::Match([IO.File]::ReadAllText($config), 'hostname:\s*(\S+)').Groups[1].Value })
        $cloud = Start-Cloud
        Save-Notes
        for ($i = 0; $i -lt 15 -and -not (Test-Site $public); $i++) { Start-Sleep 2 }
        if (Test-Site $public) { Write-Host "  For everybody:      $public" -ForegroundColor Cyan }
        else { Write-Host "  $public does not answer yet. Look at the internet connection, and at Website\tools\tunnel.log." -ForegroundColor Yellow }
    }
    if ($quick) { $cloud = Start-Cloud; Save-Notes; Show-Link }
    Write-Host "`nLeave this window open. To stop, double-click STOP-GAME.cmd.`n"
    if (-not $NoBrowser) { Start-Process $here }

    while ($true) {
        Start-Sleep 2
        if ($server.HasExited) {
            Write-Host 'The server stopped by accident. It starts again.' -ForegroundColor Yellow
            $server = Start-Server
            Save-Notes
        }
        if ($cloud -and $cloud.HasExited) {
            Write-Host 'The connection to the internet stopped. It starts again.' -ForegroundColor Yellow
            Start-Sleep 3
            $cloud = Start-Cloud
            Save-Notes
            if ($quick) { Show-Link }
        }
    }
}
finally {
    foreach ($one in $cloud, $server) { if ($one -and -not $one.HasExited) { Stop-Process -Id $one.Id -Force -ErrorAction SilentlyContinue } }
    Remove-Item $notes -ErrorAction SilentlyContinue
    [void][Win.Power]::SetThreadExecutionState([uint32]'0x80000000')
}
