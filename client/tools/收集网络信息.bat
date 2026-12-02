@echo off
chcp 65001 >nul
setlocal
set OUT=%~dp0vela-netinfo.txt

echo 正在收集网络信息，请稍候...
(
  echo ==== Vela 网络信息 ====
  ver
  echo.
  echo ---- 1. 全部网卡地址 ----
  ipconfig /all
  echo.
  echo ---- 2. 含 192.168.4 的地址 ----
  ipconfig
  echo.
  echo ---- 3. netsh 接口列表 ----
  netsh interface ipv4 show interfaces
  echo.
  echo ---- 4. netsh 地址配置 ----
  netsh interface ipv4 show addresses
  echo.
  echo ---- 5. ARP 表 ----
  arp -a
  echo.
  echo ---- 6. 到 192.168.4.0/24 的路由 ----
  route print
  echo.
  echo ---- 7. Vela 进程 ----
  tasklist /FI "IMAGENAME eq Vela.exe"
  echo.
  echo ---- 8. 当前用户与提权状态 ----
  whoami /groups | findstr /C:"High Mandatory" /C:"System Mandatory"
) > "%OUT%" 2>&1

echo.
echo 已保存到：%OUT%
echo 请把这个文件发给对方（或直接截图内容）。
start "" notepad "%OUT%"
