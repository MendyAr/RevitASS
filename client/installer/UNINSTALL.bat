@echo off
title Structor Uninstaller
echo.
echo Starting Structor Uninstaller...
echo.
powershell -ExecutionPolicy Bypass -File "%~dp0Uninstall-Structor.ps1"
pause
