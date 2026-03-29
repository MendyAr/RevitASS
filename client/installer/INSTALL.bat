@echo off
title Structor Installer
echo.
echo Starting Structor Installer...
echo.
powershell -ExecutionPolicy Bypass -File "%~dp0Install-Structor.ps1"
if %errorlevel% neq 0 (
    echo.
    echo Installation may have failed. Check the error above.
    echo.
)
pause
