Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$ScriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$PackageRoot = Split-Path -Parent $ScriptRoot
$SourceCs = Join-Path $PackageRoot "src\ACLanLauncher.cs"
$LocCs = Join-Path $PackageRoot "src\Localization.cs"
$IconFile = Join-Path $PackageRoot "assets\app.ico"
$ManifestFile = Join-Path $PackageRoot "assets\app.manifest"
$UninstallSrc = Join-Path $ScriptRoot "Uninstall.ps1"

$BgDark = [System.Drawing.Color]::FromArgb(18, 20, 26)
$BgCard = [System.Drawing.Color]::FromArgb(27, 30, 38)
$BgInput = [System.Drawing.Color]::FromArgb(37, 41, 54)
$AccentRed = [System.Drawing.Color]::FromArgb(225, 29, 72)
$AccentGreen = [System.Drawing.Color]::FromArgb(16, 185, 129)
$TextPrimary = [System.Drawing.Color]::FromArgb(241, 245, 249)
$TextMuted = [System.Drawing.Color]::FromArgb(148, 163, 184)

$form = New-Object System.Windows.Forms.Form
$form.Text = "AC LAN Launcher - 安装向导 v3.0.0"
$form.Size = New-Object System.Drawing.Size(580, 440)
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.BackColor = $BgDark
$form.ForeColor = $TextPrimary
$form.Font = New-Object System.Drawing.Font("Microsoft YaHei UI", 9.5)
if (Test-Path $IconFile) {
    $form.Icon = New-Object System.Drawing.Icon($IconFile)
}

# Header
$header = New-Object System.Windows.Forms.Panel
$header.Dock = "Top"
$header.Height = 76
$header.BackColor = $BgCard

$bar = New-Object System.Windows.Forms.Panel
$bar.Dock = "Left"
$bar.Width = 5
$bar.BackColor = $AccentRed
$header.Controls.Add($bar)

$lblTitle = New-Object System.Windows.Forms.Label
$lblTitle.Text = "AC LAN Launcher"
$lblTitle.Font = New-Object System.Drawing.Font("Microsoft YaHei UI", 13.5, [System.Drawing.FontStyle]::Bold)
$lblTitle.ForeColor = $TextPrimary
$lblTitle.Location = New-Object System.Drawing.Point(22, 12)
$lblTitle.AutoSize = $true
$header.Controls.Add($lblTitle)

$lblSub = New-Object System.Windows.Forms.Label
$lblSub.Text = "本地编译原生 EXE · 自动识别 Steam 目录 · 支持局域网建房与直连"
$lblSub.Font = New-Object System.Drawing.Font("Microsoft YaHei UI", 8.8)
$lblSub.ForeColor = $TextMuted
$lblSub.Location = New-Object System.Drawing.Point(24, 44)
$lblSub.AutoSize = $true
$header.Controls.Add($lblSub)

$form.Controls.Add($header)

# Install directory
$lblDir = New-Object System.Windows.Forms.Label
$lblDir.Text = "安装目录："
$lblDir.Location = New-Object System.Drawing.Point(28, 96)
$lblDir.AutoSize = $true
$lblDir.ForeColor = $TextMuted
$form.Controls.Add($lblDir)

$defaultDir = Join-Path $env:LOCALAPPDATA "ACLanLauncher"
$txtDir = New-Object System.Windows.Forms.TextBox
$txtDir.Location = New-Object System.Drawing.Point(28, 118)
$txtDir.Width = 420
$txtDir.Text = $defaultDir
$txtDir.BackColor = $BgInput
$txtDir.ForeColor = $TextPrimary
$txtDir.BorderStyle = "FixedSingle"
$form.Controls.Add($txtDir)

