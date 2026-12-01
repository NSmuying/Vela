# Vela client build script (Windows PowerShell 5.1 compatible)
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $here

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'Cannot find csc.exe (needs .NET Framework 4.x)' }

$src = 'Vela.Brand.cs', 'Vela.Core.cs', 'Vela.Update.cs', 'Vela.Versions.cs', 'Vela.UpdateForm.cs', 'Vela.Transfer.cs', 'Vela.Servers.cs', 'Vela.ServersDialog.cs', 'Vela.Help.cs', 'Vela.UI.cs'
$ref = '/reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll'

# 若上一次的 exe 还开着（客户端正在运行），先改名让出句柄，编译完再清理
function Release-Exe([string]$path) {
    if (-not (Test-Path $path)) { return $false }
    try {
        [System.IO.File]::Open($path, 'Open', 'ReadWrite', 'None').Close()
        return $false
    } catch {
        $old = "$path.old"
        if (Test-Path $old) { Remove-Item $old -Force -ErrorAction SilentlyContinue }
        Move-Item $path $old -Force
        Write-Host "  (运行中的 $([System.IO.Path]::GetFileName($path)) 已让出句柄，编译后清理)"
        return $true
    }
}

$stale = Release-Exe (Join-Path $here 'Vela.exe')

Write-Host '--- building Vela.exe ---'
$iconArg = @()
if (Test-Path (Join-Path $PWD 'app.ico')) { $iconArg = @('/win32icon:app.ico') }

& $csc /nologo /target:winexe /optimize+ /codepage:65001 /platform:anycpu /win32manifest:app.manifest "/out:Vela.exe" $iconArg $ref $src
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

if ($stale) { Remove-Item (Join-Path $here 'Vela.exe.old') -Force -ErrorAction SilentlyContinue }

Write-Host '--- building tests ---'
& $csc /nologo /target:exe /optimize+ /codepage:65001 "/out:link_selftest.exe" '/reference:System.dll,System.Core.dll' 'Vela.Core.cs' 'test\link_selftest.cs'
& $csc /nologo /target:exe /optimize+ /codepage:65001 "/out:interop2.exe" '/reference:System.dll,System.Core.dll' 'Vela.Core.cs' 'test\interop2.cs'
& $csc /nologo /target:exe /optimize+ /codepage:65001 /main:Vela.HitTest "/out:hit_test.exe" $ref $src 'test\hit_test.cs'

Get-Item 'Vela.exe', 'link_selftest.exe', 'interop2.exe' | Select-Object Name, Length | Format-Table -AutoSize
Write-Host 'OK'
