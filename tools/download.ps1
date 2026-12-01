<#
.SYNOPSIS
  从 GitHub Releases 下载 Vela 的客户端包或服务端包。

.EXAMPLE
  # 下载客户端包到默认目录（当前目录下的 Vela-client），并解压
  powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part client -Unzip

.EXAMPLE
  # 下载服务端包到 D:\vela-server
  powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part server -Dest D:\vela-server -Unzip

.EXAMPLE
  # 指定版本
  powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part client -Version v1.2.0 -Dest D:\Vela
#>
param(
    [ValidateSet('client', 'server')]
    [string]$Part = 'client',

    [string]$Dest = '',

    [string]$Version = 'latest',

    # 自定义下载源（例如自建镜像、对象存储、内网文件服务器）。
    # 留空则用 GitHub Releases；填了就直接用这个前缀，忽略 -Version。
    [string]$BaseUrl = '',

    [switch]$Unzip,

    [switch]$Launch
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
[Net.ServicePointManager]::Expect100Continue = $false

function Get-Remote([string]$Url, [string]$OutFile) {
    # 依次尝试三种下载方式，任一种成功即可（不同系统/代理环境下可用性不同）
    $errors = @()

    try {
        Invoke-WebRequest -Uri $Url -OutFile $OutFile -UseBasicParsing -TimeoutSec 60
        return
    } catch { $errors += "Invoke-WebRequest: $($_.Exception.Message)" }

    try {
        $wc = New-Object Net.WebClient
        $wc.Headers.Add('User-Agent', 'Vela-Updater')
        $wc.DownloadFile($Url, $OutFile)
        return
    } catch { $errors += "WebClient: $($_.Exception.Message)" }

    $curl = Join-Path $env:SystemRoot 'System32\curl.exe'
    if (Test-Path -LiteralPath $curl) {
        & $curl -fL --retry 2 --connect-timeout 20 -o $OutFile $Url 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $OutFile)) { return }
        $errors += "curl: exit $LASTEXITCODE"
    }

    throw ("下载失败：$Url`n" + ($errors -join "`n") +
           "`n`n可以手动到 Release 页面下载：" + $Url.Substring(0, $Url.LastIndexOf('/')))
}

$repo = 'https://github.com/NSmuying/Vela'
$asset = if ($Part -eq 'client') { 'Vela-win64.zip' } else { 'Vela-server.zip' }
$base = if (-not [string]::IsNullOrWhiteSpace($BaseUrl)) {
    $BaseUrl.TrimEnd('/')
} elseif ($Version -eq 'latest') {
    "$repo/releases/latest/download"
} else {
    "$repo/releases/download/$Version"
}

if ([string]::IsNullOrWhiteSpace($Dest)) {
    $Dest = Join-Path (Get-Location).Path ($(if ($Part -eq 'client') { 'Vela-client' } else { 'Vela-server' }))
}
$Dest = [IO.Path]::GetFullPath($Dest)
New-Item -ItemType Directory -Path $Dest -Force | Out-Null

$zipPath = Join-Path $Dest $asset
Write-Host "== 下载 $asset（$(if ($BaseUrl) { $BaseUrl } else { $Version })）" -ForegroundColor Cyan
Write-Host "   $base/$asset"

try {
    Get-Remote "$base/$asset" $zipPath
} catch {
    throw "$($_.Exception.Message)`n（版本号要写成 v1.2.0 这种格式）"
}

Write-Host "== 校验 SHA-256" -ForegroundColor Cyan
$sumsPath = Join-Path $Dest 'SHA256SUMS.txt'
$verified = $false
try {
    Get-Remote "$base/SHA256SUMS.txt" $sumsPath
    $want = $null
    foreach ($line in Get-Content -LiteralPath $sumsPath -Encoding UTF8) {
        $t = $line.Trim() -split '\s+'
        if ($t.Count -ge 2 -and $t[1].TrimStart('*') -eq $asset) { $want = $t[0].ToUpper(); break }
    }
    if ($want) {
        $got = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToUpper()
        if ($got -ne $want) {
            Remove-Item -LiteralPath $zipPath -Force
            throw "校验不通过（期望 $want，实际 $got），文件已删除"
        }
        Write-Host "   通过：$got" -ForegroundColor Green
        $verified = $true
    } else {
        Write-Host "   警告：清单里没有 $asset，跳过校验" -ForegroundColor Yellow
    }
} catch {
    if ($_.Exception.Message -like '校验不通过*') { throw }
    Write-Host "   警告：拿不到 SHA256SUMS.txt（$($_.Exception.Message)），跳过校验" -ForegroundColor Yellow
}

if (-not $verified) {
    Write-Host "   提示：为安全起见，可自行到 Release 页面核对哈希" -ForegroundColor DarkGray
}

if ($Unzip) {
    Write-Host "== 解压" -ForegroundColor Cyan
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $out = Join-Path $Dest ($(if ($Part -eq 'client') { 'Vela-client' } else { 'Vela-server' }))
    if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
    [IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $out)
    Write-Host "   $out" -ForegroundColor Green
}

Write-Host ""
Write-Host "== 完成：$zipPath" -ForegroundColor Green
if ($Part -eq 'client') {
    Write-Host "下一步：双击解压目录里的 Vela.exe（需要管理员权限）；" -ForegroundColor Gray
    Write-Host "        首次运行前建议右键 zip → 属性 → 解除锁定。" -ForegroundColor Gray
    if ($Launch -and $Unzip) {
        $exe = Join-Path $out 'Vela.exe'
        if (Test-Path -LiteralPath $exe) { Start-Process -FilePath $exe -Verb RunAs }
    }
} else {
    Write-Host "下一步（Linux）：上传后在服务器上执行" -ForegroundColor Gray
    Write-Host "        sudo bash deploy.sh --port 9528 --group `"组名:密码`"" -ForegroundColor Gray
    Write-Host "下一步（Windows Server）：" -ForegroundColor Gray
    Write-Host "        powershell -ExecutionPolicy Bypass -File .\install-windows.ps1 -Port 9528 -Group `"组名:密码`"" -ForegroundColor Gray
}
