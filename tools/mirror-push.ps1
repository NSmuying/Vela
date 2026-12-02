# ---------------------------------------------------------------------------
# 把当前版本发布物同步到更新镜像（Windows）
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\mirror-push.ps1 `
#       -Host root@47.108.224.61 -PublicUrl http://47.108.224.61:8080
#
# 做的事：
#   1. 取 client\Vela.exe（或 dist\Vela.exe）的 SHA-256
#   2. 生成 dist\mirror-local\update.json（url 指向镜像的 /dl/latest/Vela.exe）
#   3. 用 scp 把 update.json 与 Vela.exe 传到服务器的 /opt/vela-mirror/local/
#   4. 提示在服务器上 curl 验收
#
# 服务器端需要：/opt/vela-mirror/local 目录（install-mirror.sh 自动创建）
# ---------------------------------------------------------------------------
[CmdletBinding()]
param(
    [string]$Host_ = 'root@47.108.224.61',
    [string]$PublicUrl = 'http://47.108.224.61:8080',
    [string]$ServerDir = '/opt/vela-mirror/local',
    [string]$Exe = '',
    [string]$Notes = '',
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here

if (-not $Exe) {
    $Exe = Join-Path $root 'client\Vela.exe'
    if (-not (Test-Path $Exe)) { $Exe = Join-Path $root 'dist\Vela.exe' }
}
if (-not (Test-Path $Exe)) { throw "找不到 Vela.exe：$Exe（先跑 client\build.ps1 或 tools\package.ps1）" }

# 版本号
$brand = Join-Path $root 'client\Vela.Brand.cs'
$ver = ''
if (Test-Path $brand) {
    $m = Select-String -Path $brand -Pattern 'public\s+const\s+string\s+Version\s*=\s*"([^"]+)"'
    if ($m) { $ver = $m.Matches[0].Groups[1].Value }
}
if (-not $ver) { throw '读不到 Vela.Brand.cs 里的 Version' }

$sha = (Get-FileHash -Path $Exe -Algorithm SHA256).Hash
$size = (Get-Item $Exe).Length
if (-not $Notes) { $Notes = "Vela v$ver" }

$outDir = Join-Path $root 'dist\mirror-local'
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }

$meta = [ordered]@{
    version = $ver
    url     = ($PublicUrl.TrimEnd('/') + '/dl/latest/Vela.exe')
    sha256  = $sha
    notes   = $Notes
}
$jsonPath = Join-Path $outDir 'update.json'
$meta | ConvertTo-Json -Depth 3 | Out-File -FilePath $jsonPath -Encoding utf8
# ConvertTo-Json 在 PS 5.1 会写成 UTF-16 带 BOM 的文本块；改成无 BOM UTF-8
$text = Get-Content -Path $jsonPath -Raw -Encoding UTF8
[System.IO.File]::WriteAllText($jsonPath, $text, (New-Object System.Text.UTF8Encoding($false)))

$exeCopy = Join-Path $outDir 'Vela.exe'
Copy-Item $Exe $exeCopy -Force

Write-Host ''
Write-Host "版本      : $ver"
Write-Host "文件      : $Exe  ($size 字节)"
Write-Host "SHA-256   : $sha"
Write-Host "镜像地址  : $($meta.url)"
Write-Host "待上传    : $jsonPath"
Write-Host "            $exeCopy"
Write-Host ''
Write-Host 'scp 命令（会提示输入服务器密码）：'
$cmd1 = "scp `"$jsonPath`" ${Host_}:${ServerDir}/update.json"
$cmd2 = "scp `"$exeCopy`" ${Host_}:${ServerDir}/Vela.exe"
Write-Host "  $cmd1"
Write-Host "  $cmd2"
Write-Host ''
Write-Host '上传后在服务器验收：'
Write-Host "  curl -s $PublicUrl/update.json"
Write-Host "  curl -sI $PublicUrl/dl/latest/Vela.exe"
Write-Host "  (应看到 $sha)"
Write-Host ''

if ($Run) {
    Write-Host '== 执行上传 =='
    & scp $jsonPath "${Host_}:${ServerDir}/update.json"
    if ($LASTEXITCODE -ne 0) { throw '上传 update.json 失败' }
    & scp $exeCopy "${Host_}:${ServerDir}/Vela.exe"
    if ($LASTEXITCODE -ne 0) { throw '上传 Vela.exe 失败' }
    Write-Host '== 上传完成 =='
}
