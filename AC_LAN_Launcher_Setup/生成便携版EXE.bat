@echo off
chcp 65001 >nul
title Build Portable ACLanLauncher.exe (v3.0.0)
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [Error] .NET Framework 4.x 64-bit compiler ^(csc.exe^) not found.
    pause
    exit /b 1
)

echo [1/3] Checking WebView2 dependencies ...
powershell -ExecutionPolicy Bypass -File "%~dp0scripts\fetch_webview2.ps1"
if errorlevel 1 (
    echo [Error] Failed to fetch WebView2 runtime DLLs.
    pause
    exit /b 1
)

if not exist "%~dp0ui\dist\index.html" (
    echo [2/3] Building React + shadcn/ui frontend ...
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

set "OUT_DIR=%~dp0ACLanLauncher_Portable"
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

echo [3/3] Compiling ACLanLauncher.exe ^(x64, WebView2 + shadcn/ui^)...
"%CSC%" /nologo /utf8output /optimize+ /platform:x64 /target:winexe ^
    /out:"%OUT_DIR%\ACLanLauncher.exe" ^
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
    echo.
    echo [Error] Compilation failed! See messages above.
    pause
    exit /b 1
)

if exist "%~dp0assets\app.ico" copy /y "%~dp0assets\app.ico" "%OUT_DIR%\app.ico" >nul

echo Done! Portable EXE generated at:
echo       %OUT_DIR%\ACLanLauncher.exe
echo.
explorer "%OUT_DIR%"
pause
