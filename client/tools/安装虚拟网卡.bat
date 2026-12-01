@echo off
chcp 65001 >nul
title Vela 虚拟网卡安装助手
echo.
echo   正在检查是否已经装过虚拟网卡（装了就不会重复装）...
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0安装虚拟网卡.ps1" %*
