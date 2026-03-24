# Structor Installer - Double-click INSTALL.bat or right-click -> Run with PowerShell

$Host.UI.RawUI.WindowTitle = "Structor Installer"

try {

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Structor AI Assistant - Installer" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------------------
# Configuration
#   .addin file → root of Addins (Revit only scans root level)
#   DLLs        → Structor subfolder (clean, all in one place)
# ---------------------------------------------------------------------------
$addinBaseDir = "$env:APPDATA\Autodesk\Revit\Addins\2026"
$installDir   = "$addinBaseDir\Structor"
$settingsDir  = "$env:APPDATA\Structor"

# Find script directory
$scriptDir = $null
if ($PSScriptRoot) {
    $scriptDir = $PSScriptRoot
} elseif ($MyInvocation.MyCommand.Path) {
    $scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
} else {
    $scriptDir = Get-Location
}

# ---------------------------------------------------------------------------
# Verify DLL exists in package
# ---------------------------------------------------------------------------
$dllPath = Join-Path $scriptDir "Structor.dll"
if (-not (Test-Path $dllPath)) {
    Write-Host "ERROR: Structor.dll not found!" -ForegroundColor Red
    Write-Host "Make sure all files are in the same folder as this script." -ForegroundColor Yellow
    Read-Host "Press Enter to exit"
    exit 1
}

# Get version from DLL
try {
    $dllVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($dllPath).FileVersion
} catch { $dllVersion = $null }
if (-not $dllVersion) { $dllVersion = "1.0.0" }
Write-Host "Version: $dllVersion" -ForegroundColor Gray
Write-Host ""

# ---------------------------------------------------------------------------
# Check for Revit 2026
# ---------------------------------------------------------------------------
if (-not (Test-Path $addinBaseDir)) {
    Write-Host "WARNING: Revit 2026 addins folder not found!" -ForegroundColor Yellow
    Write-Host "Expected: $addinBaseDir" -ForegroundColor Yellow
    $create = Read-Host "Create it anyway? (y/n)"
    if ($create -ne "y") {
        Write-Host "Installation cancelled." -ForegroundColor Red
        Read-Host "Press Enter to exit"
        exit 1
    }
}

# ---------------------------------------------------------------------------
# Check if Revit is running
# ---------------------------------------------------------------------------
$revitProcess = Get-Process -Name "Revit" -ErrorAction SilentlyContinue
if ($revitProcess) {
    Write-Host "WARNING: Revit is currently running!" -ForegroundColor Yellow
    Write-Host "Please close Revit before installing." -ForegroundColor Yellow
    Write-Host ""
    $proceed = Read-Host "Continue anyway? (y/n)"
    if ($proceed -ne "y") {
        Write-Host "Installation cancelled." -ForegroundColor Red
        Read-Host "Press Enter to exit"
        exit 1
    }
}

Write-Host "Installing Structor..." -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------------------
# Step 1: Create install directory & copy DLLs
# ---------------------------------------------------------------------------
Write-Host "[1/3] Copying files to Structor folder..." -ForegroundColor White
New-Item -ItemType Directory -Force -Path $installDir | Out-Null

$filesToCopy = @(
    "Structor.dll"
)

foreach ($file in $filesToCopy) {
    $src = Join-Path $scriptDir $file
    if (Test-Path $src) {
        Copy-Item $src -Destination $installDir -Force
        Write-Host "      + $file" -ForegroundColor Green
    } else {
        Write-Host "      - $file (not found, skipping)" -ForegroundColor Gray
    }
}

Write-Host "      Folder: $installDir" -ForegroundColor Gray

# ---------------------------------------------------------------------------
# Step 2: Create .addin manifest at Addins ROOT (Revit only scans root level)
# ---------------------------------------------------------------------------
Write-Host "[2/3] Creating Revit add-in manifest..." -ForegroundColor White

$addinContent = @"
<?xml version="1.0" encoding="utf-8"?>
<RevitAddIns>
  <!-- Main Application Entry Point -->
  <AddIn Type="Application">
    <Name>Structor</Name>
    <Assembly>$installDir\Structor.dll</Assembly>
    <AddInId>F8A3B2C1-D4E5-6F78-9A0B-1C2D3E4F5A6B</AddInId>
    <FullClassName>Structor.StructorApplication</FullClassName>
    <VendorId>Structor</VendorId>
    <VendorDescription>Structor AI Assistant for Revit</VendorDescription>
  </AddIn>

  <!-- Toggle Command (for keyboard shortcut binding) -->
  <AddIn Type="Command">
    <Name>Toggle Structor Chat</Name>
    <Assembly>$installDir\Structor.dll</Assembly>
    <AddInId>F8A3B2C1-D4E5-6F78-9A0B-1C2D3E4F5A7C</AddInId>
    <FullClassName>Structor.ToggleChatPaneCommand</FullClassName>
    <VendorId>Structor</VendorId>
    <Text>Toggle Structor Chat</Text>
    <Description>Show or hide the Structor AI assistant panel</Description>
    <VisibilityMode>AlwaysVisible</VisibilityMode>
  </AddIn>
</RevitAddIns>
"@

$addinFilePath = "$addinBaseDir\Structor.addin"
$addinContent | Out-File $addinFilePath -Encoding UTF8
Write-Host "      + Structor.addin (at Addins root)" -ForegroundColor Green
Write-Host "      Path: $addinFilePath" -ForegroundColor Gray

# ---------------------------------------------------------------------------
# Step 3: Create default settings (only if not already present - preserve logins)
# ---------------------------------------------------------------------------
Write-Host "[3/3] Settings..." -ForegroundColor White

$settingsFile = "$settingsDir\settings.json"
if (-not (Test-Path $settingsFile)) {
    New-Item -ItemType Directory -Force -Path $settingsDir | Out-Null

    $settingsContent = @"
{
  "CloudApiUrl": "https://structor-server-826392128066.us-central1.run.app",
  "FirebaseApiKey": "AIzaSyBRaHNAj4uygHYYMfW06RPuobZhJ-RqtdM",
  "FirebaseProjectId": "structor-10d26",
  "FirebaseAuthDomain": "structor-10d26.firebaseapp.com",
  "FirebaseStorageBucket": "structor-10d26.firebasestorage.app",
  "FirebaseMessagingSenderId": "826392128066",
  "FirebaseAppId": "1:826392128066:web:a249e9b24eab5cba45dbdb",
  "FirebaseMeasurementId": "G-WWXRE0LS6Z",
  "FirebaseIdToken": "",
  "FirebaseRefreshToken": "",
  "FirebaseUserId": "",
  "FirebaseEmail": "",
  "PreferredLanguage": "he",
  "RequestTimeoutSeconds": 300,
  "UseAgenticMode": true
}
"@

    $settingsContent | Out-File $settingsFile -Encoding UTF8
    Write-Host "      Created default settings" -ForegroundColor Green
} else {
    Write-Host "      Settings already exist (preserved)" -ForegroundColor Gray
}

# ---------------------------------------------------------------------------
# Done
# ---------------------------------------------------------------------------
Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  Installation Complete!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "Next steps:" -ForegroundColor Yellow
Write-Host "  1. Open Revit 2026" -ForegroundColor White
Write-Host "  2. Go to the Add-Ins tab" -ForegroundColor White
Write-Host "  3. Click 'Chat Panel' under Structor" -ForegroundColor White
Write-Host "  4. Login with your email and password" -ForegroundColor White
Write-Host ""
Write-Host "Files installed:" -ForegroundColor Gray
Write-Host "  Manifest:  $addinFilePath" -ForegroundColor Gray
Write-Host "  Program:   $installDir\" -ForegroundColor Gray
Write-Host "  Settings:  $settingsDir\settings.json" -ForegroundColor Gray
Write-Host ""
Read-Host "Press Enter to exit"

} catch {
    Write-Host ""
    Write-Host "========================================" -ForegroundColor Red
    Write-Host "  ERROR OCCURRED" -ForegroundColor Red
    Write-Host "========================================" -ForegroundColor Red
    Write-Host ""
    Write-Host $_.Exception.Message -ForegroundColor Red
    Write-Host ""
    Write-Host "Full error:" -ForegroundColor Yellow
    Write-Host $_.ToString() -ForegroundColor Gray
    Write-Host ""
    Read-Host "Press Enter to exit"
}
