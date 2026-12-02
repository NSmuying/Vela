# Vela diagnostic collector (read-only). Save output to Desktop as vela-diag-<host>-<time>.txt
# Usage: powershell -ExecutionPolicy Bypass -File collect-diag.ps1

$ErrorActionPreference = 'SilentlyContinue'
$out = Join-Path $PSScriptRoot ('vela-diag-' + $env:COMPUTERNAME + '-' + (Get-Date -Format 'MMdd-HHmm') + '.txt')

function Add-Line([string]$text) { $text | Out-File -FilePath $out -Append -Encoding utf8 }
function Section([string]$title) { Add-Line ''; Add-Line ('===== ' + $title + ' =====') }
function Collect([string]$title, [scriptblock]$block) {
    Section $title
    try { (& $block | Out-String -Width 200) | Out-File -FilePath $out -Append -Encoding utf8 }
    catch { Add-Line '(collect failed: ' + $_.Exception.Message + ')' }
}

Add-Line ('Vela diag  ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
Add-Line ('host=' + $env:COMPUTERNAME + '  user=' + $env:USERNAME)

Collect '1 process and version' {
    $p = Get-Process Vela -ErrorAction SilentlyContinue
    if ($p) { $p | ForEach-Object { 'pid=' + $_.Id + '  path=' + $_.Path } } else { '(Vela.exe not running)' }
    $exe = Join-Path $PSScriptRoot '..\client\Vela.exe'
    if (Test-Path $exe) {
        $v = (Get-Item $exe).VersionInfo
        'client\Vela.exe  FileVersion=' + $v.FileVersion + '  Product=' + $v.ProductName
    }
}

Collect '2 adapters' {
    $a = Get-NetAdapter | Format-Table Name, InterfaceDescription, Status, LinkSpeed, MacAddress -AutoSize
    if ($a) { $a } else { 'Get-NetAdapter 无输出，改用 netsh：'; netsh interface show interface }
}

Collect '3 virtual ip state (AddressState should be Preferred)' {
    $ip = Get-NetIPAddress -AddressFamily IPv4 |
        Where-Object { $_.IPAddress -like '192.168.*' } |
        Format-Table InterfaceAlias, IPAddress, PrefixLength, AddressState -AutoSize
    if ($ip) { $ip } else { 'Get-NetIPAddress 无输出（可能没有 192.168.* 地址），改用 ipconfig：'; ipconfig }
    Get-NetAdapter | Where-Object { $_.InterfaceDescription -like '*TAP*' } | ForEach-Object {
        '--- adapter: ' + $_.Name
        netsh interface ipv4 show addresses $_.Name
    }
}

Collect '4 route and neighbors' {
    route print -4
    arp -a
}

Collect '5 connectivity' {
    ping -n 4 192.168.4.7
    ping -n 4 192.168.4.3
}

Collect '6 firewall rules' {
    Get-NetFirewallRule -DisplayName 'Vela*' | Format-Table DisplayName, Direction, Action, Enabled -AutoSize
}

Collect '7 client log tail' {
    $candidates = @(
        (Join-Path $PSScriptRoot '..\client\vela-client.log'),
        (Join-Path $env:LOCALAPPDATA 'Vela\vela-client.log')
    )
    $found = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($found) { 'log: ' + $found; Get-Content -Path $found -Tail 60 }
    else { '(vela-client.log not found; please attach last 60 lines from the Log page)' }
}

Collect '8 system' {
    $os = Get-CimInstance Win32_OperatingSystem
    $os.Caption + ' ' + $os.Version + '  culture=' + (Get-Culture).Name
}

Write-Host ''
Write-Host ('diag saved: ' + $out) -ForegroundColor Green
Write-Host 'send this txt to the developer' -ForegroundColor Yellow
