# Once: connects your own domain with this laptop. The domain has to be on Cloudflare already.
#   powershell -ExecutionPolicy Bypass -File tools\setup-tunnel.ps1 -Address play.example.com
# The first step opens the browser, where you sign in to Cloudflare and choose the domain.
param([Parameter(Mandatory)][string]$Address, [string]$Name = 'thoth-maat', [int]$Port = 8080)
$ErrorActionPreference = 'Stop'
$home2 = Join-Path $env:USERPROFILE '.cloudflared'

function Invoke-Cloudflared { & cloudflared @args; if ($LASTEXITCODE -ne 0) { throw "cloudflared $($args -join ' ') failed" } }

if (-not (Test-Path (Join-Path $home2 'cert.pem'))) { Invoke-Cloudflared tunnel login }
$found = (& cloudflared tunnel list --name $Name --output json | Out-String | ConvertFrom-Json) | Select-Object -First 1
if (-not $found) {
    Invoke-Cloudflared tunnel create $Name
    $found = (& cloudflared tunnel list --name $Name --output json | Out-String | ConvertFrom-Json) | Select-Object -First 1
}
$key = Join-Path $home2 "$($found.id).json"
if (-not (Test-Path $key)) { throw "The key of the tunnel is missing: $key. It was made on another computer. Choose another -Name." }
# Without --overwrite-dns: an address that is in use already stays as it is, and this stops with an error.
Invoke-Cloudflared tunnel route dns $found.id $Address

$text = @"
tunnel: $($found.id)
credentials-file: $key
ingress:
  - hostname: $Address
    service: http://127.0.0.1:$Port
  - service: http_status:404
"@
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'tunnel.yml'), $text)
Write-Host "Ready. Start everything with:  START-GAME.cmd   and open https://$Address" -ForegroundColor Green