$btnBrowse = New-Object System.Windows.Forms.Button
$btnBrowse.Text = "浏览..."
$btnBrowse.Location = New-Object System.Drawing.Point(458, 116)
$btnBrowse.Size = New-Object System.Drawing.Size(86, 28)
$btnBrowse.FlatStyle = "Flat"
$btnBrowse.FlatAppearance.BorderSize = 0
$btnBrowse.BackColor = [System.Drawing.Color]::FromArgb(55, 65, 81)
$btnBrowse.ForeColor = [System.Drawing.Color]::White
$btnBrowse.Add_Click({
    $fbd = New-Object System.Windows.Forms.FolderBrowserDialog
    $fbd.SelectedPath = $txtDir.Text
    if ($fbd.ShowDialog() -eq "OK") {
        $txtDir.Text = Join-Path $fbd.SelectedPath "ACLanLauncher"
    }
})
$form.Controls.Add($btnBrowse)

# Checkboxes
$chkDesktop = New-Object System.Windows.Forms.CheckBox
$chkDesktop.Text = "创建桌面快捷方式 (AC LAN Launcher)"
$chkDesktop.Checked = $true
$chkDesktop.Location = New-Object System.Drawing.Point(28, 162)
$chkDesktop.AutoSize = $true
$chkDesktop.ForeColor = $TextPrimary
$form.Controls.Add($chkDesktop)

$chkStartMenu = New-Object System.Windows.Forms.CheckBox
$chkStartMenu.Text = "创建开始菜单快捷方式并注册卸载程序"
$chkStartMenu.Checked = $true
$chkStartMenu.Location = New-Object System.Drawing.Point(28, 192)
$chkStartMenu.AutoSize = $true
$chkStartMenu.ForeColor = $TextPrimary
$form.Controls.Add($chkStartMenu)

$chkFirewall = New-Object System.Windows.Forms.CheckBox
$chkFirewall.Text = "自动添加 Windows 防火墙放行规则 (端口 9600/8081/45678，需管理员确认)"
$chkFirewall.Checked = $false
$chkFirewall.Location = New-Object System.Drawing.Point(28, 222)
$chkFirewall.AutoSize = $true
$chkFirewall.ForeColor = $TextPrimary
$form.Controls.Add($chkFirewall)

$chkLaunch = New-Object System.Windows.Forms.CheckBox
$chkLaunch.Text = "安装完成后立即启动"
$chkLaunch.Checked = $true
$chkLaunch.Location = New-Object System.Drawing.Point(28, 252)
$chkLaunch.AutoSize = $true
$chkLaunch.ForeColor = $TextPrimary
$form.Controls.Add($chkLaunch)

# Progress & status
$lblStatus = New-Object System.Windows.Forms.Label
$lblStatus.Text = "准备就绪，点击【立即安装】开始。"
$lblStatus.Location = New-Object System.Drawing.Point(28, 294)
$lblStatus.Size = New-Object System.Drawing.Size(516, 22)
$lblStatus.ForeColor = $TextMuted
$form.Controls.Add($lblStatus)

$progress = New-Object System.Windows.Forms.ProgressBar
$progress.Location = New-Object System.Drawing.Point(28, 320)
$progress.Size = New-Object System.Drawing.Size(516, 16)
$progress.Minimum = 0
$progress.Maximum = 100
$form.Controls.Add($progress)

# Buttons
$btnInstall = New-Object System.Windows.Forms.Button
$btnInstall.Text = "立即安装"
$btnInstall.Location = New-Object System.Drawing.Point(320, 352)
$btnInstall.Size = New-Object System.Drawing.Size(124, 38)
$btnInstall.FlatStyle = "Flat"
$btnInstall.FlatAppearance.BorderSize = 0
$btnInstall.BackColor = $AccentRed
$btnInstall.ForeColor = [System.Drawing.Color]::White
$btnInstall.Font = New-Object System.Drawing.Font("Microsoft YaHei UI", 9.5, [System.Drawing.FontStyle]::Bold)
$form.Controls.Add($btnInstall)

