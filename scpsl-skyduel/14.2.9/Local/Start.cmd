@echo off
setlocal
title SkyDuel - Start
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Server.ps1" -Action Start
set "rc=%ERRORLEVEL%"
echo.
pause
exit /b %rc%
