# Build the client test binaries (used locally and by CI).
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File client\test\build-tests.ps1

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$client = Split-Path -Parent $here

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found (.NET Framework 4.x is required)"
}

$src = @(
    (Join-Path $client "Vela.Brand.cs"),
    (Join-Path $client "Vela.Core.cs"),
    (Join-Path $client "Vela.Update.cs"),
    (Join-Path $client "Vela.Versions.cs"),
    (Join-Path $client "Vela.UpdateForm.cs"),
    (Join-Path $client "Vela.Transfer.cs"),
    (Join-Path $client "Vela.Servers.cs"),
    (Join-Path $client "Vela.ServersDialog.cs"),
(Join-Path $client "Vela.Help.cs"),
    (Join-Path $client "Vela.UI.cs")
)
$ref = "/reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll"

Write-Host "--- building robust_selftest ---"
$out = Join-Path $client "robust_selftest.exe"
$a = @("/nologo", "/target:exe", "/optimize+", "/codepage:65001", "/main:Vela.RobustSelfTest",
       "/out:$out", $ref) + $src + @((Join-Path $here "robust_selftest.cs"))
$res = & $csc @a 2>&1
if ($LASTEXITCODE -ne 0) { $res | Write-Host; throw "robust_selftest build failed" }
Write-Host "  robust_selftest.exe  OK"

Write-Host "--- building hit_test ---"
$out2 = Join-Path $client "hit_test.exe"
$b = @("/nologo", "/target:exe", "/optimize+", "/codepage:65001", "/main:Vela.HitTest",
       "/out:$out2", $ref) + $src + @((Join-Path $here "hit_test.cs"))
$res2 = & $csc @b 2>&1
if ($LASTEXITCODE -ne 0) { $res2 | Write-Host; throw "hit_test build failed" }
Write-Host "  hit_test.exe  OK"

Write-Host "OK"
