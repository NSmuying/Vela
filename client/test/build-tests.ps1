# 编译客户端测试程序（本机与 CI 共用）
# 用法： powershell -NoProfile -ExecutionPolicy Bypass -File client\test\build-tests.ps1

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$client = Split-Path -Parent $here

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "找不到 csc.exe（需要 .NET Framework 4.x）"
}

$src = @(
    (Join-Path $client "Vela.Brand.cs"),
    (Join-Path $client "Vela.Core.cs"),
    (Join-Path $client "Vela.Update.cs"),
    (Join-Path $client "Vela.Versions.cs"),
    (Join-Path $client "Vela.UpdateForm.cs"),
    (Join-Path $client "Vela.Transfer.cs"),
    (Join-Path $client "Vela.UI.cs")
)
$ref = "/reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll"

Write-Host "--- 编译鲁棒性自测 ---"
$out = Join-Path $client "robust_selftest.exe"
$a = @("/nologo", "/target:exe", "/optimize+", "/codepage:65001", "/main:Vela.RobustSelfTest",
       "/out:$out", $ref) + $src + @((Join-Path $here "robust_selftest.cs"))
$res = & $csc @a 2>&1
if ($LASTEXITCODE -ne 0) { $res | Write-Host; throw "robust_selftest 编译失败" }
Write-Host "  robust_selftest.exe  OK"
Write-Host "OK"
