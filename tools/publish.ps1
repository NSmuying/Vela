# ============================================================
#  Vela 一键发布（在你自己的电脑上运行，不要在本沙箱里跑）
#
#  用法：
#    powershell -ExecutionPolicy Bypass -File tools\publish.ps1
#    powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -Repo "你的用户名/vela"
#    powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -SkipPackage
#
#  前置条件：GitHub 上已经存在一个空仓库（不要勾 README / LICENSE / .gitignore）
#  首次推送会弹出 GitHub 登录窗口；若弹不出，请用 PAT 方式（见文末提示）
# ============================================================
param(
    [string]$Repo = "",
    [switch]$SkipPackage,
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root

function Say($t) { Write-Host ""; Write-Host "== $t" -ForegroundColor Cyan }
function Warn($t) { Write-Host "  $t" -ForegroundColor Yellow }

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
    Warn "还没有设置仓库地址。"
    Warn "请把 client\Vela.Brand.cs 里的三处地址改成你的仓库，例如 https://github.com/zhangsan/vela"
    Warn "或者直接带参数运行： -Repo ""zhangsan/vela"""
    exit 1
}
Write-Host "  仓库       : $Repo"
$remote = "https://github.com/$Repo.git"

# ---------- 3. 仓库是否存在（提前检查，免得打包白做） ----------
Say "检查仓库是否已创建"
$probe = & git ls-remote $remote 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) {
    Warn "远端仓库还不存在（或没有访问权限）：$remote"
    Warn ""
    Warn "请先在浏览器里创建空仓库（30 秒）："
    Warn "  1. 打开 https://github.com/new"
    Warn "  2. Repository name 填：vela"
    Warn "  3. 选 Public（想私有也行，但别人就下载不到 Releases）"
    Warn "  4. 下面的 Add a README / Add .gitignore / Choose a license 全部【不要勾】"
    Warn "  5. 点 Create repository"
    Warn ""
    Warn "建好后重新运行本脚本即可（打包会被跳过，直接推送）。"
    exit 2
}
Write-Host "  仓库存在，可以推送" -ForegroundColor Green

# ---------- 4. 打包 ----------
if (-not $SkipPackage) {
    Say "打包"
    & powershell -NoProfile -ExecutionPolicy Bypass -File "tools\package.ps1"
    if ($LASTEXITCODE -ne 0) { throw "打包失败" }
}

# ---------- 5. 提交 ----------
Say "提交代码"
git remote remove origin 2>$null
git remote add origin $remote
git branch -M main 2>$null
git add -A
$pending = git status --porcelain
if ($pending) {
    git commit -m "Vela $ver" | Out-Host
} else {
    Write-Host "  没有新改动"
}

# ---------- 6. tag ----------
Say "打标签 v$ver"
if (git tag --list "v$ver") {
    if (-not $Force) {
        Warn "本地已存在 tag v$ver（可能上次推送到一半失败）。"
        Warn "如果只是想重推，加 -Force 参数；或手动执行： git tag -d v$ver"
        exit 3
    }
    git tag -d "v$ver" | Out-Host
}
git tag -a "v$ver" -m "Vela $ver"

# ---------- 7. 推送 ----------
Say "推送到 GitHub（第一次会弹出登录窗口）"
git push -u origin main
if ($LASTEXITCODE -ne 0) {
    Warn "推送 main 失败。最常见三种原因："
    Warn "  1. 仓库还不存在 → 打开 https://github.com/new 建一个空仓库"
    Warn "  2. 登录没成功 → 弹窗被关掉了，重跑本脚本，或在弹窗里点「Sign in with your browser」"
    Warn "  3. 账号密码方式已停用 → 用 PAT："
    Warn "     https://github.com/settings/tokens → Generate new token (classic) → 勾 repo → 复制"
    Warn "     git remote set-url origin https://<你的用户名>:<PAT>@github.com/$Repo.git"
    exit 4
}
if ($Force) {
    # 远端可能已有同名 tag（上次跑失败/重发同版本），强制覆盖
    git push --force origin "v$ver"
} else {
    git push origin "v$ver"
}
if ($LASTEXITCODE -ne 0) { throw "推送 tag 失败" }

Say "完成"
Write-Host "  仓库主页 : https://github.com/$Repo"
Write-Host "  Actions  : https://github.com/$Repo/actions   （在这里看自动构建进度）"
Write-Host "  发布页   : https://github.com/$Repo/releases/tag/v$ver"
Write-Host ""
Write-Host "  tag 推送后，GitHub Actions 会自动构建并上传："
Write-Host "    Vela-win64.zip / Vela-server.zip / SHA256SUMS.txt / update.json"
Write-Host "  构建完成后，客户端「检查更新」就能看到新版本。"
