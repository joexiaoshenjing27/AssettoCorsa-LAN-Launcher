# Antigravity Task Handoff: Assetto Corsa Steam & LAN Launcher (`v2.4.0`)

> **Purpose**: Complete technical handoff document for continuing development, local Windows testing, and iteration in **Antigravity**.
>
> **Source Archive**: `AC_LAN_Launcher_Setup_v2.3.5.zip` (unzip into your local Windows workspace before opening in Antigravity).

## 1. Project Overview & Environment Constraints

* **Project Name**: 神力科莎 Steam & 本地联机启动器 (`ACLanLauncher`)

* **Current Version**: `2.4.0`

* **Target Platform**: Windows 10 / 11 (Steam Assetto Corsa, AppID `244210`)

* **Tech Stack**:

  * **Application**: C# WinForms (`.NET Framework 4.x`, zero external NuGet dependencies)

  * **Standalone Self-Extracting Installer**: C# WinForms (`StandaloneSetup.cs`) embedding `ACLanLauncher.exe` and `app.ico` via `/resource:`

  * **Build Toolchain**: Built-in Windows `.NET Framework 4.x` compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), requiring zero third-party SDKs on the user's PC

* **CRITICAL Compiler & Encoding Constraints (Must Preserve!)**:

  1. **Strictly C# 5.0 syntax**: Windows' built-in `csc.exe` is C# 5.0. **NEVER** use C# 6+ features (`$"..."` string interpolation, `?.` null-conditional, `=>` expression-bodied members, `nameof()`, `out var`, auto-property initializers).

  2. **File Encoding**: All `.cs` and `.ps1` files MUST be saved as **UTF-8 with BOM (`utf-8-sig`) + CRLF (`\r\n`)** so `csc.exe /utf8output` and Windows PowerShell 5.1 parse Chinese UI strings properly.

  3. **PowerShell 5.1 Gotcha**: Never place Unicode curly double quotes (`“` / `”`) inside double-quoted strings in `.ps1` files—PowerShell 5.1 treats them as string delimiters and throws a `ParserError`. Use `【】` or `[]` instead.

## 2. Workspace File Map (`AC_LAN_Launcher_Setup/`)

| File Path | Role | 
| ----- | ----- | 
| `src/ACLanLauncher.cs` | Complete main application (4-menu sidebar UI, single-player launcher, MOD manager & ZIP exporter, LAN host/join, AssettoServer AI Traffic integration, Dark/Light theme & live i18n engine) | 
| `src/Localization.cs` | 11-language internationalization dictionary (`zh-CN`, `zh-TW`, `en`, `ja`, `ko`, `es`, `fr`, `de`, `it`, `pt-BR`, `ru`), system locale detection, and native font selection (`I18n`) | 
| `installer/StandaloneSetup.cs` | Standalone single-file `.exe` installer wizard; embeds `ACLanLauncher.exe` & `app.ico`, detects prior installations via Registry, closes running processes, upgrades in place while preserving user config | 
| `installer/SetupWizard.ps1` | PowerShell GUI installation wizard (compiles `ACLanLauncher.exe` on target PC, creates shortcuts, registers Windows Uninstall entry) | 
| `installer/Uninstall.ps1` | Clean GUI uninstaller for the PowerShell install flow | 
| `installer/ACLanLauncher.iss` | Optional Inno Setup packaging script | 
| `assets/app.ico` | Multi-resolution motorsport-themed Windows icon (`16x16` to `256x256`) | 
| `assets/app.manifest` | Per-Monitor V2 DPI awareness Win32 manifest embedded into both launcher & standalone setup EXE | 
| `生成独立安装包EXE.bat` | Compiles `ACLanLauncher.exe` and embeds it into a single-file `Installer_EXE\AC_LAN_Launcher_Setup_v2.4.0.exe` | 
| `生成便携版EXE.bat` | Compiles a portable `ACLanLauncher_Portable\ACLanLauncher.exe` without touching Registry or shortcuts | 
| `安装_神力科莎启动器.bat` | Launches `installer/SetupWizard.ps1` directly | 
| `README.md` | User-facing Chinese documentation | 

## 3. Complete Feature Matrix (Implemented Through `v2.3.5`)

### A. Navigation & Theming

