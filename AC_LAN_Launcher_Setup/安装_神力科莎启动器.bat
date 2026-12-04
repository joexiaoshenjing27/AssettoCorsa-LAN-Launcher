@echo off
chcp 65001 >nul
title Assetto Corsa LAN Launcher Setup
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -STA -File "%~dp0installer\SetupWizard.ps1"
if errorlevel 1 (
    echo.
    echo [Error] Setup wizard exited with an error. Press any key to close...
    pause >nul
)
