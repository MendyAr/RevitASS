# ============================================================================
# Build-Package.ps1 - Builds Structor and packages it for distribution
# Usage: .\Build-Package.ps1
# ============================================================================

param(
    [switch]$SkipBuild,
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Structor - Build and Package" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------------------
# 1. Read version from AssemblyInfo.cs
# ---------------------------------------------------------------------------
$assemblyInfoPath = Join-Path $scriptDir "Properties\AssemblyInfo.cs"
$version = "1.0.0"
if (Test-Path $assemblyInfoPath) {
    $content = Get-Content $assemblyInfoPath -Raw
    if ($content -match 'AssemblyVersion\("(\d+\.\d+\.\d+)') {
        $version = $Matches[1]
    }
}
Write-Host "Version: $version" -ForegroundColor White

# ---------------------------------------------------------------------------
# 2. Build
# ---------------------------------------------------------------------------
if (-not $SkipBuild) {
    Write-Host ""
    Write-Host "[1/3] Building ($Configuration)..." -ForegroundColor Yellow

    $buildOutput = dotnet build "$scriptDir\Structor.csproj" -c $Configuration 2>$null
    $buildOutput | ForEach-Object {
        if ($_ -match "error") { Write-Host $_ -ForegroundColor Red }
        else { Write-Host $_ -ForegroundColor Gray }
    }

    if ($LASTEXITCODE -ne 0) {
        Write-Host "BUILD FAILED" -ForegroundColor Red
        exit 1
    }
    Write-Host "      Build succeeded." -ForegroundColor Green
} else {
    Write-Host "[1/3] Skipping build (using existing output)" -ForegroundColor Gray
}

$buildOutputDir = Join-Path $scriptDir "bin\$Configuration"

# ---------------------------------------------------------------------------
# 3. Prepare dist folder
# ---------------------------------------------------------------------------
Write-Host "[2/3] Packaging..." -ForegroundColor Yellow

$distDir = Join-Path $scriptDir "dist"
if (Test-Path $distDir) {
    Remove-Item $distDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

# Copy build output (just the DLL - Revit provides all dependencies at runtime)
$buildFiles = @(
    "Structor.dll"
)

foreach ($file in $buildFiles) {
    $src = Join-Path $buildOutputDir $file
    if (Test-Path $src) {
        Copy-Item $src -Destination $distDir
        $size = [math]::Round((Get-Item $src).Length / 1KB, 1)
        Write-Host "      + $file ($size KB)" -ForegroundColor Green
    } else {
        Write-Host "      ! $file not found in build output" -ForegroundColor Red
        exit 1
    }
}

# Copy installer scripts
$installerDir = Join-Path $scriptDir "installer"
$installerFiles = @(
    "Install-Structor.ps1",
    "Uninstall-Structor.ps1",
    "INSTALL.bat",
    "UNINSTALL.bat",
    "README.txt"
)

foreach ($file in $installerFiles) {
    $src = Join-Path $installerDir $file
    if (Test-Path $src) {
        Copy-Item $src -Destination $distDir
        Write-Host "      + $file" -ForegroundColor Green
    } else {
        Write-Host "      ! $file not found in installer/" -ForegroundColor Red
        exit 1
    }
}

# ---------------------------------------------------------------------------
# 4. Create ZIP
# ---------------------------------------------------------------------------
Write-Host "[3/3] Creating ZIP..." -ForegroundColor Yellow

$zipName = "Structor-v$version.zip"
$zipPath = Join-Path $scriptDir $zipName

if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

Compress-Archive -Path "$distDir\*" -DestinationPath $zipPath -Force
$zipSize = [math]::Round((Get-Item $zipPath).Length / 1MB, 2)
Write-Host "      Created: $zipName ($zipSize MB)" -ForegroundColor Green

# ---------------------------------------------------------------------------
# Summary
# ---------------------------------------------------------------------------
Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  Package Ready!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "  Folder: client\dist\" -ForegroundColor White
Write-Host "  ZIP:    $zipName" -ForegroundColor White
Write-Host "  Files:" -ForegroundColor White
Get-ChildItem $distDir | ForEach-Object {
    $size = if ($_.Length -gt 0) { " ($([math]::Round($_.Length / 1KB, 1)) KB)" } else { "" }
    Write-Host "    - $($_.Name)$size" -ForegroundColor Gray
}
Write-Host ""
Write-Host "Send the ZIP to clients. They double-click INSTALL.bat." -ForegroundColor Cyan
Write-Host ""
