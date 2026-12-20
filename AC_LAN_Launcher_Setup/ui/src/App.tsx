import { useCallback, useEffect, useState } from "react"
import {
  Copy,
  ExternalLink,
  Flag,
  Globe,
  Moon,
  Package,
  Power,
  RefreshCw,
  Settings,
  Sun,
  Upload,
  Users,
  X,
} from "lucide-react"
import type {
  AiReadinessStatus,
  AppConfigData,
  ArchiveInspectResult,
  BootstrapPayload,
  HostServerRequest,
  JoinServerRequest,
  LanRoomItem,
  ProbeRoomResult,
  ServerRuntimeState,
  SinglePlayerLaunchRequest,
  ToastNotice,
} from "@/types/launcher"
import { invoke, onHostEvent, sendDroppedFiles } from "@/lib/bridge"
import { I18nProvider, useI18n } from "@/lib/i18n"
import { Button } from "@/components/ui/button"
import { ScrollArea } from "@/components/ui/scroll-area"
import { Separator } from "@/components/ui/separator"
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select"
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog"
import { StatusDot } from "@/components/StatusDot"
import { DrivePage } from "@/pages/DrivePage"
import { ModsPage } from "@/pages/ModsPage"
import { MultiplayerPage } from "@/pages/MultiplayerPage"
import { SettingsPage } from "@/pages/SettingsPage"
import { cn } from "@/lib/utils"

type NavId = "drive" | "mods" | "multiplayer" | "settings"

function toHtmlLang(code: string): string {
  if (code === "zh-CN") return "zh-Hans"
  if (code === "zh-TW") return "zh-Hant"
  return code || "en"
}

