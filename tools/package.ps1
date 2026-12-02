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
Copy-Item (Join-Path $client 'tools\解除锁定.bat') (Join-Path $work 'tools\') -Force
Copy-Item (Join-Path $root 'tools\download.ps1') (Join-Path $work 'tools\') -Force
New-Item -ItemType Directory -Force (Join-Path $work 'docs') | Out-Null
foreach ($n in @('客户端使用说明.md', '安全与杀软误报说明.md', '服务端部署说明.md', '测试验收清单.md')) {
    $src = Join-Path $docs $n
    if (Test-Path $src) { Copy-Item $src (Join-Path $work 'docs\') -Force }
}
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $work 'LICENSE.txt') -Force -ErrorAction SilentlyContinue

$quick = @"
Vela 客户端 $Version — 快速部署说明
详细文档见 docs\客户端使用说明.md

一、解压
    将压缩包解压至本地目录后运行，请勿直接在压缩包内启动。
    若解压后首次运行出现「Windows 已保护你的电脑」，请先对压缩包本身执行：
        右键压缩包 → 属性 → 勾选「解除锁定」→ 确定，然后重新解压。
    如已解压，也可在提示中点「更多信息」→「仍要运行」，或在 PowerShell 中执行
        Unblock-File .\Vela.exe
    该提示与程序安全性无关，原因是程序未做代码签名（详见 docs\安全与杀软误报说明.md 4.5 节）。

二、确认虚拟网卡
    方式一：启动 Vela.exe，进入「首页」，查看「虚拟网卡」卡片；显示「已就绪」即已具备。
    方式二：执行 tools\安装虚拟网卡.bat；脚本会先检测，已安装则直接退出，不会重复安装。

三、用命令行获取（可选）
    已发布版本可用脚本自动下载、校验并解压：
        powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part client -Unzip
    也可直接用 curl 下载最新客户端包：
        curl -fL -o Vela-win64.zip https://github.com/NSmuying/Vela/releases/latest/download/Vela-win64.zip

四、启动客户端
    运行 Vela.exe。若「首页」的「运行权限」显示为限制状态，点击「以管理员重启」。

四、配置连接参数
    进入「连接」页，填写以下四项：
        服务器      公网 IP:端口，例如 203.0.113.10:9528
        组名        与服务端 groups.conf 一致，区分大小写
        密码        与服务端 groups.conf 一致
        我的虚拟 IP 前三段与组内一致，末段各不相同，例如 10.99.7.2 / .3 / .4
        想换网段就写成 10.99.8.2/24（等价 n2n 的 -a，位数可省，默认 /24）

五、连接
    点击「连接」。以下四项同时满足即视为连接成功：
        1.「连接过程」所有步骤显示为通过
        2.「顶部状态」显示「已连接」
        3.「状态栏」出现服务器延迟
        4.「组内成员」出现其他成员（单人组除外）

六、后续使用
    连接成功后，组内设备可通过虚拟 IP 互访，局域网联机、文件共享、远程访问与同一物理网络内一致。
    文件传输请切换至「传输」页。

故障处理
    无法连接：进入「诊断」页执行「开始自检」，按失败项处理。
    安全软件拦截：见 docs\安全与杀软误报说明.md。

版本：$Version
"@
[System.IO.File]::WriteAllText((Join-Path $work '使用说明.txt'), $quick, (New-Object System.Text.UTF8Encoding($true)))

$zipClient = Join-Path $dist 'Vela-win64.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression

# 用正斜杠写 zip 条目名，避免在 Linux 上解压出 “docs\xxx.md” 这种带反斜杠的文件名
function New-ZipForward([string]$srcDir, [string]$outFile)
{
    if (Test-Path $outFile) { Remove-Item $outFile -Force }
    $zip = [System.IO.Compression.ZipFile]::Open($outFile, 'Create')
    try
    {
        Get-ChildItem -Path $srcDir -Recurse -File | ForEach-Object {
            $rel = $_.FullName.Substring($srcDir.Length + 1).Replace('\', '/')
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, $_.FullName, $rel, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    }
    finally { $zip.Dispose() }
}
New-ZipForward $work $zipClient

# ---------- 3. 生成服务端包 ----------
$workSrv = Join-Path $dist 'work-server'
New-Item -ItemType Directory -Force $workSrv | Out-Null
foreach ($f in @('vela_server.py', 'selftest.py', 'test_probe_relay.py', 'mirror.py', 'install-mirror.sh', 'manage-groups.py', 'deploy.sh', 'get-server.sh', 'install-windows.ps1', 'groups.conf.example')) {
    Copy-Item (Join-Path $server $f) (Join-Path $workSrv $f) -Force
}
New-Item -ItemType Directory -Force (Join-Path $workSrv 'docs') | Out-Null
Copy-Item (Join-Path $docs '服务端部署说明.md') (Join-Path $workSrv 'docs\') -Force
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $workSrv 'LICENSE.txt') -Force -ErrorAction SilentlyContinue

$srvReadme = @"
Vela 服务端 $srvVer — 部署说明
完整文档见 docs\服务端部署说明.md

一、Linux 部署（Ubuntu / Debian / CentOS / Rocky / AlmaLinux / 统信 / 麒麟）
    cd server
    sudo bash deploy.sh --port 9528 --group "组名:密码"

  管理多个组（每个组是独立的虚拟网络，组间隔离）：
     python3 /opt/vela/manage-groups.py list
     python3 /opt/vela/manage-groups.py add "第二组:密码"
     python3 /opt/vela/manage-groups.py set "第二组:新密码"
     python3 /opt/vela/manage-groups.py remove 第二组
     改完执行 systemctl restart vela 生效

  也可用一条命令直接从 Release 下载并安装（无需先手动上传）：
     curl -fsSL https://raw.githubusercontent.com/NSmuying/Vela/main/server/get-server.sh | sudo bash -s -- /opt/vela 9528 "组名:密码"

二、Windows 部署
    1. 安装 Python 3.6 及以上版本，安装时勾选 Add Python to PATH
    2. 以管理员身份运行：
       powershell -NoProfile -ExecutionPolicy Bypass -File install-windows.ps1 -Port 9528 -Group "组名:密码"
    说明：脚本将程序安装至 C:\Vela，创建开机自启计划任务 VelaServer，并添加防火墙规则。

三、放通安全组（必须）
    在云控制台安全组入方向放通 UDP 9528。
    注意协议为 UDP，不是 TCP；未放通时客户端将始终无法连接。

四、验收标准（三项全部满足）
    1. 服务状态
         systemctl status vela        → active (running)
    2. 端口监听
         ss -lunp | grep 9528         → 0.0.0.0:9528
    3. 日志无异常
         journalctl -u vela -n 30     → 含 groups loaded 与 listening on，无 error
    建议追加端到端验证：使用客户端连接一次，回声测试通过即为完全可用。

五、组管理
    编辑 groups.conf（Linux /opt/vela/groups.conf，Windows C:\Vela\groups.conf），
    每行格式为 组名=密码，保存后执行 systemctl restart vela。
"@
[System.IO.File]::WriteAllText((Join-Path $workSrv 'README.txt'), $srvReadme, (New-Object System.Text.UTF8Encoding($true)))

$zipServer = Join-Path $dist 'Vela-server.zip'
New-ZipForward $workSrv $zipServer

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
$repo = ''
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
if ($repo -eq '') {
  Write-Host '  1. !! 还没设置仓库地址：请改 client\Vela.Brand.cs 的 RepoUrl 为你的仓库地址'
} else {
  Write-Host "  1. 仓库地址 = $repo"
}
Write-Host '  2. update.json 由流水线随 Release 上传，无需复制到仓库根目录'
Write-Host ("  3. git tag v{0} && git push origin v{0}" -f $Version)
