# 非管理员测试包：与正式构建同源，只把清单换成 asInvoker，输出到 dist-noadmin（dist 会被正式打包清空，不能放那里）
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'client\build.ps1') -NoAdmin
if (-not (Test-Path (Join-Path $root 'client\Vela-noadmin.exe'))) { throw 'Vela-noadmin.exe 未生成' }
$ver = (Select-String -Path (Join-Path $root 'client\Vela.Brand.cs') -Pattern 'Version\s*=\s*"([^"]+)"').Matches[0].Groups[1].Value
$outDir = Join-Path $root 'dist-noadmin'
$stage = Join-Path $outDir "Vela-noadmin-$ver"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item (Join-Path $root 'client\Vela-noadmin.exe') (Join-Path $stage 'Vela-noadmin.exe')
$zip = Join-Path $outDir "Vela-noadmin-$ver.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Write-Host ("非管理员测试包: " + $zip)
