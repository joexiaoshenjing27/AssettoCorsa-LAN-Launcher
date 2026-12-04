@echo off
chcp 65001 >nul
title Build Standalone Installer EXE (AC_LAN_Launcher_Setup_v2.4.0.exe)
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo [Error] .NET Framework 4.x compiler ^(csc.exe^) not found.
    pause
    exit /b 1
)

set "BUILD_DIR=%~dp0build_tmp"
set "OUT_DIR=%~dp0Installer_EXE"
if not exist "%BUILD_DIR%" mkdir "%BUILD_DIR%"
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

echo [1/3] Compiling ACLanLauncher.exe ...
"%CSC%" /nologo /utf8output /optimize+ /target:winexe ^
    /out:"%BUILD_DIR%\ACLanLauncher.exe" ^
    /win32icon:"%~dp0assets\app.ico" ^
    /win32manifest:"%~dp0assets\app.manifest" ^
    /r:System.dll ^
    /r:System.Core.dll ^
    /r:System.Drawing.dll ^
    /r:System.Windows.Forms.dll ^
    /r:System.Web.Extensions.dll ^
    /r:System.IO.Compression.dll ^
    /r:System.IO.Compression.FileSystem.dll ^
    "%~dp0src\ACLanLauncher.cs" ^
    "%~dp0src\Localization.cs"

if errorlevel 1 (
    echo [Error] Failed to compile ACLanLauncher.exe
    pause
    exit /b 1
)

echo [2/3] Embedding program into standalone Setup EXE ...
"%CSC%" /nologo /utf8output /optimize+ /target:winexe ^
    /out:"%OUT_DIR%\AC_LAN_Launcher_Setup_v2.4.0.exe" ^
    /win32icon:"%~dp0assets\app.ico" ^
    /win32manifest:"%~dp0assets\app.manifest" ^
    /resource:"%BUILD_DIR%\ACLanLauncher.exe",ACLanLauncher.exe ^
    /resource:"%~dp0assets\app.ico",app.ico ^
    /r:System.dll ^
    /r:System.Drawing.dll ^
    /r:System.Windows.Forms.dll ^
    "%~dp0installer\StandaloneSetup.cs"

if errorlevel 1 (
    echo [Error] Failed to compile Standalone Installer EXE
    pause
    exit /b 1
)

rmdir /s /q "%BUILD_DIR%" >nul 2>&1

echo [3/3] Done! Standalone Installer EXE created at:
echo       %OUT_DIR%\AC_LAN_Launcher_Setup_v2.4.0.exe
echo.
echo You can double-click this single EXE anytime to install or auto-upgrade!
explorer "%OUT_DIR%"
pause
