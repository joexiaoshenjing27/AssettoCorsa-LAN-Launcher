Add-Type -AssemblyName System.Windows.Forms
$res = [System.Windows.Forms.MessageBox]::Show("确定要卸载 AC LAN Launcher 吗？", "卸载确认", "YesNo", "Question")
if ($res -ne "Yes") { exit }

$installDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$desktopDir = [Environment]::GetFolderPath("Desktop")
$programsDir = [Environment]::GetFolderPath("Programs")
foreach ($name in @("AC LAN Launcher", "神力科莎 LAN 启动器", "Assetto Corsa LAN Launcher")) {
    Remove-Item (Join-Path $desktopDir ($name + ".lnk")) -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $programsDir ($name + ".lnk")) -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $programsDir $name) -Recurse -Force -ErrorAction SilentlyContinue
}

$regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ACLanLauncher"
if (Test-Path $regPath) { Remove-Item $regPath -Recurse -Force -ErrorAction SilentlyContinue }

[System.Windows.Forms.MessageBox]::Show("卸载已完成，快捷方式与注册表项已清除。", "卸载完成", "OK", "Information") | Out-Null
Start-Process -FilePath "cmd.exe" -ArgumentList "/c timeout /t 2 >nul & rmdir /s /q `"$installDir`"" -WindowStyle Hidden