function LauncherShell({
  data,
  setData,
  onReload,
}: {
  data: BootstrapPayload
  setData: React.Dispatch<React.SetStateAction<BootstrapPayload | null>>
  onReload: () => Promise<void>
}) {
  const { t, tf } = useI18n()
  const [nav, setNav] = useState<NavId>("drive")
  const [serverLogs, setServerLogs] = useState<string[]>([])
  const [diagnostics, setDiagnostics] = useState("")
  const [toasts, setToasts] = useState<ToastNotice[]>([])
  const [dragActive, setDragActive] = useState(false)
  const [pendingArchive, setPendingArchive] = useState<ArchiveInspectResult | null>(null)
  const [installingArchive, setInstallingArchive] = useState(false)
  const [forcedModeSignal, setForcedModeSignal] = useState<{ mode: number; seq: number } | null>(null)

  const pushToast = useCallback(
    (title: string, description?: string, variant: ToastNotice["variant"] = "default") => {
      const id = `${Date.now()}_${Math.random().toString(36).slice(2, 7)}`
      setToasts((prev) => [...prev.slice(-3), { id, title, description, variant }])
      window.setTimeout(() => {
        setToasts((prev) => prev.filter((item) => item.id !== id))
      }, 4200)
    },
    []
  )

  // Sync dark/light class & BCP-47 lang attribute on <html>
  useEffect(() => {
    const root = document.documentElement
    if (data.config.darkTheme) {
      root.classList.add("dark")
    } else {
      root.classList.remove("dark")
    }
  }, [data.config.darkTheme])

  useEffect(() => {
    document.documentElement.lang = toHtmlLang(data.currentLanguage)
  }, [data.currentLanguage])

  // Subscribe to real-time host events from C#
  useEffect(() => {
    const unsubs = [
      onHostEvent<{ line: string }>("serverLog", (payload) => {
        if (payload?.line) {
          setServerLogs((prev) => [...prev.slice(-400), payload.line])
        }
      }),
      onHostEvent<ServerRuntimeState>("serverState", (st) => {
        setData((prev) => (prev ? { ...prev, serverState: st } : prev))
      }),
      onHostEvent<{ running: boolean }>("gameState", (st) => {
        setData((prev) => (prev ? { ...prev, gameRunning: Boolean(st?.running) } : prev))
      }),
      onHostEvent<LanRoomItem[]>("lanRooms", (rooms) => {
        setData((prev) => (prev ? { ...prev, rooms: Array.isArray(rooms) ? rooms : [] } : prev))
      }),
      onHostEvent("contentUpdated", () => {
        onReload()
      }),
      onHostEvent<ArchiveInspectResult>("archiveInspected", (res) => {
        if (!res) return
        if (res.detectedKind === "unknown") {
          pushToast(
            t("msg.archive_unrecognized_title", "Unrecognized Archive"),
            res.message || t("msg.archive_unrecognized_msg", "No AC MOD, AssettoServer, or CSP detected"),
            "warning"
          )
          return
        }
        setPendingArchive(res)
      }),
      onHostEvent<{ title: string; message: string; variant?: ToastNotice["variant"] }>("toast", (n) => {
        if (n?.title) pushToast(n.title, n.message, n.variant ?? "default")
      }),
    ]
    return () => unsubs.forEach((fn) => fn())
  }, [onReload, pushToast, setData, t])

  const refreshDiagnostics = useCallback(async () => {
    try {
      const txt = await invoke<string>("getDiagnostics")
      setDiagnostics(typeof txt === "string" ? txt : "")
    } catch {
      // ignore
    }
  }, [])

  useEffect(() => {
    if (nav === "settings") {
      refreshDiagnostics()
    }
  }, [nav, refreshDiagnostics])

  // Global drag-and-drop listeners
  useEffect(() => {
    let dragCounter = 0
    const onDragEnter = (e: DragEvent) => {
      e.preventDefault()
      dragCounter++
      setDragActive(true)
    }
    const onDragOver = (e: DragEvent) => {
      e.preventDefault()
    }
    const onDragLeave = (e: DragEvent) => {
      e.preventDefault()
      dragCounter = Math.max(0, dragCounter - 1)
      if (dragCounter === 0) setDragActive(false)
    }
    const onDrop = (e: DragEvent) => {
      e.preventDefault()
      dragCounter = 0
      setDragActive(false)
      if (e.dataTransfer?.files && e.dataTransfer.files.length > 0) {
        const sent = sendDroppedFiles(e.dataTransfer.files)
        if (!sent) {
          pushToast(t("ui.drop_overlay", "Archive drop"), "Desktop EXE required for archive drop", "warning")
        }
      }
    }
    window.addEventListener("dragenter", onDragEnter)
    window.addEventListener("dragover", onDragOver)
    window.addEventListener("dragleave", onDragLeave)
    window.addEventListener("drop", onDrop)
    return () => {
      window.removeEventListener("dragenter", onDragEnter)
      window.removeEventListener("dragover", onDragOver)
      window.removeEventListener("dragleave", onDragLeave)
      window.removeEventListener("drop", onDrop)
    }
  }, [pushToast, t])

  async function handleSetTheme(dark: boolean) {
    try {
      await invoke("setTheme", { darkTheme: dark })
      setData((prev) =>
        prev ? { ...prev, config: { ...prev.config, darkTheme: dark } } : prev
      )
    } catch (e) {
      pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
    }
  }

  async function handleSetLanguage(code: string) {
    try {
      const res = await invoke<{ currentLanguage: string; i18n: Record<string, string> }>(
        "setLanguage",
        { language: code }
      )
      const resolvedLang = res.currentLanguage || code
      setData((prev) =>
        prev
          ? {
              ...prev,
              currentLanguage: resolvedLang,
              i18n: res.i18n || prev.i18n,
              config: { ...prev.config, language: resolvedLang },
            }
          : prev
      )
      document.documentElement.lang = toHtmlLang(resolvedLang)
    } catch (e) {
      pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
    }
  }

  async function handleCopyIp() {
    try {
      await invoke("copyText", { text: data.localIp })
      pushToast(t("ui.copied", "Copied"), data.localIp, "success")
    } catch {
      navigator.clipboard?.writeText(data.localIp)
    }
  }

  async function handleConfirmInstallArchive() {
    if (!pendingArchive) return
    setInstallingArchive(true)
    try {
      const res = await invoke<{ message: string }>("commitInstallArchive", {
        archivePath: pendingArchive.archivePath,
        detectedKind: pendingArchive.detectedKind,
      })
      setPendingArchive(null)
      pushToast(t("msg.mod_install_ok_title", "Installed"), res?.message || "OK", "success")
      await onReload()
    } catch (e) {
      pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
    } finally {
      setInstallingArchive(false)
    }
  }

  const navItems: Array<{
    id: NavId
    label: string
    icon: typeof Flag
    meta?: string | number
    live?: boolean
  }> = [
    { id: "drive", label: t("ui.nav_drive", "Drive"), icon: Flag, meta: data.cars.length },
    { id: "mods", label: t("ui.nav_mods", "MOD Manager"), icon: Package, meta: data.mods.length },
    {
      id: "multiplayer",
      label: t("nav.multiplayer", "Multiplayer"),
      icon: Users,
      live: data.serverState.running,
      meta: data.serverState.running ? t("ui.server_live", "Live") : data.rooms.length > 0 ? data.rooms.length : undefined,
    },
    { id: "settings", label: t("ui.nav_settings", "Settings"), icon: Settings },
  ]

  const currentNavLabel = navItems.find((n) => n.id === nav)?.label ?? "Drive"

  return (
    <div className="flex h-screen w-screen overflow-hidden bg-background text-foreground">
      {/* Left Navigation Rail (240px on 4px grid) */}
      <aside className="w-60 shrink-0 border-r border-border bg-sidebar flex flex-col justify-between">
        <div>
          {/* Brand Header */}
          <div className="h-14 px-4 flex items-center justify-between border-b border-border">
            <div className="flex items-center gap-3 min-w-0">
              <div className="h-7 w-7 rounded-md border border-border bg-raised flex items-center justify-center shrink-0">
                <svg
                  width="14"
                  height="14"
                  viewBox="0 0 14 14"
                  fill="none"
                  aria-hidden="true"
                  className="text-foreground"
                >
                  <path d="M2 11.5L6.5 2.5H9L4.5 11.5H2Z" fill="currentColor" />
                  <path d="M7.5 11.5L10.2 6H12.2L9.5 11.5H7.5Z" fill="hsl(var(--primary))" />
                </svg>
              </div>
              <div className="min-w-0">
                <div className="text-sm font-semibold leading-tight text-foreground truncate">
                  AC LAN Launcher
                </div>
                <div className="text-xs font-mono tabular-nums text-muted-foreground leading-4">
                  v{data.version}
                </div>
              </div>
            </div>
          </div>

          {/* Primary Navigation */}
          <nav className="p-3 space-y-1">
            {navItems.map((item) => {
              const Icon = item.icon
              const active = nav === item.id
              return (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => setNav(item.id)}
                  className={cn(
                    "relative w-full h-9 flex items-center justify-between gap-2 px-3 rounded-lg text-[13px] font-medium transition-[background-color,color] duration-150 ease-out focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring",
                    active
                      ? "bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.04)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.06)]"
                      : "text-secondaryText hover:text-foreground hover:bg-accent/60"
                  )}
                >
                  {active && (
                    <span
                      aria-hidden="true"
                      className="absolute left-0 top-2 bottom-2 w-[2px] rounded-full bg-primary"
                    />
                  )}
                  <span className="flex items-center gap-2.5 min-w-0">
                    <span className="w-4 flex items-center justify-center shrink-0">
                      <Icon
                        className={cn(
                          "h-4 w-4 stroke-[1.5]",
                          active ? "text-foreground" : "text-muted-foreground"
                        )}
                      />
                    </span>
                    <span className="truncate">{item.label}</span>
                  </span>
                  {item.meta !== undefined && (
                    <span className="inline-flex items-center gap-1.5 text-xs font-mono tabular-nums text-muted-foreground shrink-0">
                      {item.live && <StatusDot tone="live" />}
                      <span className={cn(item.live && "text-positive")}>{item.meta}</span>
                    </span>
                  )}
                </button>
              )
            })}
          </nav>
        </div>

        {/* Bottom Status & Preferences */}
        <div className="p-4 border-t border-border space-y-3">
          <div className="rounded-lg border border-border bg-card p-3 space-y-2">
            <div className="flex items-center justify-between gap-2 text-xs">
              <span className="text-muted-foreground">Assetto Corsa</span>
              <span className="inline-flex items-center gap-1.5 font-medium text-foreground">
                <StatusDot tone={data.acValid ? "live" : "error"} />
                <span className={data.acValid ? "text-secondaryText" : "text-destructive"}>
                  {data.acValid ? t("ui.status_ready", "Ready") : t("ui.status_missing", "Missing")}
                </span>
              </span>
            </div>

            <Separator />

            <button
              type="button"
              onClick={handleCopyIp}
              className="w-full flex items-center justify-between gap-2 text-xs text-muted-foreground hover:text-foreground transition-colors duration-150 ease-out focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring rounded-sm"
            >
              <span>LAN IP</span>
              <span className="font-mono tabular-nums inline-flex items-center gap-1.5 text-foreground">
                {data.localIp}
                <Copy className="h-3.5 w-3.5 stroke-[1.5] text-muted-foreground" />
              </span>
            </button>
          </div>

          <div className="flex items-center gap-2">
            <Select value={data.currentLanguage} onValueChange={handleSetLanguage}>
              <SelectTrigger className="h-8 text-xs flex-1 rounded-md">
                <Globe className="h-4 w-4 stroke-[1.5] mr-1.5 text-muted-foreground shrink-0" />
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {data.languages.map((l) => (
                  <SelectItem key={l.code} value={l.code} className="text-xs">
                    {l.nativeName}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>

            <Button
              size="icon"
              variant="outline"
              onClick={() => handleSetTheme(!data.config.darkTheme)}
              className="h-8 w-8 shrink-0"
              title={t("set.lbl_theme", "Theme")}
            >
              {data.config.darkTheme ? (
                <Sun className="h-4 w-4 stroke-[1.5] text-secondaryText" />
              ) : (
                <Moon className="h-4 w-4 stroke-[1.5] text-secondaryText" />
              )}
            </Button>
          </div>
        </div>
      </aside>

      {/* Main Content Workspace */}
      <div className="flex-1 flex flex-col min-w-0">
        {/* Quiet Top Header (56px) */}
        <header className="h-14 shrink-0 border-b border-border px-6 flex items-center justify-between gap-4 bg-background">
          <div className="flex items-center gap-4 min-w-0">
            <h1 className="text-base font-semibold text-foreground truncate">
              {currentNavLabel}
            </h1>
            <span className="hidden sm:inline text-xs font-mono tabular-nums text-muted-foreground">
              {tf("ui.library_summary", data.cars.length, data.tracks.length)}
            </span>
            {data.gameRunning && (
              <span className="inline-flex items-center gap-1.5 text-xs font-medium text-positive">
                <StatusDot tone="live" />
                <span>{t("ui.game_running_tag", "acs.exe active")}</span>
              </span>
            )}
          </div>

          <div className="flex items-center gap-2 shrink-0">
            {data.gameRunning && (
              <Button
                size="sm"
                variant="destructive"
                onClick={async () => {
                  await invoke("closeGame")
                  pushToast(t("top.btn_close_game", "Close Game"), "acs.exe", "default")
                }}
              >
                <Power />
                {t("top.btn_close_game", "Close Game")}
              </Button>
            )}
            <Button
              size="sm"
              variant="ghost"
              onClick={async () => {
                try {
                  await invoke("launchSteam")
                } catch (e) {
                  pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                }
              }}
            >
              <ExternalLink className="text-muted-foreground" />
              Steam
            </Button>
            <Button
              size="sm"
              variant="ghost"
              onClick={async () => {
                try {
                  await invoke("launchOriginal")
                } catch (e) {
                  pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                }
              }}
              className="hidden md:inline-flex"
            >
              {t("top.btn_original", "Original")}
            </Button>
            <Button
              size="sm"
              variant="outline"
              onClick={async () => {
                await onReload()
                pushToast(
                  t("top.btn_rescan", "Rescan"),
                  tf("ui.library_summary", data.cars.length, data.tracks.length),
                  "success"
                )
              }}
            >
              <RefreshCw className="text-muted-foreground" />
              {t("top.btn_rescan", "Rescan")}
            </Button>
          </div>
        </header>

        {/* Scrollable Page Viewport */}
        <ScrollArea className="flex-1">
          <main key={nav} className="p-6 max-w-[1440px] mx-auto animate-view-enter">
            {nav === "drive" && (
              <DrivePage
                cars={data.cars}
                tracks={data.tracks}
                gameRunning={data.gameRunning}
                acValid={data.acValid}
                forcedModeSignal={forcedModeSignal}
                onLaunch={async (req: SinglePlayerLaunchRequest) => {
                  try {
                    await invoke("launchSinglePlayer", req)
                    pushToast(t("home.btn_start_sp", "Start Race"), `${req.carId} / ${req.trackId}`, "success")
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
              />
            )}

            {nav === "mods" && (
              <ModsPage
                mods={data.mods}
                onPickArchive={async () => {
                  try {
                    const res = await invoke<ArchiveInspectResult | null>("pickAndInspectArchive")
                    if (!res) return
                    if (res.detectedKind === "unknown") {
                      pushToast(
                        t("msg.archive_unrecognized_title", "Unrecognized Archive"),
                        res.message || "",
                        "warning"
                      )
                    } else {
                      setPendingArchive(res)
                    }
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onExportMods={async (folderPaths) => {
                  try {
                    const res = await invoke<{ path?: string }>("exportModsZip", { folderPaths })
                    if (res?.path) {
                      pushToast(t("mods.btn_export", "Export ZIP"), res.path, "success")
                    }
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onOpenFolder={async (folderPath) => {
                  await invoke("openFolder", { path: folderPath })
                }}
                onDeleteMods={async (folderPaths) => {
                  try {
                    await invoke("deleteMods", { folderPaths })
                    pushToast(t("mods.btn_delete", "Delete"), `${folderPaths.length}`, "success")
                    await onReload()
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onOpenUrl={async (url) => {
                  await invoke("openExternalUrl", { url })
                }}
              />
            )}

            {nav === "multiplayer" && (
              <MultiplayerPage
                cars={data.cars}
                tracks={data.tracks}
                rooms={data.rooms}
                localIp={data.localIp}
                playerName={data.config.playerName}
                defaultPort={data.config.defaultPort}
                defaultHttpPort={data.config.defaultHttpPort}
                confirmBeforeHost={data.config.confirmBeforeHost}
                acValid={data.acValid}
                gameRunning={data.gameRunning}
                serverState={data.serverState}
                aiStatus={data.aiStatus}
                serverLogs={serverLogs}
                onClearLogs={() => setServerLogs([])}
                onRefreshRooms={async () => {
                  await invoke("refreshRooms")
                  pushToast(t("join.btn_refresh", "Refresh"), "UDP 45678", "default")
                }}
                onProbeRoom={async (ip, httpPort) => {
                  try {
                    const res = await invoke<ProbeRoomResult>("probeRoom", { ip, httpPort })
                    pushToast(res.name || ip, res.track || "", "success")
                    return res
                  } catch (e) {
                    pushToast(t("join.probe_fail_title", "Probe Failed"), (e as Error).message, "destructive")
                    throw e
                  }
                }}
                onJoinServer={async (req: JoinServerRequest) => {
                  try {
                    await invoke("joinServer", req)
                    pushToast(t("join.btn_join", "Join Server"), `${req.ip}:${req.port}`, "success")
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onStartServer={async (req: HostServerRequest) => {
                  try {
                    setServerLogs([])
                    const st = await invoke<ServerRuntimeState>("startServer", req)
                    setData((prev) => (prev ? { ...prev, serverState: st } : prev))
                    pushToast(t("host.btn_start", "Start Server"), `${req.roomName} · ${req.port}`, "success")
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onStopServer={async () => {
                  const st = await invoke<ServerRuntimeState>("stopServer")
                  setData((prev) => (prev ? { ...prev, serverState: st } : prev))
                  pushToast(t("host.btn_stop", "Stop Server"), undefined, "default")
                }}
                onJoinOwnServer={async (carId, autoShifter) => {
                  try {
                    await invoke("joinOwnServer", { carId, autoShifter })
                    pushToast(t("host.btn_join_own", "Join Own Server"), `127.0.0.1:${data.serverState.port}`, "success")
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onCopyIp={handleCopyIp}
                onGoSinglePlayerWeekend={() => {
                  setForcedModeSignal({ mode: 4, seq: Date.now() })
                  setNav("drive")
                  pushToast(
                    t("home.mode.4", "Full Race Weekend"),
                    t("host.ai_freeroam_only_title", "Switched to Single-Player AI Race Weekend"),
                    "success"
                  )
                }}
                onOpenUrl={async (url) => {
                  await invoke("openExternalUrl", { url })
                }}
                onScanDownloadsAssettoServer={async () => {
                  try {
                    const res = await invoke<{ message: string; aiStatus: AiReadinessStatus }>(
                      "scanDownloadsAssettoServer"
                    )
                    if (res?.aiStatus) {
                      setData((prev) => (prev ? { ...prev, aiStatus: res.aiStatus } : prev))
                    }
                    pushToast("AssettoServer", res?.message || "OK", "success")
                    await onReload()
                  } catch (e) {
                    pushToast("AssettoServer", (e as Error).message, "warning")
                  }
                }}
                onImportAssettoServer={async () => {
                  try {
                    const res = await invoke<{ message: string; aiStatus: AiReadinessStatus }>(
                      "importAssettoServerFile"
                    )
                    if (res?.aiStatus) {
                      setData((prev) => (prev ? { ...prev, aiStatus: res.aiStatus } : prev))
                    }
                    if (res?.message) pushToast("AssettoServer", res.message, "success")
                    await onReload()
                  } catch (e) {
                    pushToast("AssettoServer", (e as Error).message, "destructive")
                  }
                }}
                onScanDownloadsCsp={async () => {
                  try {
                    const res = await invoke<{ message: string; aiStatus: AiReadinessStatus }>(
                      "scanDownloadsCsp"
                    )
                    if (res?.aiStatus) {
                      setData((prev) => (prev ? { ...prev, aiStatus: res.aiStatus } : prev))
                    }
                    pushToast("CSP", res?.message || "OK", "success")
                  } catch (e) {
                    pushToast("CSP", (e as Error).message, "warning")
                  }
                }}
                onImportCsp={async () => {
                  try {
                    const res = await invoke<{ message: string; aiStatus: AiReadinessStatus }>(
                      "importCspFile"
                    )
                    if (res?.aiStatus) {
                      setData((prev) => (prev ? { ...prev, aiStatus: res.aiStatus } : prev))
                    }
                    if (res?.message) pushToast("CSP", res.message, "success")
                  } catch (e) {
                    pushToast("CSP", (e as Error).message, "destructive")
                  }
                }}
                onRefreshAiStatus={async () => {
                  const st = await invoke<AiReadinessStatus>("getAiStatus")
                  setData((prev) => (prev ? { ...prev, aiStatus: st } : prev))
                }}
              />
            )}

            {nav === "settings" && (
              <SettingsPage
                config={data.config}
                languages={data.languages}
                currentLanguage={data.currentLanguage}
                diagnostics={diagnostics}
                onSaveSettings={async (cfg: AppConfigData) => {
                  try {
                    await invoke("saveSettings", cfg)
                    await onReload()
                    await refreshDiagnostics()
                    pushToast(t("set.save_ok_title", "Saved"), undefined, "success")
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onBrowseAcPath={async () => {
                  const res = await invoke<{ path: string | null }>("browseAcPath")
                  return res?.path ?? null
                }}
                onAutoDetectAcPath={async () => {
                  const res = await invoke<{ path: string | null }>("autoDetectAcPath")
                  if (res?.path) {
                    pushToast(t("set.detect_ok_title", "Detected"), res.path, "success")
                  } else {
                    pushToast(t("set.detect_fail_title", "Not Found"), undefined, "warning")
                  }
                  return res?.path ?? null
                }}
                onBrowseAssettoServer={async () => {
                  const res = await invoke<{ path: string | null }>("browseAssettoServerPath")
                  return res?.path ?? null
                }}
                onSetTheme={handleSetTheme}
                onSetLanguage={handleSetLanguage}
                onAddFirewallRules={async () => {
                  try {
                    await invoke("addFirewallRules")
                    pushToast(t("set.btn_firewall", "Firewall"), "9600 / 8081 / 45678", "success")
                  } catch (e) {
                    pushToast(t("common.error", "Error"), (e as Error).message, "destructive")
                  }
                }}
                onRestoreDefaults={async () => {
                  await invoke("restoreDefaults")
                  await onReload()
                  await refreshDiagnostics()
                  pushToast(t("set.restore_done_title", "Restored"), undefined, "success")
                }}
                onRefreshDiagnostics={refreshDiagnostics}
                onCopyDiagnostics={async () => {
                  await invoke("copyText", { text: diagnostics })
                  pushToast(t("ui.copied", "Copied"), undefined, "success")
                }}
              />
            )}
          </main>
        </ScrollArea>
      </div>

      {/* Global Drag & Drop Overlay (quiet graphite) */}
      {dragActive && (
        <div className="fixed inset-0 z-50 bg-background/85 backdrop-blur-sm flex items-center justify-center p-8 pointer-events-none">
          <div className="w-full max-w-lg rounded-xl border border-dashed border-foreground/30 bg-card p-10 text-center space-y-3">
            <Upload className="h-6 w-6 stroke-[1.5] text-foreground mx-auto" />
            <div className="text-base font-semibold text-foreground">
              {t("ui.drop_overlay", "Drop archive to install")}
            </div>
            <p className="text-xs text-muted-foreground">
              {t("mods.drop_banner", ".zip / .7z / .rar — Car MOD, Track MOD, AssettoServer, CSP")}
            </p>
          </div>
        </div>
      )}

      {/* Archive Install Confirm Dialog */}
      <Dialog open={Boolean(pendingArchive)} onOpenChange={(o) => !o && setPendingArchive(null)}>
        <DialogContent className="max-w-lg">
          <DialogHeader>
            <DialogTitle>{pendingArchive?.archiveName}</DialogTitle>
            <DialogDescription>
              <span className="font-mono text-xs">{pendingArchive?.detectedKind}</span>
            </DialogDescription>
          </DialogHeader>
          {pendingArchive && pendingArchive.items.length > 0 && (
            <ScrollArea className="max-h-56 rounded-lg border border-border p-2">
              <div className="space-y-1">
                {pendingArchive.items.map((it) => (
                  <div
                    key={it.targetRelPath}
                    className="flex items-center justify-between gap-3 text-xs px-3 py-2 rounded-md bg-raised/60"
                  >
                    <div className="min-w-0">
                      <div className="font-medium text-foreground truncate">
                        {it.name}
                      </div>
                      <div className="font-mono text-xs text-muted-foreground truncate">
                        {it.targetRelPath}
                      </div>
                    </div>
                    {it.alreadyExists && (
                      <span className="text-xs font-medium text-caution shrink-0">
                        {t("moddlg.status_overwrite", "Overwrite")}
                      </span>
                    )}
                  </div>
                ))}
              </div>
            </ScrollArea>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setPendingArchive(null)}>
              {t("common.cancel", "Cancel")}
            </Button>
            <Button disabled={installingArchive} onClick={handleConfirmInstallArchive}>
              {installingArchive ? "..." : t("moddlg.btn_ok", "Install")}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Quiet Toast Stack */}
      <div className="fixed bottom-4 right-4 z-50 flex flex-col gap-2 w-80 pointer-events-none">
        {toasts.map((item) => (
          <div
            key={item.id}
            className="pointer-events-auto rounded-lg border border-border bg-card px-4 py-3 shadow-[0_8px_24px_rgba(0,0,0,0.08)] dark:shadow-[0_12px_32px_rgba(0,0,0,0.45)] flex items-start justify-between gap-3 text-xs"
          >
            <div className="flex items-start gap-2.5 min-w-0">
              <StatusDot
                tone={
                  item.variant === "success"
                    ? "live"
                    : item.variant === "destructive"
                      ? "error"
                      : item.variant === "warning"
                        ? "caution"
                        : "idle"
                }
                className="mt-1.5"
              />
              <div className="min-w-0">
                <div className="font-medium text-foreground truncate">{item.title}</div>
                {item.description && (
                  <div className="text-muted-foreground text-xs break-words mt-0.5">
                    {item.description}
                  </div>
                )}
              </div>
            </div>
            <button
              type="button"
              onClick={() => setToasts((prev) => prev.filter((x) => x.id !== item.id))}
              className="text-muted-foreground hover:text-foreground shrink-0 transition-colors duration-150"
            >
              <X className="h-4 w-4 stroke-[1.5]" />
            </button>
          </div>
        ))}
      </div>
    </div>
  )
}

export default function App() {
  const [data, setData] = useState<BootstrapPayload | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const loadBootstrap = useCallback(async () => {
    try {
      const payload = await invoke<BootstrapPayload>("getBootstrap")
      setData(payload)
      setErr(null)
    } catch (e) {
      setErr((e as Error).message)
    }
  }, [])

  useEffect(() => {
    loadBootstrap()
  }, [loadBootstrap])

  if (err) {
    return (
      <div className="h-screen w-screen flex items-center justify-center bg-background text-foreground p-6">
        <div className="max-w-md rounded-xl border border-border bg-card p-6 space-y-3 text-center">
          <div className="text-sm font-semibold text-destructive">UI initialization failed</div>
          <div className="text-xs font-mono text-muted-foreground">{err}</div>
          <Button size="sm" onClick={loadBootstrap}>
            Retry
          </Button>
        </div>
      </div>
    )
  }

  if (!data) {
    return (
      <div className="h-screen w-screen flex items-center justify-center bg-background text-muted-foreground text-xs font-mono">
        Loading
      </div>
    )
  }

  return (
    <I18nProvider lang={data.currentLanguage} dict={data.i18n}>
      <LauncherShell data={data} setData={setData} onReload={loadBootstrap} />
    </I18nProvider>
  )
}
