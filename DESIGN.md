# Design System: Assetto Corsa Steam & LAN Launcher
**Version:** 3.0.0 — Pit-Wall Graphite (Unslop Calibrated)

## 1. Design Direction
- **Product:** A Windows desktop race launcher, MOD manager, and LAN server controller for Assetto Corsa drivers who want fast solo AI races and friction-free local multiplayer.
- **Character:** Taut, mechanical, composed.
- **World:** Night-shift pit-wall timing monitors and matte paddock garages — graphite surfaces, crisp 8% hairlines, racing red reserved strictly for ignition and active indicators, and real car liveries / circuit photography carrying the visual saturation.
- **Moments:**
  1. **Paddock Staging Pair (Drive):** Unobstructed 16:9 car livery & circuit preview frames with quiet graphite chrome around them.
  2. **LAN Timing Board & Pit Console (Multiplayer):** Clear table state hierarchy (header, idle, hover, selected, keyboard focus) paired with a theme-aware monospace console.
- **Signature Detail:** **Pit-Lane Sector Indicator** — a `2px` vertical racing-red hairline accent on active navigation & selection rows, paired with a static `6px` solid status dot (`live` / `armed` / `caution` / `error` / `idle`) and tabular monospace readouts.

## 2. Color Palette & Roles

### Dark Mode (Graphite Pit-Wall)
- **Sidebar (`#0F0F10`)**: Deepest rail surface (`--sidebar`).
- **Page Canvas (`#141415`)**: Primary workspace backdrop (`--background`).
- **Card Surface (`#19191B`)**: Elevated containers with hairline borders and zero drop shadows (`--card`).
- **Raised Control (`#232325`)**: Inputs, active navigation rows, and selected items with `inset 0 1px 0 rgba(255,255,255,0.06)` top highlight (`--raised`).
- **Terminal Well (`#0D0D0E`)**: Recessed server log & diagnostics area (`--terminal`).
- **Hairline Border**: `rgba(237, 237, 237, 0.08)` (`--border`), inputs `rgba(237, 237, 237, 0.12)` (`--input`).
- **Text Roles**: Primary `#EDEDED`, Secondary `#A1A1A6`, Muted `#85858B`.
- **Single Accent**: Racing Red `#D91B42` (`>5.0:1` with white text), reserved for primary launch/server CTAs and the `2px` active sector line.
- **Toned Semantics**: Positive `#4CC38A`, Caution `#E5A93C`, Destructive `#E5484D`.

### Light Mode (Daylight Paddock)
- **Sidebar / Raised / Terminal (`#F4F4F5`)**, **Page Canvas (`#FAFAFA`)**, **Card (`#FFFFFF`)**.
- **Hairline Border**: `rgba(23, 23, 23, 0.09)`, small neutral elevation `0 1px 2px rgba(0, 0, 0, 0.04)`.
- **Text Roles**: Primary `#171717`, Secondary `#525252`, Muted `#6E6E73`.
- **Single Accent**: Deep Racing Red `#C8163B` (`>5.5:1` contrast).

## 3. Typography & CJK Rules
- **Script-Aware Font Stacks**: Dynamically sets `<html lang="zh-Hans|zh-Hant|ja|ko|...">` and prioritizes native script families (`Microsoft YaHei UI` / `Microsoft JhengHei UI` / `Yu Gothic UI` / `Malgun Gothic` / `Segoe UI`) with `Cascadia Mono` / `JetBrains Mono` / `Consolas` for `tabular-nums` figures.
- **CJK Line Breaking**: `line-break: strict` for Chinese & Japanese, `word-break: keep-all; overflow-wrap: anywhere` for Korean, `text-wrap: balance` on headings.
- **Scale & Discipline**: Body `14px` (`1.55` line height), controls `13px`, minimum readable label/meta `12px` (zero `10px` micro-text), weights `400 / 500 / 600`, zero italic, zero negative tracking on small text, zero uppercase tracked labels.

## 4. Spacing, Radii, Icons & Motion
- **4px Grid**: `240px` sidebar (`w-60`), `56px` top bar (`h-14`), `24px` page padding (`p-6`), `20px` card padding (`p-5`), uniform `36px` (`h-9`) form inputs/selects/rows, `44px` (`h-11`) primary launch CTAs.
- **Nested Radii**: Cards `12px` (`rounded-xl`), controls/rows `8px` (`rounded-lg`), compact buttons/tags `6px` (`rounded-md`) or `4px` (`rounded-sm`).
- **Icons**: Lucide `16px` (`h-4 w-4`) at `1.5` stroke everywhere, inheriting text role colors (no colored decorative card icons, no `Sparkles`, no emoji).
- **Motion**: Single curve `cubic-bezier(0.22, 1, 0.36, 1)` at `150ms` for interactive feedback (`active:scale-[0.98]`), explicit property transitions only (zero `transition-all`, zero `animate-pulse`, zero `hover:scale`).
