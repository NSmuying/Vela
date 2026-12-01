@echo off
chcp 65001 >nul
setlocal

echo ============================================================
echo  Vela - 解除文件锁定（去掉"来自 Internet"标记）
echo ============================================================
echo.
echo 说明：从网页或聊天软件下载的压缩包，Windows 会给它打上
echo       "来自 Internet" 标记。带着这个标记运行，会更容易
echo       触发安全提示。这个脚本把当前目录下所有文件的标记去掉。
echo.

set "HERE=%~dp0"
cd /d "%HERE%.."

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$n = 0; Get-ChildItem -LiteralPath '.' -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { try { Unblock-File -LiteralPath $_.FullName -ErrorAction Stop; $n++ } catch {} }; Write-Host ('已处理 ' + $n + ' 个文件')"

echo.
echo 完成。现在可以直接双击 Vela.exe 使用。
echo.
pause
