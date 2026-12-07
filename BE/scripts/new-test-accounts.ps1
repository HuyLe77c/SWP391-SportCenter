# Creates one account through the local Development API.
[CmdletBinding()]
param(
    [string]$AdminEmail,

    [uri]$ApiBaseUrl = 'http://localhost:5184/api/v1',
    [string]$EmailDirectory = (Join-Path ([IO.Path]::GetTempPath()) 'sportscenter-emails')
)

$ErrorActionPreference = 'Stop'
if (-not $ApiBaseUrl.IsAbsoluteUri -or -not $ApiBaseUrl.IsLoopback -or
    $ApiBaseUrl.Scheme -notin @('http', 'https')) {
    throw 'Use a local HTTP or HTTPS API URL.'
}

function Invoke-TestAccountApi {
    param([string]$Path, [hashtable]$Body, [hashtable]$Headers = @{})

    $uri = $ApiBaseUrl.AbsoluteUri.TrimEnd('/') + '/' + $Path
    try {
        $response = Invoke-RestMethod -Uri $uri -Method Post -Headers $Headers -TimeoutSec 30 `
            -MaximumRedirection 0 -ContentType 'application/json' `
            -Body ($Body | ConvertTo-Json -Depth 5 -Compress)
        if ($null -ne $response.data) {
            return $response.data
        }
        return $response
    } catch {
        $status = $_.Exception.Response.StatusCode
        if ($status) {
            if ($Path -eq 'auth/login' -and [int]$status -eq 401) {
                throw "Login failed for $($Body.login) (HTTP 401). Check that account's email and password."
            }
            throw "POST $Path failed (HTTP $([int]$status)). Check the backend logs."
        }
        throw "POST $Path failed. Check the local API URL and whether the backend is running."
    }
}

function Get-DevelopmentEmailValue {
    param([string]$Email, [string]$Pattern, [datetime]$Since)

    # The API awaits the development sender before returning.
    $files = Get-ChildItem -LiteralPath $EmailDirectory -Filter '*.txt' -File -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTimeUtc -ge $Since } |
        Sort-Object LastWriteTimeUtc -Descending
    foreach ($file in $files) {
        $message = Get-Content -LiteralPath $file.FullName -Encoding UTF8 -Raw
        if ($message -notmatch ('\ATo: ' + [regex]::Escape($Email) + '\r?\n')) {
            continue
        }
        $match = [regex]::Match($message, $Pattern)
        if ($match.Success) {
            return $match.Groups[1].Value
        }
    }
    throw "Expected development email for $Email in '$EmailDirectory'. Check that the backend uses its file email sender."
}

$roles = @('CenterManager', 'Coach', 'Receptionist', 'Member')
for ($index = 0; $index -lt $roles.Count; $index++) {
    Write-Host "$($index + 1). $($roles[$index])"
}
do {
    $choice = (Read-Host 'Choose the account role (1-4)').Trim()
} until ($choice -match '^[1-4]$')
$role = $roles[[int]$choice - 1]

do {
    $email = (Read-Host 'Email for the new test account').Trim().ToLowerInvariant()
} until ($email -match '^[^\s@]+@[^\s@]+\.[^\s@]+$')

$testSecret = Read-Host "Password for $email" -AsSecureString
$testPassword = [pscredential]::new('test', $testSecret).GetNetworkCredential().Password
if ($testPassword.Length -lt 8 -or $testPassword.Length -gt 100 -or $testPassword -cnotmatch '[A-Z]' -or
    $testPassword -cnotmatch '[a-z]' -or $testPassword -notmatch '\d' -or
    $testPassword -notmatch '[^a-zA-Z0-9\s]') {
    throw 'Choose a test password with 8-100 characters, uppercase, lowercase, a digit and a symbol.'
}

$profile = @{
    fullName = "QA $role"
    email = $email
    phoneNumber = '09' + (Get-Random -Minimum 10000000 -Maximum 100000000)
}
if ($role -eq 'Member') {
    $emailRequestedAt = [datetime]::UtcNow
    $registration = Invoke-TestAccountApi -Path 'auth/register' -Body ($profile + @{
        password = $testPassword
    })
    if ($registration.requiresEmailVerification) {
        $code = Get-DevelopmentEmailValue -Email $email -Since $emailRequestedAt -Pattern '(?m): (\d{6})\r?$'
        $null = Invoke-TestAccountApi -Path 'auth/register/verify' -Body @{ email = $email; code = $code }
    }
} else {
    while ([string]::IsNullOrWhiteSpace($AdminEmail)) {
        $AdminEmail = (Read-Host 'Existing Manager email').Trim()
    }
    $adminSecret = Read-Host 'Existing Manager password' -AsSecureString
    $admin = Invoke-TestAccountApi -Path 'auth/login' -Body @{
        login = $AdminEmail
        password = [pscredential]::new($AdminEmail, $adminSecret).GetNetworkCredential().Password
    }
    if (-not $admin.accessToken -or 'CenterManager' -notin $admin.roles) {
        throw 'Sign in with an existing CenterManager account.'
    }
    $headers = @{ Authorization = "Bearer $($admin.accessToken)" }
    $emailRequestedAt = [datetime]::UtcNow
    $null = Invoke-TestAccountApi -Path 'employees' -Headers $headers -Body ($profile + @{
        position = $role
        role = $role
    })
    $encodedToken = Get-DevelopmentEmailValue -Email $email -Since $emailRequestedAt -Pattern '[?&]token=([^\s&]+)'
    $null = Invoke-TestAccountApi -Path 'auth/reset-password' -Body @{
        email = $email
        token = [uri]::UnescapeDataString($encodedToken)
        newPassword = $testPassword
    }
}

$login = Invoke-TestAccountApi -Path 'auth/login' -Body @{ login = $email; password = $testPassword }
if (-not $login.accessToken -or $role -notin $login.roles) {
    throw "Login verification failed for $email ($role)."
}
[pscustomobject]@{ Role = $role; Email = $email; LoginVerified = $true }
