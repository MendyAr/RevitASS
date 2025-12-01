@echo off
color 0A
title Revit AI Assistant - Quick Start

echo ========================================
echo  Revit AI Assistant - Quick Start
echo ========================================
echo.
echo This script will:
echo 1. Check prerequisites
echo 2. Build the Revit plugin
echo 3. Start the MCP server
echo.
pause

:: Check Python
echo [1/4] Checking Python installation...
python --version >nul 2>&1
if %errorlevel% neq 0 (
    color 0C
    echo ERROR: Python is not installed!
    echo Please install Python 3.9+ from https://www.python.org/
    pause
    exit /b 1
)
echo    OK: Python found
echo.

:: Check .NET SDK
echo [2/4] Checking .NET SDK...
dotnet --version >nul 2>&1
if %errorlevel% neq 0 (
    color 0C
    echo ERROR: .NET SDK is not installed!
    echo Please install .NET 8 SDK from https://dotnet.microsoft.com/download
    pause
    exit /b 1
)
echo    OK: .NET SDK found
echo.

:: Check if Revit is running
echo [3/4] Checking if Revit is running...
tasklist /FI "IMAGENAME eq Revit.exe" 2>NUL | find /I /N "Revit.exe">NUL
if %errorlevel% equ 0 (
    color 0E
    echo WARNING: Revit is currently running!
    echo Please close Revit before building the plugin.
    echo.
    echo Press any key to continue anyway (may fail)
    echo or close this window to exit.
    pause
)
echo    OK: Revit is not running
echo.

:: Build plugin
echo [4/4] Building Revit plugin...
dotnet build RevitGeminiChat_NET8.csproj --configuration Debug >nul 2>&1
if %errorlevel% neq 0 (
    color 0C
    echo ERROR: Build failed!
    echo Try closing Revit and running again.
    echo.
    echo Full error details:
    dotnet build RevitGeminiChat_NET8.csproj --configuration Debug
    pause
    exit /b 1
)
echo    OK: Plugin built successfully
echo.

:: Success message
color 0A
echo ========================================
echo  Build Successful!
echo ========================================
echo.
echo Next steps:
echo.
echo 1. Start the MCP server:
echo    ^> cd mcp-server
echo    ^> start_server.bat
echo.
echo 2. Open Revit 2026
echo.
echo 3. Click Add-Ins ^> Revit Gemini Chat
echo.
echo ========================================
echo.
echo Would you like to start the MCP server now?
echo Press Y to start, or any other key to exit
echo.

choice /C YN /N /M "Start MCP server? (Y/N): "
if %errorlevel% equ 1 (
    echo.
    echo Starting MCP server...
    cd mcp-server
    call start_server.bat
) else (
    echo.
    echo Exiting. Remember to start the MCP server manually!
    timeout /t 3
)
