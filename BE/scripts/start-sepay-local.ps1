param([switch]$StatusOnly, [switch]$Stop)
$ErrorActionPreference = 'Stop'
$sepayRoot = Split-Path $PSScriptRoot -Parent
$sepayRuntime = Join-Path $env:LOCALAPPDATA 'SportCenterSePay'
$sepayStatePath = Join-Path $sepayRuntime 'processes.json'
$sepayState = if (Test-Path -LiteralPath $sepayStatePath) {
    Get-Content -Raw -LiteralPath $sepayStatePath | ConvertFrom-Json
} else { [pscustomobject]@{ ApiPid = 0; ProxyPid = 0; TunnelPid = 0 } }

function Test-SePayProcess([int]$ProcessId, [string]$Marker) {
    if ($ProcessId -le 0) { return $false }
    $sepayProcess = Get-CimInstance Win32_Process -Filter "ProcessId = $ProcessId"
    return $null -ne $sepayProcess -and $sepayProcess.CommandLine.Contains($Marker)
}

if ($Stop) {
    foreach ($managed in @(@{Id=$sepayState.TunnelPid; Marker='127.0.0.1:5190'}, @{Id=$sepayState.ProxyPid; Marker='webhook_proxy.py'})) {
        if (Test-SePayProcess $managed.Id $managed.Marker) { Stop-Process -Id $managed.Id }
    }
    Write-Output 'Managed tunnel and proxy stopped. BE was left running.'
    return
}

$existingProxy = Get-NetTCPConnection -State Listen -LocalPort 5190 -ErrorAction SilentlyContinue
if ($existingProxy -and ($existingProxy.OwningProcess -notcontains $sepayState.ProxyPid -or -not (Test-SePayProcess $sepayState.ProxyPid 'webhook_proxy.py'))) {
    throw 'Port 5190 belongs to an unmanaged service. Refusing to expose it. Close that service first.'
}

if (-not $StatusOnly) {
    foreach ($sepayDependency in @('cloudflared.exe', 'webhook_proxy.py')) {
        if (-not (Test-Path -LiteralPath (Join-Path $sepayRuntime $sepayDependency))) {
            throw "Missing local setup file: $sepayDependency. Restore the local SePay setup first."
        }
    }
    if (-not (Get-NetTCPConnection -State Listen -LocalPort 5184 -ErrorAction SilentlyContinue)) {
        $sepayApi = Start-Process dotnet -ArgumentList @('run', '--no-build', '--project',
            'src/SportsCenterManagement.Api', '--launch-profile', 'http', '--',
            '--HttpsRedirection:Enabled=false', '--Logging:LogLevel:Default=Warning') `
            -WorkingDirectory $sepayRoot -WindowStyle Hidden -PassThru `
            -RedirectStandardOutput (Join-Path $sepayRuntime 'api.log') `
            -RedirectStandardError (Join-Path $sepayRuntime 'api.error.log')
        $sepayState.ApiPid = $sepayApi.Id
    }
    if (-not (Get-NetTCPConnection -State Listen -LocalPort 5190 -ErrorAction SilentlyContinue)) {
        $sepayProxyPath = Join-Path $sepayRuntime 'webhook_proxy.py'
        $sepayProxy = Start-Process python -ArgumentList @('"' + $sepayProxyPath + '"') `
            -WindowStyle Hidden -PassThru
        $sepayState.ProxyPid = $sepayProxy.Id
    }
    if (-not (Test-SePayProcess $sepayState.TunnelPid '127.0.0.1:5190')) {
        $sepayTunnel = Start-Process (Join-Path $sepayRuntime 'cloudflared.exe') `
            -ArgumentList @('tunnel', '--url', 'http://127.0.0.1:5190', '--no-autoupdate') `
            -WindowStyle Hidden -PassThru `
            -RedirectStandardOutput (Join-Path $sepayRuntime 'tunnel.log') `
            -RedirectStandardError (Join-Path $sepayRuntime 'tunnel.error.log')
        $sepayState.TunnelPid = $sepayTunnel.Id
    }
    $sepayState | ConvertTo-Json | Set-Content -LiteralPath $sepayStatePath
}

$sepayDeadline = [DateTime]::UtcNow.AddSeconds(30)
do {
    $sepayListening = Get-NetTCPConnection -State Listen -LocalPort 5184, 5190 -ErrorAction SilentlyContinue
    $sepayTunnelRunning = Test-SePayProcess $sepayState.TunnelPid '127.0.0.1:5190'
    $sepayLogPath = Join-Path $sepayRuntime 'tunnel.error.log'
    $sepayLog = if (Test-Path -LiteralPath $sepayLogPath) { Get-Content -Raw -LiteralPath $sepayLogPath } else { '' }
    $sepayUrl = [regex]::Match($sepayLog, 'https://[a-z0-9-]+\.trycloudflare\.com').Value
    if ($StatusOnly -or ($sepayUrl -and $sepayTunnelRunning -and ($sepayListening.LocalPort | Select-Object -Unique).Count -eq 2)) { break }
    Start-Sleep -Milliseconds 500
} while ([DateTime]::UtcNow -lt $sepayDeadline)

if (-not $sepayUrl -or -not $sepayTunnelRunning -or ($sepayListening.LocalPort | Select-Object -Unique).Count -ne 2) {
    throw "BE/proxy/tunnel is not ready. Check local logs in $sepayRuntime."
}
$sepayWebhookUrl = $sepayUrl + '/api/v1/webhooks/sepay'
Set-Content -LiteralPath (Join-Path $sepayRuntime 'webhook-url.txt') -Value $sepayWebhookUrl
Write-Output "Webhook: $sepayWebhookUrl"
Write-Output 'Keep this PC awake. If the URL changes, update the webhook URL on SePay.'
Write-Output 'Only the webhook route is forwarded; the API stays local.'
