# Vela 打包脚本：生成客户端包、服务端包、SHA256、update.json
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1 -Version 2.1.1 -SkipBuild
#
param(
    [string]$Version = "",
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$dist = Join-Path $root 'dist'
$client = Join-Path $root 'client'
$server = Join-Path $root 'server'
$docs = Join-Path $root 'docs'

function Get-VerFromBrand {
    $p = Join-Path $client 'Vela.Brand.cs'
    $s = [System.IO.File]::ReadAllText($p)
    $m = [regex]::Match($s, 'Version\s*=\s*"([0-9]+\.[0-9]+\.[0-9]+)"')
    if (-not $m.Success) { throw 'cannot read Version from Vela.Brand.cs' }
    return $m.Groups[1].Value
}
function Get-VerFromServer {
    $p = Join-Path $server 'vela_server.py'
    $s = [System.IO.File]::ReadAllText($p)
    $m = [regex]::Match($s, 'VERSION\s*=\s*"([0-9]+\.[0-9]+\.[0-9]+)"')
    if (-not $m.Success) { throw 'cannot read VERSION from vela_server.py' }
    return $m.Groups[1].Value
}

if (-not $Version) { $Version = Get-VerFromBrand }
$srvVer = Get-VerFromServer
Write-Host "client version : $Version"
Write-Host "server version : $srvVer"
if ($Version -ne $srvVer) {
    Write-Warning "client 和 server 版本号不一致，发布前请统一（Brand.Version / VERSION）"
}

# ---------- 1. 编译客户端 ----------
if (-not $SkipBuild) {
    Write-Host '--- building client ---'
    Push-Location $client
    try {
        & 'powershell.exe' -NoProfile -ExecutionPolicy Bypass -File (Join-Path $client 'build.ps1')
        if ($LASTEXITCODE -ne 0) { throw 'client build failed' }
    } finally { Pop-Location }
}

$exe = Join-Path $client 'Vela.exe'
if (-not (Test-Path $exe)) { throw "Vela.exe not found: $exe" }
Write-Host ('Vela.exe = {0} bytes' -f (Get-Item $exe).Length)

# ---------- 2. 生成客户端包 ----------
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$work = Join-Path $dist 'work-client'
New-Item -ItemType Directory -Force $work | Out-Null

Copy-Item $exe (Join-Path $work 'Vela.exe')
New-Item -ItemType Directory -Force (Join-Path $work 'driver') | Out-Null
Copy-Item (Join-Path $client 'driver\tap-windows-9.21.2.exe') (Join-Path $work 'driver\') -Force
New-Item -ItemType Directory -Force (Join-Path $work 'tools') | Out-Null
Copy-Item (Join-Path $client 'tools\安装虚拟网卡.bat') (Join-Path $work 'tools\') -Force
Copy-Item (Join-Path $client 'tools\安装虚拟网卡.ps1') (Join-Path $work 'tools\') -Force
New-Item -ItemType Directory -Force (Join-Path $work 'docs') | Out-Null
foreach ($n in @('客户端使用说明.md', '安全与杀软误报说明.md', '服务端部署说明.md')) {
    $src = Join-Path $docs $n
    if (Test-Path $src) { Copy-Item $src (Join-Path $work 'docs\') -Force }
}
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $work 'LICENSE.txt') -Force -ErrorAction SilentlyContinue

$quick = @"
Vela 客户端 快速开始（详细说明见 docs\客户端使用说明.md）
====================================================

1. 解压到一个你能找到的文件夹（不要直接在压缩包里运行）
2. 检查虚拟网卡：
     方式 A：双击 Vela.exe，看首页第一张卡片是绿色"已就绪"就说明有
     方式 B（推荐）：双击 tools\安装虚拟网卡.bat —— 已装过会自动跳过，不会重复安装
3. 双击 Vela.exe；如果首页"运行权限"是橙色，点"以管理员重启"
4. 去"连接"页填：服务器地址 IP:端口  组名  密码  我的虚拟 IP
       虚拟 IP 前三段大家一样，最后一段每人不同：192.168.12.2 / .3 / .4 ...
5. 点"连接"。看到绿色"已连接"且"服务器回声测试 3/3"才算成功
6. 进游戏选"局域网"就能互相看见

连不上：点左侧"诊断" → "开始自检"，哪一步红就是哪一步的问题。
报毒/被拦截：见 docs\安全与杀软误报说明.md（未签名程序的常见误报）

版本：$Version
"@
[System.IO.File]::WriteAllText((Join-Path $work '使用说明.txt'), $quick, (New-Object System.Text.UTF8Encoding($true)))

$zipClient = Join-Path $dist 'Vela-win64.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($work, $zipClient, [System.IO.Compression.CompressionLevel]::Optimal, $false)

# ---------- 3. 生成服务端包 ----------
$workSrv = Join-Path $dist 'work-server'
New-Item -ItemType Directory -Force $workSrv | Out-Null
foreach ($f in @('vela_server.py', 'selftest.py', 'deploy.sh', 'install-windows.ps1', 'groups.conf.example')) {
    Copy-Item (Join-Path $server $f) (Join-Path $workSrv $f) -Force
}
New-Item -ItemType Directory -Force (Join-Path $workSrv 'docs') | Out-Null
Copy-Item (Join-Path $docs '服务端部署说明.md') (Join-Path $workSrv 'docs\') -Force
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $workSrv 'LICENSE.txt') -Force -ErrorAction SilentlyContinue

$srvReadme = @"
Vela 服务端 $srvVer
====================

Linux（Ubuntu/Debian/CentOS/Rocky/AlmaLinux/统信/麒麟）一条命令：
    cd server
    sudo bash deploy.sh --port 9528 --group "组名:密码"

Windows：
    1) 先装 Python 3（安装时勾选 Add to PATH）
    2) 右键 server\install-windows.ps1 → 使用 PowerShell 运行
       或： powershell -NoProfile -ExecutionPolicy Bypass -File install-windows.ps1 -Port 9528 -Group "组名:密码"

装好后必做：在云控制台的安全组里放行 UDP 9528（是 UDP，不是 TCP）。

验证三步：
    1) systemctl status vela          → active (running)
    2) ss -lunp | grep 9528           → UNCONN 0.0.0.0:9528
    3) 客户端连一次，看到"服务器回声测试 3/3" → 完全正常

