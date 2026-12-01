# Vela - optional Authenticode signing for release artifacts.
#
# Usage:
#   $env:CODESIGN_PFX_BASE64 = "<base64 of your .pfx>"
#   $env:CODESIGN_PFX_PASSWORD = "<pfx password>"
#   powershell -ExecutionPolicy Bypass -File tools\sign.ps1
#
# Without the two environment variables this script prints a notice and
# exits 0, so it is safe to call from local builds and from CI.
#
# Targets default to client\Vela.exe. Use -Targets "a;b;c" to sign more.

param(
    [string]$Targets = "client\Vela.exe",
    [switch]$Require
)

$ErrorActionPreference = "Stop"

function Fail([string]$Message) {
    Write-Host "sign: FAILED - $Message" -ForegroundColor Red
    exit 1
}

$b64 = $env:CODESIGN_PFX_BASE64
$pfxPassword = $env:CODESIGN_PFX_PASSWORD

if ([string]::IsNullOrWhiteSpace($b64)) {
    if ($Require) { Fail "CODESIGN_PFX_BASE64 is not set" }
    Write-Host "sign: no certificate configured, skipping (artifacts stay unsigned)."
    exit 0
}

$candidates = @()
$kits = "C:\Program Files (x86)\Windows Kits\10\bin"
if (Test-Path $kits) {
    $candidates += Get-ChildItem $kits -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } |
        Sort-Object FullName -Descending |
        ForEach-Object { $_.FullName }
}
$onPath = Get-Command signtool.exe -ErrorAction SilentlyContinue
if ($onPath) { $candidates += $onPath.Source }

$signtool = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $signtool) { Fail "signtool.exe not found (install the Windows SDK)" }
Write-Host "sign: using $signtool"

$pfxPath = Join-Path $env:TEMP ("vela-sign-" + [Guid]::NewGuid().ToString("N") + ".pfx")
try {
    [System.IO.File]::WriteAllBytes($pfxPath, [Convert]::FromBase64String($b64))

    foreach ($item in ($Targets -split ';')) {
        $trimmed = $item.Trim()
        if ([string]::IsNullOrWhiteSpace($trimmed)) { continue }
        if (-not (Test-Path $trimmed)) { Fail "file not found: $trimmed" }
        $full = (Resolve-Path $trimmed).Path

        Write-Host "sign: signing $trimmed"
        $args = @("sign", "/fd", "SHA256", "/f", $pfxPath, "/tr", "http://timestamp.digicert.com", "/td", "SHA256")
        if (-not [string]::IsNullOrEmpty($pfxPassword)) { $args += @("/p", $pfxPassword) }
        $args += $full
        & $signtool @args
        if ($LASTEXITCODE -ne 0) { Fail "signtool sign returned $LASTEXITCODE for $trimmed" }

        & $signtool verify /pa $full | Out-Null
        if ($LASTEXITCODE -ne 0) { Fail "signature verification failed for $trimmed" }

        $status = Get-AuthenticodeSignature $full
        Write-Host ("sign:   -> {0}  {1}" -f $status.Status, $status.SignerCertificate.Subject)
    }
} finally {
    if (Test-Path $pfxPath) { Remove-Item $pfxPath -Force -ErrorAction SilentlyContinue }
}

Write-Host "sign: done."
exit 0