* **4-Menu Left Sidebar**:

  1. `主页 · 单人游戏` (Home / Single Player)

  2. `MOD 浏览与管理` (MOD Browser, Installer, Deleter, Exporter & Websites)

  3. `本地联机 (加入/主持)` (Local LAN Multiplayer: Join & Host sub-tabs)

  4. `启动器设置` (Global Settings, Theme, AssettoServer Path, Firewall & Diagnostics)

* **Live Dark / Light Theme (`ApplyThemePalette` + `ApplyThemeToAllControls`)**:

  * Instant switching in Settings (`深色模式 (Dark)` / `浅色模式 (Light)`), persisted to `%APPDATA%\ACLanLauncher\config.ini` (`DarkTheme=1/0`).

  * Uses control `Tag` markers (`bg_dark`, `bg_sidebar`, `bg_logo`, `bg_card`, `bg_input`, `bg_console`, `sep`, `lbl_primary`, `lbl_muted`, `drop_box`, `site_card`) so colored accent buttons remain untouched.

* **Origin Icon Badges (`ContentClassifier` + `DrawOriginBadge`)**:

  * Custom vector-drawn badges on every car and track selector (`ComboBox` `OwnerDrawFixed` & Host `ListBox`):

    * **自带** (Sky Blue shield): Kunos base game & free Bonus Pack content

    * **DLC** (Amber Gold diamond): Official Kunos DLC (`ks_*` + Dream Pack 1 non-`ks_` cars/tracks)

    * **MOD** (Purple plus-box): User-installed third-party MODs

  * Source filter dropdowns (`全部来源 / 仅游戏自带 / 仅官方 DLC / 仅用户 MOD`) on Home and Host pages.

### B. Page 0 — Home (Local Single Player)

* **Car, Skin & Track/Layout Selection**: Auto-scans `<AC_DIR>\content\cars` (`ui_car.json`, `skins/`) and `<AC_DIR>\content\tracks` (`ui_track.json` + layout subfolders).

* **5 Session Modes** (`_cmbSpMode`):

  * `最快圈速 (Hotlap)` (`TYPE=4`)

  * `练习赛 (Practice)` (`TYPE=1`)

  * `冲刺赛 (Sprint Race)` (`TYPE=3`)

  * `正赛 (Race)` (`TYPE=3`)

  * `完整比赛周末 (练习 + 排位 + 正赛)` (`SESSION_0/1/2`)

* **Difficulty, Assists & Realism Rules** (written to `Documents\Assetto Corsa\cfg\assists.ini` and `race.ini`):

  * `ABS` (`0/1/2`), `TC` (`0/1/2`), `Stability Control`, `Auto Clutch`, **`Auto Shifter` (`AUTO_SHIFTER=1/0`)**, `Tyre Blankets`

  * `Tyre Wear %`, `Fuel Rate %`, `Damage %`, `Track Limits Penalties`, `Allowed Tyres Out (2–4)`

  * `AI Count`, `AI Level %`, `Weather`, `Time of Day` (`SUN_ANGLE`), plus 3 quick presets (`新手友好`, `标准拟真`, `硬核 Pro`).

* **Live Game Process State Toggle (`_gameWatchTimer`)**:

  * Polls `acs` / `acs_x86` every 1s. When running, launch buttons (`_btnStartSp`, `_btnJoinServer`, `_btnJoinOwnServer`) switch to **`游戏已启动（点击关闭游戏）`** (amber) and terminate `acs.exe` cleanly on second click.

### C. Page 1 — MOD Browser, Installer, Deleter & Exporter

* **Drag-and-Drop / Click Installation (`ProcessModArchiveInstall`)**:

  * Recursive drag-and-drop across the entire window; native `.zip` via `System.IO.Compression.ZipFile`, `.7z`/`.rar` via 7-Zip if installed.

  * Parses `ui_car.json` / `ui_track.json` (plus `cars/` & `tracks/` fallback) and opens **`ShowModInstallConfirmDialog`** listing Type, Name, Folder ID, Author, and New/Overwrite status before copying files.

* **Installed MOD List & Safe Delete**:

  * Lists only `ContentOrigin.UserMod` entries (protecting Base Game & Official DLC from accidental deletion).

  * Supports type filter, keyword search, open folder, and confirmation-gated deletion.

