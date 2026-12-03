@echo off
title Tamas Lounge POS - Build and Package Installer
echo Running automated build, verification, code signing, and Inno Setup packaging...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0BuildInstaller.ps1"
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [FAILED] BuildInstaller failed with exit code %ERRORLEVEL%.
    if /I not "%~1"=="--nopause" pause
    exit /b %ERRORLEVEL%
)
echo.
echo [SUCCESS] Release installer built and signed successfully.
if /I not "%~1"=="--nopause" pause
