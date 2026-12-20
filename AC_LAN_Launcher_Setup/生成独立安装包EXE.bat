@echo off
chcp 65001 >nul
title Build Standalone Installer EXE (AC_LAN_Launcher_Setup_v3.0.0.exe)
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [Error] .NET Framework 4.x 64-bit compiler ^(csc.exe^) not found.
    pause
    exit /b 1
)

echo [1/4] Checking WebView2 dependencies ...
powershell -ExecutionPolicy Bypass -File "%~dp0scripts\fetch_webview2.ps1"
if errorlevel 1 (
    echo [Error] Failed to fetch WebView2 runtime DLLs.
    pause
    exit /b 1
)

if not exist "%~dp0ui\dist\index.html" (
    echo [2/4] Building React + shadcn/ui frontend ...
    pushd "%~dp0ui"
    if not exist "node_modules" call npm install --no-audit --no-fund
    call npm run build
    popd
    if errorlevel 1 (
        echo [Error] Frontend build failed.
        pause
        exit /b 1
    )
)

set "BUILD_DIR=%~dp0build_tmp"
set "OUT_DIR=%~dp0Installer_EXE"
if not exist "%BUILD_DIR%" mkdir "%BUILD_DIR%"
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

echo [3/4] Compiling ACLanLauncher.exe ^(x64, WebView2 + shadcn/ui^)...
"%CSC%" /nologo /utf8output /optimize+ /platform:x64 /target:winexe ^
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
    /r:"%~dp0vendor\webview2\Microsoft.Web.WebView2.Core.dll" ^
    /r:"%~dp0vendor\webview2\Microsoft.Web.WebView2.WinForms.dll" ^
    /resource:"%~dp0vendor\webview2\Microsoft.Web.WebView2.Core.dll",Microsoft.Web.WebView2.Core.dll ^
    /resource:"%~dp0vendor\webview2\Microsoft.Web.WebView2.WinForms.dll",Microsoft.Web.WebView2.WinForms.dll ^
    /resource:"%~dp0vendor\webview2\WebView2Loader.dll",WebView2Loader.dll ^
    /resource:"%~dp0ui\dist\index.html",ui_bundle.html ^
    "%~dp0src\ACLanLauncher.cs" ^
    "%~dp0src\Localization.cs" ^
    "%~dp0src\LauncherCore.cs" ^
    "%~dp0src\WebViewHostForm.cs"

if errorlevel 1 (
    echo [Error] Failed to compile ACLanLauncher.exe
    pause
    exit /b 1
)

echo [4/4] Embedding program into standalone Setup EXE ...
"%CSC%" /nologo /utf8output /optimize+ /target:winexe ^
    /out:"%OUT_DIR%\AC_LAN_Launcher_Setup_v3.0.0.exe" ^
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

echo Done! Standalone Installer EXE created at:
echo       %OUT_DIR%\AC_LAN_Launcher_Setup_v3.0.0.exe
echo.
explorer "%OUT_DIR%"
pause
