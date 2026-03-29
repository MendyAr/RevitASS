<#
.SYNOPSIS
    Uninstalls Structor AI Assistant for Revit 2026

.DESCRIPTION
    Removes the Structor folder from Revit Addins, the .addin manifest,
    and optionally removes settings.
    Just right-click -> Run with PowerShell, or use UNINSTALL.bat
#>

$Host.UI.RawUI.WindowTitle = "Structor Uninstaller"
$ErrorActionPreference = "Stop"

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Structor AI Assistant - Uninstaller" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Paths
$addinFile    = "$env:APPDATA\Autodesk\Revit\Addins\2026\Structor.addin"
$installDir   = "$env:APPDATA\Autodesk\Revit\Addins\2026\Structor"
$settingsDir  = "$env:APPDATA\Structor"

Write-Host "This will remove Structor from your system." -ForegroundColor Yellow
Write-Host ""
$confirm = Read-Host "Are you sure you want to uninstall? (y/n)"
if ($confirm -ne "y") {
    Write-Host "Uninstall cancelled." -ForegroundColor Gray
    Read-Host "Press Enter to exit"
    exit 0
}

# Check if Revit is running
$revitProcess = Get-Process -Name "Revit" -ErrorAction SilentlyContinue
if ($revitProcess) {
    Write-Host ""
    Write-Host "WARNING: Revit is currently running!" -ForegroundColor Yellow
    Write-Host "Please close Revit first to ensure files can be removed." -ForegroundColor Yellow
    $proceed = Read-Host "Continue anyway? (y/n)"
    if ($proceed -ne "y") {
        Write-Host "Uninstall cancelled." -ForegroundColor Red
        Read-Host "Press Enter to exit"
        exit 1
    }
}

Write-Host ""
Write-Host "Uninstalling Structor..." -ForegroundColor Cyan
Write-Host ""

# Step 1: Remove .addin manifest from Addins root
Write-Host "[1/3] Removing add-in manifest..." -ForegroundColor White
if (Test-Path $addinFile) {
    Remove-Item -Path $addinFile -Force
    Write-Host "      Removed: $addinFile" -ForegroundColor Green
} else {
    Write-Host "      Not found: $addinFile (skipped)" -ForegroundColor Gray
}

# Step 2: Remove Structor program folder
Write-Host "[2/3] Removing program files..." -ForegroundColor White
if (Test-Path $installDir) {
    Remove-Item -Path $installDir -Recurse -Force
    Write-Host "      Removed: $installDir" -ForegroundColor Green
} else {
    Write-Host "      Not found: $installDir (skipped)" -ForegroundColor Gray
}

# Step 3: Ask about settings
Write-Host "[3/3] Settings cleanup..." -ForegroundColor White
if (Test-Path $settingsDir) {
    Write-Host ""
    $removeSettings = Read-Host "      Remove settings and login data? (y/n)"
    if ($removeSettings -eq "y") {
        Remove-Item -Path $settingsDir -Recurse -Force
        Write-Host "      Removed: $settingsDir" -ForegroundColor Green
    } else {
        Write-Host "      Kept: $settingsDir" -ForegroundColor Gray
    }
} else {
    Write-Host "      No settings found (skipped)" -ForegroundColor Gray
}

Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  Uninstall Complete!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "Structor has been removed from your system." -ForegroundColor White
Write-Host ""
Read-Host "Press Enter to exit"
