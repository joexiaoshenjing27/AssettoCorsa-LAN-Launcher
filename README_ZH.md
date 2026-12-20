# AC LAN Launcher（神力科莎 Steam & 本地联机启动器）

[English](README.md) | **简体中文**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?logo=windows)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.x%20%2B%20WebView2-512BD4)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher)
[![Version](https://img.shields.io/badge/Release-v3.0.0-D91B42)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest)
[![Languages](https://img.shields.io/badge/Languages-11%20Supported-0EA5E9)](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher)
[![License](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Built with](https://img.shields.io/badge/Built%20with-Google%20Antigravity%20%26%20Gemini-4285F4)](https://antigravity.google)

## ⬇️ 直接下载（Windows 10 / 11）

<p align="center">
  <a href="https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/AC_LAN_Launcher_Setup_v3.0.0.exe"><img src="https://img.shields.io/badge/⬇_下载安装包-AC__LAN__Launcher__Setup__v3.0.0.exe-10B981?style=for-the-badge&logo=windows" alt="下载安装包"></a>
  <a href="https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/ACLanLauncher.exe"><img src="https://img.shields.io/badge/⬇_下载免安装版-ACLanLauncher.exe-0078D6?style=for-the-badge&logo=windows" alt="下载免安装版 EXE"></a>
</p>

| 文件 | 说明 |
|---|---|
| **[AC_LAN_Launcher_Setup_v3.0.0.exe](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/AC_LAN_Launcher_Setup_v3.0.0.exe)** *(推荐)* | 安装包——双击安装，自动创建桌面和开始菜单快捷方式，支持一键升级 |
| **[ACLanLauncher.exe](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/ACLanLauncher.exe)** | 免安装版——下载后双击即可运行 |

> ✅ 无需安装 Python 或任何其他软件，下载后双击即可使用。  
> ⚠️ 普通用户请不要使用仓库里的 `.bat` 文件或 “Source code (zip)”，它们仅供开发者从源码编译。

> 面向 **Steam 正版《神力科莎》(Assetto Corsa, AppID `244210`)** 的轻量级、零依赖 Windows 桌面启动器与局域网联机工具。  
> `v3.0.0` 采用全新 **WebView2 + React / Tailwind 现代桌面界面** 并完整打包进单文件 `.NET Framework 4.x` 可执行程序，**无需安装 Python、Node.js 或任何第三方运行库**，双击即可使用。
>
> *A lightweight, zero-dependency Windows desktop launcher, MOD manager, and LAN multiplayer hub for Steam **Assetto Corsa** — featuring a modern WebView2 UI embedded inside a single native `.NET Framework 4.x` executable.*

---

## ✨ 核心功能亮点

### 1. 主页 · 单人游戏一键直开
- **自动检测 Steam 游戏路径**（支持多盘符 `libraryfolders.vdf` 扫描）与 Steam64 GUID。
- **自带 / 官方 DLC / 用户 MOD 矢量图标标注**：下拉列表自带彩色图标徽章与来源筛选，一眼区分原版与 MOD 内容。
- **完整比赛阶段与物理规则**：支持最快圈速、练习赛、冲刺赛、正赛、完整比赛周末，内置新手/标准/硬核预设，支持 ABS、TC、稳定性、自动离合、自动换挡、暖胎毯、胎耗、油耗、车损、赛道限制等全部参数。
- **实时运行状态监控**：启动按钮自动同步 `acs.exe` 运行状态，支持一键启动/关闭游戏。

### 2. MOD 浏览、拖拽安装与一键打包分享
- **全局拖拽安装**：直接将车辆/赛道 MOD 压缩包（原生支持 `.zip`，安装 7-Zip 后支持 `.7z`/`.rar`）拖入窗口任意位置，自动解析结构并弹窗确认安装。
- **安全管理与删除**：仅展示用户 MOD，自动保护游戏本体与官方 DLC 不被误删。
- **一键导出分享给好友**：支持单选或多选已安装的 MOD，导出为标准目录结构的 `.zip`，好友拖进本启动器即可秒装同款 MOD。
- **热门 MOD 社区直达**：内置 Overtake.gg、Assetto World、Vosán、SRP 首都高、RSS、VRC 等常用站点入口。

### 3. 本地联机（局域网 / Radmin VPN / ZeroTier）与 AI 车流模式
- **自动发现局域网房间 + 主动刷新**：多网卡子网定向广播 + `刷新房间列表` 主动探测，自动显示房主 IP、赛道、所需 **MOD / DLC 名称** 与允许车辆。
- **可靠直连防跳原版启动器**：自动探测房主 HTTP `/INFO` 校验连通性、补全 `steam_appid.txt (244210)` 与 `race.ini` 完整参数，避免点击进房却跳回原版启动界面的常见问题。
- **一键开服 + 端口残留自动清理**：自动生成 `server_cfg.ini` / `entry_list.ini` 并管理 `acServer.exe`，开服前自动清理残留服务端进程避免 `9600` 端口冲突，支持房主自选出战车辆本机一键加入。
- **联机 AI 人机 (AssettoServer 车流模式) 保姆级部署向导**：
  - 内置 4 项环境实时自检（`AssettoServer.exe`、微软 `ASP.NET Core Runtime 8.0`、`CSP` 补丁、赛道 `fast_lane.ai` 路线）。
  - 下载官方压缩包后无需手动解压找路径，支持**自动扫描“下载”夹 / 拖入压缩包一键部署**（自动隔离安装 `AssettoServer` 避免破坏游戏目录 DLL，自动安装 `CSP` 到游戏根目录）。
  - 提供 4 档玩家水平对应的 AI 车流速度与密度配置。

### 4. Pit-Wall Graphite 现代界面、11 国语言与高分屏适配 (`v3.0.0`)
- **全新 WebView2 现代桌面界面 (`v3.0.0`)**：基于 **Pit-Wall Graphite** 设计系统（见 [DESIGN.md](DESIGN.md)）全面重构——16:9 车辆涂装与赛道实景预览、赛道红计时指示线、克制精致的深/浅双主题，以及全端统一的 **AC LAN Launcher** 命名与多分辨率图标。
- **全球 11 种热门语言实时切换**：支持 **简体中文、繁體中文、English、日本語、한국어、Español、Français、Deutsch、Italiano、Português (Brasil)、Русский**，首次启动自动匹配系统语言，可在 **【启动器设置 → 界面语言 / Language】** 中即时切换并永久保存；独立安装程序同样支持 11 种语言切换。
- **Per-Monitor V2 原生高 DPI 支持**：完整适配 16:9 与 16:10 高分屏（100% / 125% / 150% / 175% / 200% 缩放）及多屏跨屏拖动，字体与矢量图标全程清晰不发糊。
- **内置防火墙与诊断面板**：一键放行 Windows 防火墙端口（`9600` / `8081` / `45678`），支持网络/DPI 实时诊断。

---

## 📥 下载与安装

### 方式一：直接下载预编译安装包（推荐）
直接点击下方链接，或前往 **[Releases 页面](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest)** 下载最新版：
- **[`AC_LAN_Launcher_Setup_v3.0.0.exe`](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/AC_LAN_Launcher_Setup_v3.0.0.exe)**（单文件独立安装包）：
  - 双击安装到本机（默认 `%LOCALAPPDATA%\ACLanLauncher`），自动创建**桌面快捷方式**、**Windows 开始菜单项**及系统卸载入口。
  - 后续升级直接双击新版安装包即可**自动关闭旧版并无缝覆盖升级**，完整保留所有个人配置。
- **[`ACLanLauncher.exe`](https://github.com/joexiaoshenjing27/AssettoCorsa-LAN-Launcher/releases/latest/download/ACLanLauncher.exe)**（便携版）：免安装、不写注册表，解压即用。

> **关于 Windows SmartScreen 提示**：由于本工具为个人开源项目、未购买商业代码签名证书，首次运行预编译 EXE 时 Windows 可能会提示“已保护你的电脑”。你可以点击 **“更多信息 → 仍要运行”**，或者采用下方“方式二”直接审阅源码并在本机 3 秒原生编译。

### 方式二：从源码本地编译（仅限开发者）
普通用户无需此步骤，请直接下载上方的 `.exe` 文件。`.bat` 脚本仅调用 Windows 自带 `csc.exe` 编译，**不需要安装 Python**。
Windows 10 / 11 系统自带 `.NET Framework 4.x` 编译器（`csc.exe`），无需安装 Visual Studio：
1. 克隆或下载本仓库压缩包并解压。
2. 进入 `AC_LAN_Launcher_Setup/` 目录：
   - 双击 **`生成独立安装包EXE.bat`** → 生成单文件安装包 `Installer_EXE\AC_LAN_Launcher_Setup_v3.0.0.exe`
   - 双击 **`生成便携版EXE.bat`** → 生成绿色便携版 `ACLanLauncher_Portable\ACLanLauncher.exe`
   - 双击 **`安装_神力科莎启动器.bat`** → 使用 PowerShell 图形向导在本机编译并直接安装

---

## 🎮 局域网 / 异地联机快速上手

1. **前置条件**：所有参与玩家需在 Steam 上安装正版 *Assetto Corsa*，并在启动器内打开 Steam 客户端。
2. **房主开服**：
   - 打开 **【本地联机 → 主持局域网房间】**，选择赛道、勾选允许的车辆与比赛规则。
   - 若好友搜不到或连不上，先在 **【启动器设置】** 中点击 **【一键放行联机防火墙端口】**。
   - 点击 **【启动本地联机房】**，再点 **【本机一键加入】** 即可进房。
3. **好友加入**：
   - **同局域网 / 同 Wi-Fi**：打开 **【本地联机 → 加入局域网房间】**，等待自动发现或点 **【刷新房间列表】**，选中房间后选车点击 **【立即直连加入比赛】**。
   - **异地联机**：双方安装 Radmin VPN 或 ZeroTier 加入同一虚拟局域网，输入房主虚拟 IP 点击 **【探测房间信息 (HTTP)】** 后即可进房。
4. **联机 AI 车流模式**：
   - 在联机页点击 **【AI 安装教程】**，按界面 3 步引导下载并点击 **【自动扫描“下载”夹 / 一键安装】** 即可完成全部配置（房主需装 `AssettoServer` + `.NET 8` + `CSP`，进房好友只需装 `CSP`）。

---

## 📁 仓库目录结构

```text
.
├── README.md                          # 英文主说明文档
├── README_ZH.md                       # 简体中文说明文档（本文件）
├── LICENSE                            # MIT 开源协议
├── DESIGN.md                          # Pit-Wall Graphite v3.0.0 设计系统规范
├── ANTIGRAVITY_HANDOFF.md             # 架构设计、C# 5.0 语法与编码开发规范
├── TASK_DEVELOPMENT_LOG.txt           # 完整版本迭代与问题修复日志
└── AC_LAN_Launcher_Setup/
    ├── src/
    │   ├── ACLanLauncher.cs           # 入口与 WinForms 回退界面 (C# 5.0)
    │   ├── LauncherCore.cs            # 共享核心逻辑：扫描、race.ini、联机开服与 MOD 引擎
    │   ├── WebViewHostForm.cs         # WebView2 桌面宿主与前后端桥接
    │   └── Localization.cs            # 全球 11 种语言包与本地化字体管理 (I18n)
    ├── ui/                            # React + Vite + Tailwind + shadcn/ui 单文件前端界面
    ├── scripts/
    │   ├── fetch_webview2.ps1         # 构建时获取 WebView2 运行库与托管程序集
    │   └── generate_icon.ps1          # 生成与界面同步的多分辨率 app.ico
    ├── installer/
    │   ├── StandaloneSetup.cs         # 单文件自解压安装/无缝升级程序源码
    │   ├── SetupWizard.ps1            # PowerShell 图形化安装向导
    │   ├── Uninstall.ps1              # 图形化卸载脚本
    │   └── ACLanLauncher.iss          # 可选 Inno Setup 打包脚本
    ├── assets/
    │   ├── app.ico                    # 多分辨率应用图标 (16x16 ~ 256x256)
    │   └── app.manifest               # Per-Monitor V2 高 DPI 感知清单
    ├── 生成独立安装包EXE.bat            # 一键编译单文件安装包
    ├── 生成便携版EXE.bat               # 一键编译绿色便携版
    ├── 安装_神力科莎启动器.bat          # PowerShell 图形安装入口
    └── README.md                      # 安装包随附简体中文说明
```

### 开发者注意事项（编译规范）
如需二次开发或提交 PR，请务必遵守项目内置编译约束（详见 [ANTIGRAVITY_HANDOFF.md](ANTIGRAVITY_HANDOFF.md)）：
1. **严格遵循 C# 5.0 语法**：为兼容 Windows 内置 `csc.exe`，禁止使用 C# 6+ 语法（如 `$"..."`、`?.`、`=>` 表达式体、`nameof()`、`out var` 等）。
2. **统一文件编码**：所有 `.cs` 和 `.ps1` 文件必须保存为 **UTF-8 with BOM + CRLF**。
3. **PowerShell 5.1 规范**：`.ps1` 双引号字符串中禁止使用中文弯引号 `“` `”`，请改用 `【】` 或 `[]`。

---

## 🤖 AI 辅助开发声明 (Built with Google Antigravity & Gemini)

本项目在 **Google Antigravity** 开发环境中借助 **Gemini** 模型协作完成架构设计、代码实现、高 DPI 适配与问题排查：

- **开发透明度**：核心代码、安装程序与文档均由人工需求定义、审查并在真实 Windows 环境下实机编译验证，同时借助 Google Antigravity 与 Gemini 模型提升工程效率。
- **独立性与责任声明**：本项目为社区维护的独立开源工具，**与 Google、Google DeepMind 无官方隶属或背书关系**；所有代码均以源码形式公开，由项目维护者与开源社区负责审查、测试与后续维护。

---

## ⚖️ 商标、版权与合规声明 (Disclaimer & Compliance)

- **非官方工具**：本项目与 **Kunos Simulazioni**（*Assetto Corsa* 开发商）、**505 Games** 及 **Valve Corporation**（*Steam*）无任何官方关联或赞助关系；所有相关商标版权归其各自所有者所有。
- **不含任何受版权保护的第三方资产**：本仓库**仅包含原创启动器源码、图标、构建脚本与文档**，不包含任何《神力科莎》游戏文件、官方 DLC、第三方 MOD、AssettoServer 程序或 Custom Shaders Patch (CSP) 二进制文件。
- **正版与第三方软件条款**：使用本工具需要拥有 Steam 正版《神力科莎》。向导中引用的第三方组件（如 AssettoServer、CSP、.NET Runtime、7-Zip、Radmin VPN、ZeroTier 等）均直接跳转至其官方网站，请用户自行遵守对应软件的许可协议。
- **隐私与安全**：本程序**零遥测、零联网上报、无广告、无后台驻留服务**；所有设置均仅保存在本机 `%APPDATA%\ACLanLauncher\config.ini`，联机通信仅在你主动建房或加入房间时在局域网/指定 IP 间进行。

---

## 📄 开源许可 (License)

本项目基于 **[MIT License](LICENSE)** 开源，欢迎自由使用、修改、二次分发与提交 Issue / Pull Request！