$btnCancel = New-Object System.Windows.Forms.Button
$btnCancel.Text = "取消"
$btnCancel.Location = New-Object System.Drawing.Point(454, 352)
$btnCancel.Size = New-Object System.Drawing.Size(90, 38)
$btnCancel.FlatStyle = "Flat"
$btnCancel.FlatAppearance.BorderSize = 0
$btnCancel.BackColor = [System.Drawing.Color]::FromArgb(55, 65, 81)
$btnCancel.ForeColor = [System.Drawing.Color]::White
$btnCancel.Add_Click({ $form.Close() })
$form.Controls.Add($btnCancel)

function Create-Shortcut($LinkPath, $TargetPath, $WorkingDir, $IconPath) {
    $ws = New-Object -ComObject WScript.Shell
    $sc = $ws.CreateShortcut($LinkPath)
    $sc.TargetPath = $TargetPath
    $sc.WorkingDirectory = $WorkingDir
    if ($IconPath) { $sc.IconLocation = $IconPath }
    $sc.Save()
}

$btnInstall.Add_Click({
    $targetDir = $txtDir.Text.Trim()
    if ([string]::IsNullOrWhiteSpace($targetDir)) {
        [System.Windows.Forms.MessageBox]::Show("请选择有效的安装目录。", "提示", "OK", "Warning") | Out-Null
        return
    }

    $btnInstall.Enabled = $false
    $btnBrowse.Enabled = $false
    $txtDir.Enabled = $false

    try {
        $lblStatus.Text = "1/5 正在创建安装目录与复制资源..."
        $progress.Value = 15
        [System.Windows.Forms.Application]::DoEvents()

        New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
        $destIco = Join-Path $targetDir "app.ico"
        if (Test-Path $IconFile) { Copy-Item $IconFile $destIco -Force }
        Copy-Item $UninstallSrc (Join-Path $targetDir "Uninstall.ps1") -Force

        $lblStatus.Text = "2/5 正在使用 Windows 内置 .NET 编译器生成原生 EXE..."
        $progress.Value = 40
        [System.Windows.Forms.Application]::DoEvents()

        $csc64 = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
        $csc32 = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
        $csc = if (Test-Path $csc64) { $csc64 } elseif (Test-Path $csc32) { $csc32 } else { $null }

        if (-not $csc) {
            throw "未找到 .NET Framework 4.x 编译器 (csc.exe)，请先安装 .NET Framework 4.8。"
        }

        $exePath = Join-Path $targetDir "ACLanLauncher.exe"
        $cscArgs = @(
            "/nologo",
            "/utf8output",
            "/optimize+",
            "/target:winexe",
            "/out:$exePath",
            "/r:System.dll",
            "/r:System.Core.dll",
            "/r:System.Drawing.dll",
            "/r:System.Windows.Forms.dll",
            "/r:System.Web.Extensions.dll",
            "/r:System.IO.Compression.dll",
            "/r:System.IO.Compression.FileSystem.dll"
        )
        if (Test-Path $destIco) {
            $cscArgs += "/win32icon:$destIco"
        }
        if (Test-Path $ManifestFile) {
            $cscArgs += "/win32manifest:$ManifestFile"
        }
        $cscArgs += $SourceCs
        if (Test-Path $LocCs) {
            $cscArgs += $LocCs
        }

        $compileOut = & $csc @cscArgs 2>&1
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exePath)) {
            throw ("编译失败：`r`n" + ($compileOut -join "`r`n"))
        }

        $lblStatus.Text = "3/5 正在生成卸载脚本与快捷方式..."
        $progress.Value = 70
        [System.Windows.Forms.Application]::DoEvents()

        $uninstBat = Join-Path $targetDir "卸载_神力科莎启动器.bat"
        "@echo off`r`npowershell -NoProfile -ExecutionPolicy Bypass -STA -File `"%~dp0Uninstall.ps1`"`r`n" | Set-Content -Path $uninstBat -Encoding ASCII

        if ($chkDesktop.Checked) {
            $desktopDir = [Environment]::GetFolderPath("Desktop")
            Remove-Item -Path (Join-Path $desktopDir "神力科莎 LAN 启动器.lnk") -Force -ErrorAction SilentlyContinue
            Remove-Item -Path (Join-Path $desktopDir "Assetto Corsa LAN Launcher.lnk") -Force -ErrorAction SilentlyContinue
            $desktopLnk = Join-Path $desktopDir "AC LAN Launcher.lnk"
            Create-Shortcut $desktopLnk $exePath $targetDir ($exePath + ",0")
        }

        if ($chkStartMenu.Checked) {
            $programsDir = [Environment]::GetFolderPath("Programs")
            foreach ($oldName in @("神力科莎 LAN 启动器", "Assetto Corsa LAN Launcher")) {
                Remove-Item -Path (Join-Path $programsDir $oldName) -Recurse -Force -ErrorAction SilentlyContinue
                Remove-Item -Path (Join-Path $programsDir ($oldName + ".lnk")) -Force -ErrorAction SilentlyContinue
            }
            Create-Shortcut (Join-Path $programsDir "AC LAN Launcher.lnk") $exePath $targetDir ($exePath + ",0")

            $regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ACLanLauncher"
            New-Item -Path $regPath -Force | Out-Null
            Set-ItemProperty -Path $regPath -Name "DisplayName" -Value "AC LAN Launcher"
            Set-ItemProperty -Path $regPath -Name "DisplayVersion" -Value "3.0.0"
            Set-ItemProperty -Path $regPath -Name "Publisher" -Value "AC LAN Launcher"
            Set-ItemProperty -Path $regPath -Name "InstallLocation" -Value $targetDir
            Set-ItemProperty -Path $regPath -Name "DisplayIcon" -Value ($exePath + ",0")
            Set-ItemProperty -Path $regPath -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File `"$targetDir\Uninstall.ps1`""
        }

        if ($chkFirewall.Checked) {
            $lblStatus.Text = "4/5 正在配置 Windows 防火墙放行规则..."
            $progress.Value = 85
            [System.Windows.Forms.Application]::DoEvents()
            $fwCmd = '/c netsh advfirewall firewall add rule name="AC_LAN_UDP_9600" dir=in action=allow protocol=UDP localport=9600 & netsh advfirewall firewall add rule name="AC_LAN_TCP_9600" dir=in action=allow protocol=TCP localport=9600 & netsh advfirewall firewall add rule name="AC_LAN_HTTP_8081" dir=in action=allow protocol=TCP localport=8081 & netsh advfirewall firewall add rule name="AC_LAN_Discovery_45678" dir=in action=allow protocol=UDP localport=45678'
            Start-Process -FilePath "cmd.exe" -ArgumentList $fwCmd -Verb RunAs -WindowStyle Hidden -Wait
        }

        $lblStatus.Text = "5/5 安装完成！"
        $lblStatus.ForeColor = $AccentGreen
        $progress.Value = 100
        [System.Windows.Forms.Application]::DoEvents()

        [System.Windows.Forms.MessageBox]::Show("神力科莎本地联机启动器已成功安装到：`r`n$targetDir", "安装成功", "OK", "Information") | Out-Null

        if ($chkLaunch.Checked) {
            Start-Process -FilePath $exePath -WorkingDirectory $targetDir
        }
        $form.Close()
    }
    catch {
        $lblStatus.Text = "安装出错，请查看错误详情。"
        $lblStatus.ForeColor = $AccentRed
        [System.Windows.Forms.MessageBox]::Show($_.Exception.Message, "安装失败", "OK", "Error") | Out-Null
        $btnInstall.Enabled = $true
        $btnBrowse.Enabled = $true
        $txtDir.Enabled = $true
    }
})

[void]$form.ShowDialog()
