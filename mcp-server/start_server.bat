@echo off
echo ========================================
echo  Revit AI Assistant - MCP Server
echo ========================================
echo.

:: Check if Python is installed
python --version >nul 2>&1
if %errorlevel% neq 0 (
    echo ERROR: Python is not installed or not in PATH
    echo Please install Python 3.9+ from https://www.python.org/
    pause
    exit /b 1
)

echo Python found!
echo.

:: Check if virtual environment exists
if not exist "venv\" (
    echo Creating virtual environment...
    python -m venv venv
    echo.
)

:: Activate virtual environment
echo Activating virtual environment...
call venv\Scripts\activate.bat
echo.

:: Install/Update dependencies
echo Installing dependencies...
pip install -r requirements.txt --quiet
echo.

:: Start the server
echo ========================================
echo  Starting MCP Server on localhost:8765
echo ========================================
echo.
echo Press Ctrl+C to stop the server
echo.

python websocket_server.py
