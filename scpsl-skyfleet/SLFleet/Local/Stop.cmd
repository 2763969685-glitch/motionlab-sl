@echo off
setlocal
title SkyFleet - Stop
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Server.ps1" -Action Stop
set "rc=%ERRORLEVEL%"
echo.
pause
exit /b %rc%
