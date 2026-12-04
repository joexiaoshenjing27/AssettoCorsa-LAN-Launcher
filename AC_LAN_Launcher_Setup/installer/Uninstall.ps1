Add-Type -AssemblyName System.Windows.Forms
$res = [System.Windows.Forms.MessageBox]::Show("确定要卸载【神力科莎 Steam & 本地联机启动器】吗？", "卸载确认", "YesNo", "Question")
if ($res -ne "Yes") { exit }

$installDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$desktopLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "神力科莎 LAN 启动器.lnk"
if (Test-Path $desktopLnk) { Remove-Item $desktopLnk -Force -ErrorAction SilentlyContinue }

$smDir = Join-Path ([Environment]::GetFolderPath("Programs")) "神力科莎 LAN 启动器"
if (Test-Path $smDir) { Remove-Item $smDir -Recurse -Force -ErrorAction SilentlyContinue }

$regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ACLanLauncher"
if (Test-Path $regPath) { Remove-Item $regPath -Recurse -Force -ErrorAction SilentlyContinue }

[System.Windows.Forms.MessageBox]::Show("卸载已完成，快捷方式与注册表项已清除。", "卸载完成", "OK", "Information") | Out-Null
Start-Process -FilePath "cmd.exe" -ArgumentList "/c timeout /t 2 >nul & rmdir /s /q `"$installDir`"" -WindowStyle Hidden
