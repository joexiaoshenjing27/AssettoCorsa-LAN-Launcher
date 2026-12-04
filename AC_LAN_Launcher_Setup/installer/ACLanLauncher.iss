; Inno Setup Script for Assetto Corsa Steam & LAN Launcher
; 如需打包为单文件 Setup.exe 发给好友：
; 1. 先运行一次 安装_神力科莎启动器.bat（从安装目录复制出 ACLanLauncher.exe 到本目录的 build\ 文件夹）
; 2. 使用 Inno Setup 打开本脚本并点击 Compile 即可生成 AC_LAN_Launcher_Setup.exe

[Setup]
AppName=神力科莎 Steam & 本地联机启动器
AppVersion=2.3.0
AppPublisher=AC LAN Launcher
DefaultDirName={localappdata}\ACLanLauncher
DefaultGroupName=神力科莎 LAN 启动器
OutputBaseFilename=AC_LAN_Launcher_Setup_v2.3
SetupIconFile=..\assets\app.ico
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=lowest

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务:"

[Files]
Source: "..\build\ACLanLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\assets\app.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\神力科莎 LAN 启动器"; Filename: "{app}\ACLanLauncher.exe"; IconFilename: "{app}\app.ico"
Name: "{autodesktop}\神力科莎 LAN 启动器"; Filename: "{app}\ACLanLauncher.exe"; IconFilename: "{app}\app.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\ACLanLauncher.exe"; Description: "立即启动神力科莎本地联机启动器"; Flags: nowait postinstall skipifsilent