详细步骤（含阿里云/腾讯云/华为云安全组图文说明）见 docs\服务端部署说明.md
"@
[System.IO.File]::WriteAllText((Join-Path $workSrv 'README.txt'), $srvReadme, (New-Object System.Text.UTF8Encoding($true)))

$zipServer = Join-Path $dist 'Vela-server.zip'
[System.IO.Compression.ZipFile]::CreateFromDirectory($workSrv, $zipServer, [System.IO.Compression.CompressionLevel]::Optimal, $false)

# ---------- 4. SHA256 ----------
$lines = @()
foreach ($f in @($zipClient, $zipServer, $exe)) {
    $h = (Get-FileHash -Path $f -Algorithm SHA256).Hash
    $lines += ('{0}  {1}' -f $h, (Split-Path -Leaf $f))
}
$sumPath = Join-Path $dist 'SHA256SUMS.txt'
[System.IO.File]::WriteAllText($sumPath, ($lines -join "`r`n") + "`r`n", (New-Object System.Text.UTF8Encoding($false)))

# ---------- 5. update.json ----------
$exeHash = (Get-FileHash -Path $exe -Algorithm SHA256).Hash
$repo = 'YOURNAME/vela'
$brandText = Get-Content (Join-Path $Root 'client\Vela.Brand.cs') -Raw -Encoding UTF8
if ($brandText -match 'RepoUrl\s*=\s*"https://github\.com/([^"/]+/[^"/]+)"') { $repo = $Matches[1] }
$brand = [System.IO.File]::ReadAllText((Join-Path $client 'Vela.Brand.cs'))
$m = [regex]::Match($brand, 'UpdateUrl\s*=\s*"(https?://[^"]+)"')
$updUrl = if ($m.Success) { $m.Groups[1].Value } else { "https://raw.githubusercontent.com/$repo/main/update.json" }
$relBase = "https://github.com/$repo/releases/download/v$Version"
$update = @"
{
  "version": "$Version",
  "url": "$relBase/Vela.exe",
  "sha256": "$exeHash",
  "notes": "见 CHANGELOG.md"
}
"@
[System.IO.File]::WriteAllText((Join-Path $dist 'update.json'), $update, (New-Object System.Text.UTF8Encoding($false)))

Remove-Item $work -Recurse -Force
Remove-Item $workSrv -Recurse -Force

Write-Host ''
Write-Host '=== done ==='
Get-ChildItem $dist | Select-Object Name, Length | Format-Table -AutoSize
Write-Host "客户端包: $zipClient"
Write-Host "服务端包: $zipServer"
Write-Host "校验文件: $sumPath"
Write-Host "更新清单: $(Join-Path $dist 'update.json')"
Write-Host ''
Write-Host '发布前检查：'
if ($repo -like 'YOURNAME*') {
  Write-Host '  1. !! 还没设置仓库地址：请改 client\Vela.Brand.cs 的 RepoUrl 为 https://github.com/你的用户名/vela'
} else {
  Write-Host "  1. 仓库地址 = $repo"
}
Write-Host '  2. update.json 里的 url/sha256 上传到仓库根目录'
Write-Host ("  3. git tag v{0} && git push origin v{0}" -f $Version)
