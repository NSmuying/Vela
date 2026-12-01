# ============================================================
#  Vela 一键发布（在你自己电脑的 PowerShell 里运行，不要在本沙箱里跑）
#
#  用法：
#    powershell -ExecutionPolicy Bypass -File tools\publish.ps1
#    powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -Repo "你的用户名/vela"
#
#  它会：检查版本 → 打包 → 提交 → 打 tag → 推送 tag
#  推送时会弹出 GitHub 登录窗口（第一次会要求浏览器授权，之后自动记住）
# ============================================================
param(
    [string]$Repo = "",
    [switch]$SkipPackage
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root

function Say($t) { Write-Host ""; Write-Host "== $t" -ForegroundColor Cyan }

# ---------- 1. 版本 ----------
Say "读取版本"
$brand = Get-Content "client\Vela.Brand.cs" -Raw -Encoding UTF8
if ($brand -notmatch 'Version\s*=\s*"([^"]+)"') { throw "读不到 client\Vela.Brand.cs 里的 Version" }
$ver = $Matches[1]
Write-Host "  客户端版本 : $ver"

$srv = Get-Content "server\vela_server.py" -Raw -Encoding UTF8
if ($srv -match 'VERSION\s*=\s*"([^"]+)"') {
    Write-Host "  服务端版本 : $($Matches[1])"
    if ($Matches[1] -ne $ver) { throw "客户端与服务端版本号不一致，请先统一" }
}

# ---------- 2. 仓库地址 ----------
if ($brand -match 'RepoUrl\s*=\s*"https://github\.com/([^"/]+/[^"/]+)"') { $repoFromBrand = $Matches[1] } else { $repoFromBrand = "" }
if ($Repo -eq "") { $Repo = $repoFromBrand }
if ($Repo -eq "" -or $Repo -like "YOURNAME*") {
    Write-Host ""
    Write-Host "  !! 还没有设置仓库地址。" -ForegroundColor Yellow
    Write-Host "     请把 client\Vela.Brand.cs 里的三处地址改成你的仓库，例如：" -ForegroundColor Yellow
    Write-Host "       https://github.com/zhangsan/vela" -ForegroundColor Yellow
    Write-Host "     或者直接带参数运行： -Repo ""zhangsan/vela""" -ForegroundColor Yellow
    exit 1
}
Write-Host "  仓库       : $Repo"

# ---------- 3. 打包 ----------
if (-not $SkipPackage) {
    Say "打包"
    & powershell -NoProfile -ExecutionPolicy Bypass -File "tools\package.ps1"
    if ($LASTEXITCODE -ne 0) { throw "打包失败" }
}

# ---------- 4. 提交 ----------
Say "提交代码"
$remote = "https://github.com/$Repo.git"
git remote remove origin 2>$null
git remote add origin $remote
git add -A
$pending = git status --porcelain
if ($pending) {
    git commit -m "Vela $ver" | Out-Host
} else {
    Write-Host "  没有新改动"
}

# ---------- 5. tag ----------
Say "打标签 v$ver"
if (git tag --list "v$ver") { git tag -d "v$ver" | Out-Host }
git tag -a "v$ver" -m "Vela $ver"

# ---------- 6. 推送 ----------
Say "推送到 GitHub（会弹出登录窗口）"
git push -u origin main
if ($LASTEXITCODE -ne 0) { throw "推送 main 失败：先在 GitHub 上创建空仓库 $Repo（不要勾选 README/LICENSE）" }
git push origin "v$ver"
if ($LASTEXITCODE -ne 0) { throw "推送 tag 失败" }

Say "完成"
Write-Host "  仓库主页 : https://github.com/$Repo"
Write-Host "  Actions  : https://github.com/$Repo/actions   （在这里看自动构建进度）"
Write-Host "  发布页   : https://github.com/$Repo/releases/tag/v$ver"
Write-Host ""
Write-Host "  tag 推送后，GitHub Actions 会自动构建并上传："
Write-Host "    Vela-win64.zip / Vela-server.zip / SHA256SUMS.txt / update.json"
Write-Host "  构建完成后，客户端「检查更新」就能看到新版本。"
