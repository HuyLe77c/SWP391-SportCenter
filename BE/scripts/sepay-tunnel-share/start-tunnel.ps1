param([int]$ApiPort = 5184, [int]$ProxyPort = 5191)
$ErrorActionPreference = 'Stop'
$sepayProxy = $null
$sepayTunnel = $null
try {
    if ($ApiPort -lt 1 -or $ApiPort -gt 65535 -or $ProxyPort -lt 1 -or $ProxyPort -gt 65535 -or $ApiPort -eq $ProxyPort) { throw 'Invalid ports.' }
    $sepayPython = Get-Command python -ErrorAction SilentlyContinue
    if (-not $sepayPython) { throw 'Install Python 3 from python.org and enable Add Python to PATH.' }
    & $sepayPython.Source -c "import sys; assert sys.version_info >= (3,8)"
    if ($LASTEXITCODE -ne 0) { throw 'Working Python 3.8+ is required.' }
    if (-not (Get-NetTCPConnection -State Listen -LocalPort $ApiPort -ErrorAction SilentlyContinue)) { throw "Start BE on http://localhost:$ApiPort first." }
    if (Get-NetTCPConnection -State Listen -LocalPort $ProxyPort -ErrorAction SilentlyContinue) { throw "Port $ProxyPort is busy. Close the old tunnel window." }
    $sepayRuntime = Join-Path $env:LOCALAPPDATA 'SportHubWebhookTunnel'
    New-Item -ItemType Directory -Force -Path $sepayRuntime | Out-Null
    $sepayExe = Join-Path $sepayRuntime 'cloudflared.exe'
    if (-not (Test-Path -LiteralPath $sepayExe)) {
        if (-not [Environment]::Is64BitOperatingSystem) { throw 'Windows 64-bit is required.' }
        Write-Host 'Downloading official Cloudflare Tunnel...'
        Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe' -OutFile $sepayExe
    }
    $sepaySignature = Get-AuthenticodeSignature -FilePath $sepayExe
    if ($sepaySignature.Status -ne 'Valid' -or $sepaySignature.SignerCertificate.Subject -notmatch 'Cloudflare') { throw 'Cloudflare executable signature validation failed.' }
    $sepayProxyPath = Join-Path $PSScriptRoot 'webhook_proxy.py'
    $sepayProxy = Start-Process $sepayPython.Source -ArgumentList @(('"' + $sepayProxyPath + '"'), '--api-port', $ApiPort, '--proxy-port', $ProxyPort) -WindowStyle Hidden -PassThru
    $sepayLog = Join-Path $sepayRuntime 'tunnel-error.log'
    $sepayTunnel = Start-Process $sepayExe -ArgumentList @('tunnel', '--url', "http://127.0.0.1:$ProxyPort", '--no-autoupdate') -WindowStyle Hidden -PassThru -RedirectStandardError $sepayLog -RedirectStandardOutput (Join-Path $sepayRuntime 'tunnel-output.log')
    $sepayDeadline = [DateTime]::UtcNow.AddSeconds(45)
    $sepayUrl = ''
    do {
        Start-Sleep -Milliseconds 500
        $sepayTunnel.Refresh()
        $sepayProxy.Refresh()
        if ($sepayTunnel.HasExited -or $sepayProxy.HasExited) { throw "Tunnel/proxy exited. See $sepayRuntime" }
        if (Test-Path -LiteralPath $sepayLog) {
            $sepayText = Get-Content -Raw -LiteralPath $sepayLog
            $sepayUrl = [regex]::Match($sepayText, 'https://[a-z0-9-]+\.trycloudflare\.com').Value
        }
    } while (-not $sepayUrl -and [DateTime]::UtcNow -lt $sepayDeadline)
    if (-not $sepayUrl) { throw "No HTTPS URL received. See $sepayLog" }
    $sepayWebhook = $sepayUrl + '/api/v1/webhooks/sepay'
    Set-Clipboard -Value $sepayWebhook
    Write-Host "`nWEBHOOK URL: $sepayWebhook" -ForegroundColor Green
    Write-Host 'URL copied. Edit the existing SePay webhook URL; keep the same HMAC secret.'
    Write-Host 'Keep this window open and the laptop awake. Press Enter to STOP.'
    Read-Host | Out-Null
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    Read-Host 'Press Enter to close' | Out-Null
}
finally {
    foreach ($sepayOwned in @($sepayTunnel, $sepayProxy)) {
        if ($null -ne $sepayOwned) {
            $sepayOwned.Refresh()
            if (-not $sepayOwned.HasExited) { $sepayOwned.Kill() }
        }
    }
}
