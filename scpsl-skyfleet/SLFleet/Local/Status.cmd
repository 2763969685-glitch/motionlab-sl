@echo off
setlocal
title SkyFleet - Status
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Server.ps1" -Action Status
set "rc=%ERRORLEVEL%"
echo.
pause
exit /b %rc%
