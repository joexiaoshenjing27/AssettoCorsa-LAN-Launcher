# AC LAN Launcher (Assetto Corsa LAN Launcher & MOD Manager)

**English** | [简体中文](README_ZH.md)

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?logo=windows)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.x%20%2B%20WebView2-512BD4)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher)
[![Release](https://img.shields.io/badge/Release-v3.0.0-D91B42)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest)
[![Languages](https://img.shields.io/badge/Languages-11%20Supported-0EA5E9)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher)
[![License](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Built with](https://img.shields.io/badge/Built%20with-Google%20Antigravity%20%26%20Gemini-4285F4)](https://antigravity.google)

## ⬇️ Download (Windows 10 / 11)

<p align="center">
  <a href="https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/AC_LAN_Launcher_Setup_v3.0.0.exe"><img src="https://img.shields.io/badge/⬇_Download_Installer-AC__LAN__Launcher__Setup__v3.0.0.exe-10B981?style=for-the-badge&logo=windows" alt="Download Installer"></a>
  <a href="https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/ACLanLauncher.exe"><img src="https://img.shields.io/badge/⬇_Download_Portable-ACLanLauncher.exe-0078D6?style=for-the-badge&logo=windows" alt="Download Portable EXE"></a>
</p>

| File | What it is |
|---|---|
| **[AC_LAN_Launcher_Setup_v3.0.0.exe](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/AC_LAN_Launcher_Setup_v3.0.0.exe)** *(Recommended)* | Installer — double-click to install, creates Desktop & Start Menu shortcuts, one-click upgrades |
| **[ACLanLauncher.exe](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/ACLanLauncher.exe)** | Portable — no install, just double-click to run |

> ✅ No Python, .NET SDK, or any other software required — just download and double-click.  
> ⚠️ Do **not** use the `.bat` files or "Source code (zip)" unless you are a developer building from source.

> A lightweight, zero-dependency Windows desktop launcher, MOD manager, and LAN/VPN multiplayer hub for **Steam *Assetto Corsa* (AppID `244210`)**.  
> Powered by a modern **WebView2 + React / Tailwind** desktop UI embedded directly inside a single native `.NET Framework 4.x` executable — **no Python, Node.js, or extra runtime installation required** on Windows 10/11.

---

## ✨ Key Features

### 1. Single Player Launcher
- **Automatic Steam Discovery**: Detects your Steam installation across drives (`libraryfolders.vdf`), locates *Assetto Corsa*, and reads your Steam64 GUID automatically.
- **Origin Badges & Filtering**: Vector icons and filters distinguish **Kunos Built-in**, **Official DLC**, and **User MOD** cars and tracks at a glance.
- **Full Session & Realism Controls**: Supports Hotlap, Practice, Trackday, Sprint Race, and Race Weekend presets (Rookie / Standard / Pro), plus ABS, TC, stability control, auto-clutch, auto-shifter, tire blankets, fuel/tire wear, damage, and track limits. Writes `race.ini` cleanly and tracks live `acs.exe` status.

### 2. MOD Browser, Drag-and-Drop Installer & ZIP Share Export
- **Global Drag-and-Drop Install**: Drop car or track archives (native `.zip`, plus `.7z`/`.rar` when 7-Zip is installed) anywhere on the window to parse their structure and install with one confirmation.
- **Safe Management**: Lists user-installed MODs separately and protects base-game and official DLC content from accidental deletion.
- **One-Click ZIP Export for Friends**: Select one or more installed car/track MODs and export a clean, structured `.zip` bundle so friends can drag it into their launcher and match your server content in seconds.
- **Quick Community Links**: Built-in shortcuts to Overtake.gg, Assetto World, Vosán, SRP, RSS, VRC, and more.

### 3. LAN / VPN Multiplayer & AssettoServer AI Traffic Wizard
- **Zero-Hassle LAN Discovery & Direct Join**: Multi-adapter subnet UDP broadcasting plus active HTTP `/INFO` probing displays host IP, track, allowed cars, and required **DLC / MOD names**. Automatically configures `steam_appid.txt (244210)` and `race.ini` so joining launches straight into the track instead of kicking back to the stock launcher.
- **One-Click Server Hosting**: Generates `server_cfg.ini` and `entry_list.ini`, manages `acServer.exe`, cleans up stale processes to prevent `UDP/TCP 9600` port conflicts, and lets the host join locally in one click. Works over local LAN/Wi-Fi as well as virtual LANs (**ZeroTier**, **Radmin VPN**, **Tailscale**, etc.).
- **Built-In AssettoServer AI Traffic Wizard**:
  - Live 4-point environment check (`AssettoServer.exe`, Microsoft `ASP.NET Core Runtime 8.0`, Custom Shaders Patch `CSP`, and track `fast_lane.ai`).
  - Auto-scans your `Downloads` folder or accepts dragged official archives to deploy **AssettoServer** into an isolated folder (keeping core game DLLs clean) and install **CSP** cleanly.
  - Offers 4 AI traffic density and speed presets tailored by driver skill level.

### 4. Pit-Wall Graphite Modern UI, 11 Languages & High-DPI (`v3.0.0`)
- **Modern WebView2 Desktop Interface (`v3.0.0`)**: Rebuilt with the **Pit-Wall Graphite** design system ([DESIGN.md](DESIGN.md)) — unobstructed 16:9 real car livery & circuit previews, racing-red sector indicators, crisp Dark / Light themes, and unified **AC LAN Launcher** branding & multi-resolution icon.
- **Live Language Switching (11 Languages)**: Supports **English, 简体中文, 繁體中文, 日本語, 한국어, Español, Français, Deutsch, Italiano, Português (Brasil), and Русский**. Auto-detects your Windows UI language on first launch and switches every menu, dialog, guide, and table header **instantly without restarting** via **Settings → Language**. The standalone installer also supports all 11 languages.
- **Per-Monitor V2 High-DPI Scaling**: Renders sharp typography and vector icons across **16:9 and 16:10** displays (`100%`–`200%+` scaling) and multi-monitor DPI transitions.
- **Built-in Diagnostics & Firewall Helper**: One-click Windows Firewall rule setup (`UDP 9600`, `TCP 9600`, `HTTP 8081`, `UDP 45678`) and network/DPI diagnostics.

---

## 📥 Download & Installation

### Option A: Pre-Built Releases (Recommended)
Download directly or view all assets on the **[Releases page](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest)**:
- **[`AC_LAN_Launcher_Setup_v3.0.0.exe`](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/AC_LAN_Launcher_Setup_v3.0.0.exe)** *(Standalone Installer & 1-Click Upgrader)*:
  - Installs to `%LOCALAPPDATA%\ACLanLauncher`, creates Desktop and Windows Start Menu shortcuts, and registers a standard uninstaller in Windows Apps & Features.
  - Re-running a newer installer automatically closes any running instance, upgrades in place, and preserves your existing `config.ini`.
- **[`ACLanLauncher.exe`](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/ACLanLauncher.exe)** *(Portable Single-EXE)*: No installation or registry changes — run directly from any folder.

> **Windows SmartScreen Note**: Because this independent open-source project does not use a paid commercial code-signing certificate, Windows Defender SmartScreen may show *"Windows protected your PC"* on first run. Click **More info → Run anyway**, or inspect the source code and compile locally in seconds using Option B.

### Option B: Build from Source (Developers Only)
Regular users do not need this — use the `.exe` files above. The `.bat` scripts only compile the source with Windows' built-in `csc.exe`; they do **not** require Python.
Windows 10 and 11 include the `.NET Framework 4.x` C# compiler (`csc.exe`) out of the box — no Visual Studio installation needed:
1. Clone or download this repository.
2. Open `AC_LAN_Launcher_Setup/` and run:
   - **`生成独立安装包EXE.bat`** → builds `Installer_EXE\AC_LAN_Launcher_Setup_v3.0.0.exe`
   - **`生成便携版EXE.bat`** → builds `ACLanLauncher_Portable\ACLanLauncher.exe`
   - **`安装_神力科莎启动器.bat`** → compiles and installs via a PowerShell setup wizard

---

## 🎮 Multiplayer Quick Start

1. **Prerequisites**: All players need a licensed Steam copy of *Assetto Corsa* with Steam running.
2. **Host a Server**:
   - Go to **LAN Multiplayer → Host LAN Room**, pick a track, select allowed cars, and configure session rules.
   - If friends cannot discover or reach your room, click **Allow LAN Firewall Ports** under **Settings**.
   - Click **Start Local Server**, then click **Host Join Local**.
3. **Join a Room**:
   - **Same LAN / Wi-Fi**: Open **LAN Multiplayer → Join LAN Room**, wait for auto-discovery or click **Refresh Room List**, select a car, and click **Direct Join Race**.
   - **Remote / Virtual LAN**: Connect all players via Radmin VPN, ZeroTier, or Tailscale, enter the host's virtual IP, click **Probe Room Info (HTTP)**, and join.
4. **AI Traffic Mode**:
   - Click **AI Setup Guide** on the Multiplayer tab and follow the 3-step deployment wizard (the host needs `AssettoServer` + `.NET 8 Runtime` + `CSP`; joining friends only need `CSP`).

---

## 📁 Repository Structure

```text
.
├── README.md                          # Main English documentation (this file)
├── README_ZH.md                       # Simplified Chinese documentation (简体中文说明)
├── LICENSE                            # MIT License
├── DESIGN.md                          # Pit-Wall Graphite v3.0.0 design system specification
├── ANTIGRAVITY_HANDOFF.md             # Architecture, C# 5.0 rules & developer handoff notes
├── TASK_DEVELOPMENT_LOG.txt           # Version changelog & troubleshooting history
└── AC_LAN_Launcher_Setup/
    ├── src/
    │   ├── ACLanLauncher.cs           # Entrypoint & WinForms fallback launcher (C# 5.0)
    │   ├── LauncherCore.cs            # Shared backend: AC scanner, race.ini, LAN server & MOD engine
    │   ├── WebViewHostForm.cs         # WebView2 desktop host & JS/C# bridge
    │   └── Localization.cs            # 11-language I18n engine & native font mapping
    ├── ui/                            # React + Vite + Tailwind + shadcn/ui single-file webview UI
    ├── scripts/
    │   ├── fetch_webview2.ps1         # Fetches WebView2Loader & managed assemblies for build
    │   └── generate_icon.ps1          # Generates synced multi-resolution app.ico
    ├── installer/
    │   ├── StandaloneSetup.cs         # Multilingual single-file installer & upgrader source
    │   ├── SetupWizard.ps1            # PowerShell GUI setup wizard
    │   ├── Uninstall.ps1              # GUI uninstaller script
    │   └── ACLanLauncher.iss          # Optional Inno Setup script
    ├── assets/
    │   ├── app.ico                    # Multi-resolution application icon (16x16 ~ 256x256)
    │   └── app.manifest               # Per-Monitor V2 DPI-awareness manifest
    ├── 生成独立安装包EXE.bat            # Build standalone installer EXE
    ├── 生成便携版EXE.bat               # Build portable EXE
    ├── 安装_神力科莎启动器.bat          # PowerShell GUI install launcher
    └── README.md                      # Bundled Chinese setup guide
```

### Developer Guidelines
If you modify the code or open a pull request, please follow the repository's build constraints (see [ANTIGRAVITY_HANDOFF.md](ANTIGRAVITY_HANDOFF.md)):
1. **Strict C# 5.0 Compatibility**: To compile with Windows' built-in `csc.exe`, avoid C# 6+ syntax (no `$"..."` interpolation, `?.`, `=>` expression-bodied members, `nameof()`, or `out var`).
2. **File Encoding**: Save all `.cs` and `.ps1` files as **UTF-8 with BOM + CRLF**.
3. **PowerShell 5.1 Compatibility**: Avoid curly quotes inside `.ps1` double-quoted strings; use ASCII brackets (`[]` / `【】`).
4. **Clean Commits**: Never commit compiled `.exe` binaries or personal `config.ini` files.

---

## 🤖 AI-Assisted Development Disclosure (Google Antigravity & Gemini)

This project was designed, implemented, refactored, and debugged in **Google Antigravity** with assistance from **Gemini** models:

- **Transparency**: Requirements, architecture review, source verification, and real-hardware Windows testing were performed by the human maintainer, with Google Antigravity and Gemini models assisting code generation, Per-Monitor V2 High-DPI refinement, and 11-language localization.
- **Independence**: This is an independent community open-source project and is **not affiliated with, sponsored by, or officially endorsed by Google or Google DeepMind**.

---

## ⚖️ Disclaimer & Compliance

- **Unofficial Community Tool**: Not affiliated with or endorsed by **Kunos Simulazioni S.r.l.** (*Assetto Corsa*), **505 Games**, or **Valve Corporation** (*Steam*). All trademarks belong to their respective owners.
- **No Copyrighted Third-Party Assets**: This repository contains **only original launcher source code, icons, build scripts, and documentation**. It does not redistribute any *Assetto Corsa* game files, official DLCs, third-party MODs, AssettoServer binaries, or Custom Shaders Patch (CSP) binaries.
- **Legitimate Software & Third-Party Licenses**: Requires a legitimate Steam installation of *Assetto Corsa*. External tools referenced by the setup wizard (AssettoServer, CSP, .NET Runtime, 7-Zip, Radmin VPN, ZeroTier, etc.) link directly to their official upstream sources and remain subject to their respective licenses.
- **Privacy & Security**: Zero telemetry, zero analytics, zero ads, and zero background services. Settings are stored locally in `%APPDATA%\ACLanLauncher\config.ini`, and multiplayer packets are sent only between participants when you host or join a session.

---

## 📄 License

Released under the **[MIT License](LICENSE)**. Contributions, bug reports, and pull requests are welcome!