* **Export MODs to Shareable ZIP (`OnExportSelectedModsClick`)**:

  * Supports single or multi-select (`Ctrl`/`Shift`), exporting into standard AC archive layout (`content/cars/<id>/...`, `content/tracks/<id>/...`) that friends can drag straight into this launcher to install.

* **Popular AC MOD Websites Panel**:

  * One-click browser links to Overtake.gg (RaceDepartment), Assetto World, Vosán, Shutoko Revival Project (SRP), Race Sim Studio (RSS), VRC Modding Team, and Assetto Corsa Club.

### D. Page 2 — Local LAN Multiplayer (Join & Host)

* **Host Sub-Tab**:

  * **Server Engine Switch (`_cmbServerEngine`)**:

    1. **Official `acServer.exe`** (pure human multiplayer; Kunos official server does not support racing AI).

    2. **AssettoServer (`AssettoServer.exe`)** (AI Traffic mode; requires all clients to install CSP and tracks with `ai/fast_lane.ai`).

  * **AssettoServer AI Traffic Difficulty (4 Player-Skill Tiers)**:

    * `新手轻松 (65 km/h)`, `普通标准 (95 km/h)`, `进阶熟练 (125 km/h)`, `硬核穿梭 (155 km/h)` + `AI Count (2–60)`.

    * Auto-generates `cfg/extra_cfg.yml` (`EnableAi: true`, `AiParams`, plus `IgnoreConfigurationErrors: MissingCarChecksums: true` & `MissingTrackParams: true`) and `entry_list.ini` (`AI=fixed` slots).

    * **`SyncAssettoServerContent()`** auto-copies selected cars' `data.acd` and track `models*.ini`, `data/surfaces.ini`, `ui/`, and `ai/fast_lane.ai` into `<AssettoServerDir>\content\` before launch.
    * **Interactive AI Setup Wizard (`ShowAiSetupGuideDialog`, `v2.3.6`)**: 4-item live environment check (`AssettoServer.exe`, `ASP.NET Core Runtime 8.0`, `CSP dwrite.dll + extension`, track `fast_lane.ai`), auto-scanning `Downloads`/`Desktop` or Drag-and-Drop one-click installation for both `assetto-server-win-x64.zip` (to isolated `%LOCALAPPDATA%\ACLanLauncher\AssettoServer`) and `CSP lights-patch*.zip` (to AC root), plus automatic `[PRACTICE]` (`INFINITE=1`) session lock and `[AI车流·需CSP]` LAN room broadcast.

  * **Full Room & Rule Config**:

    * Room Name, Max Clients (`2–24`), **Password Checkbox + Masked Input + Show Toggle**, UDP/TCP Port (`9600`), HTTP Port (`8081`), Weather, Time, Session Mode (`Practice / Sprint / Race / Race Weekend`), Durations/Laps, ABS/TC, Tyre Wear, Fuel Rate, Damage, Allowed Tyres Out, Stability, Auto Clutch, **Auto Shifter**, Tyre Blankets.

    * Multi-select allowed cars (`_lstHostCars`) with MOD warning + **Host's own car selector (`_cmbHostMyCar`)** synced to allowed cars for `本机一键加入`.

  * **Confirmation Dialog (`ShowStartServerConfirmDialog`)**: Displays full summary (IP, engine/AI tier, track, cars, rules, MOD/DLC tags) before starting.

  * **LAN Discovery Beacon**: UDP broadcast on port `45678` every 2s carrying room metadata + `ContentTags` (MOD/DLC names).

* **Join Sub-Tab**:

  * **Auto-Discovery `ListView`**: Listens on UDP `45678`, displays Room Name, Host IP, Port, Track, **Required MOD / DLC Names**, Allowed Car IDs, and Password status.

  * **Manual Direct Connect & HTTP `/INFO` Probe**: Supports LAN / Radmin VPN / ZeroTier IPs.

  * **Auto-Shifter Toggle** (`_chkJoinAutoShifter`) synced to `assists.ini` on join.

  * **Reliable `acs.exe` Direct Join (`v2.3.5` Fix)**:

    * Auto-detects 17-digit Steam64 `GUID` via `HKCU\Software\Valve\Steam\ActiveProcess\ActiveUser` (+ `76561197960265728L`) or `loginusers.vdf` (with deterministic LAN fallback).

    * Auto-probes `http://<ip>:<httpPort>/INFO` before launch to verify reachability and resolve exact `TRACK` and `CONFIG_TRACK`.

    * Writes complete `race.ini` (`[REMOTE]` with `ACTIVE=1` & `GUID`, `[RACE]` with `TRACK` & `CONFIG_TRACK`, `[CAR_0]` with valid `SKIN`, and `[SESSION_0]`).

