@echo off
color 0A
title BuildEd - Rebuild and Run

echo ========================================
echo  BuildEd - Rebuild and Run
echo ========================================
echo.

:: Close Revit if running
echo [1/4] Closing Revit (if running)...
tasklist /FI "IMAGENAME eq Revit.exe" 2^>NUL | find /I /N "Revit.exe"^>NUL
if "%ERRORLEVEL%"=="0" (
    echo     Revit is running - closing it...
    taskkill /F /IM Revit.exe >nul 2>&1
    timeout /t 2 /nobreak >nul
    echo     Done!
) else (
    echo     Revit is not running
)
echo.

:: Build the project
echo [2/4] Building C# project...
dotnet build RevitGeminiChat_NET8.csproj --configuration Debug --verbosity quiet
if %errorlevel% neq 0 (
    color 0C
    echo     ERROR: Build failed!
    pause
    exit /b 1
)
echo     Build succeeded!
echo.

:: Check if Python server is running
echo [3/4] Checking Python MCP server...
netstat -an | findstr ":8765" >nul 2>&1
if %errorlevel% equ 0 (
    echo     MCP server is already running on port 8765
) else (
    echo     Starting MCP server...
    cd mcp-server
    start "BuildEd MCP Server" cmd /k "python websocket_server.py"
    cd ..
    timeout /t 3 /nobreak >nul
)
echo.

:: Instructions
echo [4/4] Ready to test!
echo.
echo ========================================
echo  Next Steps:
echo ========================================
echo.
echo 1. Open Revit 2026
echo 2. Go to Add-Ins tab
echo 3. Click "BuildEd - AI Assistant"
echo 4. Start chatting!
echo.
echo Features:
echo  - Hebrew RTL support (automatic)
echo  - Fixed Gemini API errors
echo  - BuildEd branding
echo.
echo ========================================
echo.
pause
