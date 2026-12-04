@echo off
chcp 65001 >nul
title Build Portable ACLanLauncher.exe
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo [Error] .NET Framework 4.x compiler ^(csc.exe^) not found.
    pause
    exit /b 1
)

set "OUT_DIR=%~dp0ACLanLauncher_Portable"
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

echo [1/2] Compiling ACLanLauncher.exe ...
"%CSC%" /nologo /utf8output /optimize+ /target:winexe ^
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
    "%~dp0src\ACLanLauncher.cs" ^
    "%~dp0src\Localization.cs"

if errorlevel 1 (
    echo.
    echo [Error] Compilation failed! See messages above.
    pause
    exit /b 1
)

if exist "%~dp0assets\app.ico" copy /y "%~dp0assets\app.ico" "%OUT_DIR%\app.ico" >nul

echo [2/2] Done! Portable EXE generated at:
echo       %OUT_DIR%\ACLanLauncher.exe
echo.
explorer "%OUT_DIR%"
pause