### E. Page 3 — Global Settings & Diagnostics

* Steam auto-detect (`HKCU\Software\Valve\Steam\SteamPath` + `libraryfolders.vdf`), manual AC folder browse, Driver Name, Team Name, Steam64 GUID, Default Ports, Theme Switcher, `AssettoServer.exe` path (+ GitHub Releases download link), Confirmation Dialog toggles, **Restore Defaults (`OnRestoreDefaultSettingsClick`)**, elevated Windows Firewall rule helper (`9600/8081/45678`), and IPv4/file diagnostics.

## 4. Build Commands (Windows Native `csc.exe`)

### Build Main Executable (`ACLanLauncher.exe`)

```
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /utf8output /optimize+ /target:winexe ^
    /out:"build_tmp\ACLanLauncher.exe" ^
    /win32icon:"assets\app.ico" ^
    /win32manifest:"assets\app.manifest" ^
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
    "src\ACLanLauncher.cs" "src\Localization.cs"

```

### Build Single-File Upgradeable Installer (`AC_LAN_Launcher_Setup_v2.4.0.exe`)

```
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /utf8output /optimize+ /target:winexe ^
    /out:"Installer_EXE\AC_LAN_Launcher_Setup_v2.4.0.exe" ^
    /win32icon:"assets\app.ico" ^
    /win32manifest:"assets\app.manifest" ^
    /resource:"build_tmp\ACLanLauncher.exe",ACLanLauncher.exe ^
    /resource:"assets\app.ico",app.ico ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    "installer\StandaloneSetup.cs"
```

## 5. History of Resolved Bugs (Do Not Regress)

1. **`SetupWizard.ps1` ParserError on Chinese curly quotes**: Fixed by replacing all `“` / `”` with `【】` in `.ps1` files.

2. **C# string/backslash escape errors in `OnExportSelectedModsClick`**: Fixed `\r\n`, `\"`, and `'\\'` escapes in `ACLanLauncher.cs`.

3. **AssettoServer startup crash (`No data.acd found for abarth500`)**: Fixed by adding `SyncAssettoServerContent()` (copies `data.acd`, `models*.ini`, `data/surfaces.ini`, `ai/fast_lane.ai`) and `IgnoreConfigurationErrors: MissingCarChecksums: true` + `MissingTrackParams: true` in `cfg/extra_cfg.yml`.

4. **Other players launching game without entering LAN server**: Fixed by auto-detecting 17-digit Steam64 `GUID`, auto-probing server `/INFO` before launch, and writing `TRACK`, `CONFIG_TRACK`, `SKIN`, `GUID`, and `[SESSION_0]` into `race.ini`.

## 6. Recommended Next Tasks for Antigravity on Windows

1. **Live Two-PC LAN Verification**: Test `v2.3.5` across two Windows PCs on the same LAN (both `acServer.exe` and `AssettoServer.exe` AI Traffic modes) to verify `race.ini` handshake, password prompts, and AI traffic spawning on tracks with `fast_lane.ai`.

2. **UI Polish & DPI Scaling**: Test Light/Dark themes on 1080p/2K/125%–150% Windows DPI scaling; optionally enable `AutoScaleMode.Dpi` or migrate layout panels to `TableLayoutPanel` if any label clips at high DPI.

3. **Optional Enhancements**:

   * Display car/track thumbnail previews (`skins/<skin>/preview.jpg` and `ui/preview.png`) in Home and Host pages.

   * Add an in-launcher **"一键导出当前房间所需 MOD"** button on the Host tab so the host can export a single ZIP containing only the MOD cars/track used by that room.

   * Support reading/writing `AssettoServer` `extra_cfg.yml` custom AI car lists (separate AI traffic cars from player-drivable cars).