# 安装虚拟网卡（会先检测，已经装过就直接跳过，不会重复安装）
#
# 用法：
#   右键「以管理员身份运行」，或者双击同目录下的「安装虚拟网卡.bat」
#
param(
    [switch]$Force   # -Force 时即使检测到也重新安装
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $p  = New-Object Security.Principal.WindowsPrincipal($id)
    return $p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Get-TapAdapters {
    $list = @()
    foreach ($key in @(
        'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4D36E972-E325-11CE-BFC1-08002BE10318}'
    )) {
        if (-not (Test-Path $key)) { continue }
        Get-ChildItem $key -ErrorAction SilentlyContinue | ForEach-Object {
            $p = $_.PSPath
            $cid = (Get-ItemProperty -Path $p -Name ComponentId -ErrorAction SilentlyContinue).ComponentId
            $desc = (Get-ItemProperty -Path $p -Name DriverDesc -ErrorAction SilentlyContinue).DriverDesc
            if ($cid -eq 'tap0901' -or ($desc -and $desc -like '*TAP-Windows*')) {
                $name = (Get-ItemProperty -Path (Join-Path $p 'Connection') -Name Name -ErrorAction SilentlyContinue).Name
                $list += [pscustomobject]@{ Desc = $desc; ComponentId = $cid; Name = $name }
            }
        }
    }
    return $list
}

Write-Host '========================================'
Write-Host '  Vela 虚拟网卡安装助手'
Write-Host '========================================'
Write-Host ''

$found = Get-TapAdapters
if ($found.Count -gt 0 -and -not $Force) {
    Write-Host '[已安装] 检测到你已经有虚拟网卡，不需要重复安装：' -ForegroundColor Green
    $found | ForEach-Object {
        Write-Host ('    · {0}  ({1})' -f $_.Name, $_.Desc)
    }
    Write-Host ''
    Write-Host '现在直接打开 Vela.exe 即可，首页会显示绿色「已就绪」。' -ForegroundColor Green
    Write-Host ''
    Write-Host '（如果你确定要重新安装，请加 -Force 参数）'
    Write-Host ''
    Start-Sleep -Seconds 3
    exit 0
}

if (-not (Test-Admin)) {
    Write-Host '[需要权限] 安装驱动需要管理员权限，正在请求提权…' -ForegroundColor Yellow
    try {
        Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList @(
            '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $MyInvocation.MyCommand.Path + '"')
        ) | Out-Null
    } catch {
        Write-Host '提权被拒绝。请右键这个脚本 →「以管理员身份运行」。' -ForegroundColor Red
        Read-Host '按回车退出'
    }
    exit 0
}

$installer = Join-Path $root 'driver\tap-windows-9.21.2.exe'
if (-not (Test-Path $installer)) {
    $installer = Join-Path $here 'tap-windows-9.21.2.exe'
}
if (-not (Test-Path $installer)) {
    Write-Host '[找不到] 没有找到 tap-windows-9.21.2.exe' -ForegroundColor Red
    Write-Host '请确认它和本脚本一起放在压缩包解压后的 driver 文件夹里。'
    Read-Host '按回车退出'
    exit 1
}

Write-Host '[安装中] 正在调用驱动安装程序，请在弹出的窗口里一路点 Next / 安装…'
Write-Host "         文件：$installer"
Write-Host ''
$proc = Start-Process -FilePath $installer -PassThru -Wait
Write-Host ('安装程序已退出（退出码 {0}）' -f $proc.ExitCode)
Write-Host ''

# 驱动装完需要几秒注册设备，等一会儿再检测
for ($i = 0; $i -lt 10; $i++) {
    $found = Get-TapAdapters
    if ($found.Count -gt 0) { break }
    Start-Sleep -Seconds 1
}

Write-Host '----------------------------------------'
if ($found.Count -gt 0) {
    Write-Host '[成功] 虚拟网卡已就绪：' -ForegroundColor Green
    $found | ForEach-Object { Write-Host ('    · {0}  ({1})' -f $_.Name, $_.Desc) }
    Write-Host ''
    Write-Host '接下来：打开 Vela.exe → 首页应显示绿色「已就绪」→ 去「连接」页填信息。'
} else {
    Write-Host '[未检测到] 安装可能没完成。请试：' -ForegroundColor Yellow
    Write-Host '  1. 确认安装窗口里点了“安装/Install”并走完全部步骤'
    Write-Host '  2. 重启电脑后再打开 Vela 看首页状态'
    Write-Host '  3. 仍然不行就在 Vela 的「诊断」页点“开始自检”，把结果发出来'
}
Write-Host '----------------------------------------'
Read-Host '按回车退出'
