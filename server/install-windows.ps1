# Vela v2 server installer for Windows (no extra dependency, python3 required)
# Right-click -> "Run with PowerShell" as Administrator, or:
#   powershell -NoProfile -ExecutionPolicy Bypass -File install-windows.ps1 -Port 9528
#
# Options:
#   -Port 9528        UDP port to listen on
#   -Group "name:pass"  add/replace one group in groups.conf
#   -Uninstall        stop and remove the scheduled task

param(
    [int]$Port = 9528,
    [string]$Group = "",
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'

$TaskName = 'VelaServer'
$Dir      = 'C:\Vela'

function Needs-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $p  = New-Object Security.Principal.WindowsPrincipal($id)
    return -not $p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
if (Needs-Admin) { throw 'Please run this script as Administrator.' }

if ($Uninstall) {
    schtasks /Delete /TN $TaskName /F 2>$null | Out-Null
    Get-Process python -ErrorAction SilentlyContinue | Where-Object { $_.Path -and (Test-Path (Join-Path $Dir 'vela_server.py')) } | ForEach-Object {
        try { Stop-Process -Id $_.Id -Force -ErrorAction Stop } catch { }
    }
    netsh advfirewall firewall delete rule name="Vela UDP $Port" | Out-Null
    Write-Host "Removed scheduled task $TaskName (files in $Dir kept)."
    exit 0
}

# ---- find python
$py = $null
foreach ($cand in @('python', 'python3', 'py')) {
    $c = Get-Command $cand -ErrorAction SilentlyContinue
    if ($c) { $py = $c.Source; break }
}
if (-not $py) { throw 'python3 not found in PATH. Install Python 3.7+ and re-run.' }
$ver = & $py -c "import sys;print('%d.%d'%sys.version_info[:2])"
Write-Host "python: $py ($ver)"
if ([version]$ver -lt [version]'3.7') { throw "Python 3.7+ required, found $ver" }

# ---- install files
$src = $PSScriptRoot
New-Item -ItemType Directory -Force -Path $Dir | Out-Null
Copy-Item -Force (Join-Path $src 'vela_server.py') (Join-Path $Dir 'vela_server.py')

$conf = Join-Path $Dir 'groups.conf'
if (-not (Test-Path $conf)) {
    if (Test-Path (Join-Path $src 'groups.conf.example')) {
        Copy-Item -Force (Join-Path $src 'groups.conf.example') $conf
    } else {
        Set-Content -Path $conf -Value 'Rolinn=change-me' -Encoding ASCII
    }
}
if ($Group) {
    $lines = @()
    if (Test-Path $conf) { $lines = Get-Content -LiteralPath $conf }
    $name = $Group.Split(':')[0]
    $kept = @()
    foreach ($l in $lines) { if ($l -and $l.Trim() -and (-not $l.Trim().StartsWith($name + '='))) { $kept += $l } }
    $kept += $Group
    Set-Content -Path $conf -Value $kept -Encoding UTF8
}
Write-Host "conf: $conf"
Get-Content -LiteralPath $conf | ForEach-Object { Write-Host "  $_" }

# ---- self check
& $py (Join-Path $Dir 'vela_server.py') --check
if ($LASTEXITCODE -ne 0) { throw 'self check failed, see output above' }

# ---- scheduled task at startup
schtasks /Delete /TN $TaskName /F 2>$null | Out-Null
$args = "-NoProfile -WindowStyle Hidden -Command `"& '$py' '$Dir\vela_server.py' --host 0.0.0.0 --port $Port --conf '$conf' --log-file '$Dir\vela.log' --log-level INFO`""
$ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
schtasks /Create /TN $TaskName /TR "`"$ps`" $args" /SC ONSTART /RU SYSTEM /RL HIGHEST /F | Out-Null
schtasks /Run /TN $TaskName | Out-Null
Start-Sleep -Seconds 2

# ---- firewall
netsh advfirewall firewall delete rule name="Vela UDP $Port" | Out-Null
netsh advfirewall firewall add rule name="Vela UDP $Port" dir=in action=allow protocol=UDP localport=$Port profile=any | Out-Null
Write-Host "firewall: allowed UDP $Port"

# ---- status
$listening = Get-NetUDPEndpoint -LocalPort $Port -ErrorAction SilentlyContinue
if ($listening) { Write-Host "OK: listening on UDP $Port" } else { Write-Host "WARN: nothing listening yet, check $Dir\vela.log" }
Write-Host ""
Write-Host "Logs:  Get-Content $Dir\vela.log -Wait"
Write-Host "Stop:  schtasks /End /TN $TaskName"
Write-Host "Note : cloud security group must also allow UDP $Port"
