import { useEffect, useMemo, useRef, useState } from "react"
import {
  AlertTriangle,
  ArrowRight,
  Copy,
  Download,
  ExternalLink,
  FolderSearch,
  Lock,
  Play,
  RefreshCw,
  Search,
  Square,
  Trash2,
} from "lucide-react"
import type {
  AiReadinessStatus,
  CarItem,
  ContentOrigin,
  HostServerRequest,
  JoinServerRequest,
  LanRoomItem,
  ProbeRoomResult,
  ServerRuntimeState,
  TrackItem,
} from "@/types/launcher"
import { useI18n } from "@/lib/i18n"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Switch } from "@/components/ui/switch"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Checkbox } from "@/components/ui/checkbox"
import { ScrollArea } from "@/components/ui/scroll-area"
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select"
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table"
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog"
import { OriginBadge } from "@/components/OriginBadge"
import { StatusDot } from "@/components/StatusDot"
import { cn } from "@/lib/utils"

const WEATHER_OPTIONS = [
  "3_clear",
  "4_mid_clear",
  "5_light_clouds",
  "6_mid_clouds",
  "7_heavy_clouds",
  "1_heavy_fog",
  "2_light_fog",
]

interface MultiplayerPageProps {
  cars: CarItem[]
  tracks: TrackItem[]
  rooms: LanRoomItem[]
  localIp: string
  playerName: string
  defaultPort: number
  defaultHttpPort: number
  confirmBeforeHost: boolean
  acValid: boolean
  gameRunning: boolean
  serverState: ServerRuntimeState
  aiStatus: AiReadinessStatus
  serverLogs: string[]
  onClearLogs: () => void
  onRefreshRooms: () => Promise<void>
  onProbeRoom: (ip: string, httpPort: number) => Promise<ProbeRoomResult>
  onJoinServer: (req: JoinServerRequest) => Promise<void>
  onStartServer: (req: HostServerRequest) => Promise<void>
  onStopServer: () => Promise<void>
  onJoinOwnServer: (carId: string, autoShifter: boolean) => Promise<void>
  onCopyIp: () => Promise<void>
  onGoSinglePlayerWeekend: () => void
  onOpenUrl: (url: string) => Promise<void>
  onScanDownloadsAssettoServer: () => Promise<void>
  onImportAssettoServer: () => Promise<void>
  onScanDownloadsCsp: () => Promise<void>
  onImportCsp: () => Promise<void>
  onRefreshAiStatus: () => Promise<void>
}

export function MultiplayerPage({
  cars,
  tracks,
  rooms,
  localIp,
  playerName,
  defaultPort,
  defaultHttpPort,
  confirmBeforeHost,
  acValid,
  gameRunning,
  serverState,
  aiStatus,
  serverLogs,
  onClearLogs,
  onRefreshRooms,
  onProbeRoom,
  onJoinServer,
  onStartServer,
  onStopServer,
  onJoinOwnServer,
  onCopyIp,
  onGoSinglePlayerWeekend,
  onOpenUrl,
  onScanDownloadsAssettoServer,
  onImportAssettoServer,
  onScanDownloadsCsp,
  onImportCsp,
  onRefreshAiStatus,
}: MultiplayerPageProps) {
  const { t, tf } = useI18n()
  const [activeSubTab, setActiveSubTab] = useState("join")

  // Join State
  const [selectedRoomKey, setSelectedRoomKey] = useState("")
  const [joinIp, setJoinIp] = useState("127.0.0.1")
  const [joinPort, setJoinPort] = useState(defaultPort || 9600)
  const [joinHttpPort, setJoinHttpPort] = useState(defaultHttpPort || 8081)
  const [joinPassword, setJoinPassword] = useState("")
  const [joinRoomName, setJoinRoomName] = useState("AC LAN Room")
  const [joinTrack, setJoinTrack] = useState("")
  const [joinTrackConfig, setJoinTrackConfig] = useState("")
  const [joinIsAi, setJoinIsAi] = useState(false)
  const [joinAllowedCarIds, setJoinAllowedCarIds] = useState<string[]>([])
  const [joinCarId, setJoinCarId] = useState("")
  const [joinAutoShifter, setJoinAutoShifter] = useState(false)
  const [probing, setProbing] = useState(false)
  const [joining, setJoining] = useState(false)

  // Host State
  const [useAssettoServer, setUseAssettoServer] = useState(false)
  const [roomName, setRoomName] = useState(() =>
    tf("host.default_room_name", playerName || "Driver")
  )
  const [hostTrackOrigin] = useState<"all" | ContentOrigin>("all")
  const [hostTrackKey, setHostTrackKey] = useState("")
  const [maxClients, setMaxClients] = useState(12)
  const [usePassword, setUsePassword] = useState(false)
  const [hostPassword, setHostPassword] = useState("")
  const [hostPort, setHostPort] = useState(defaultPort || 9600)
  const [hostHttpPort, setHostHttpPort] = useState(defaultHttpPort || 8081)
  const [hostMode, setHostMode] = useState(3) // 0=Practice,1=Sprint,2=Practice+Race,3=Weekend
  const [savedHumanMode, setSavedHumanMode] = useState(3)
  const [practiceMin, setPracticeMin] = useState(15)
  const [qualifyMin, setQualifyMin] = useState(10)
  const [raceLaps, setRaceLaps] = useState(5)
  const [weather, setWeather] = useState("3_clear")
  const [timeIndex, setTimeIndex] = useState(2)
  const [absIndex, setAbsIndex] = useState(1)
  const [tcIndex, setTcIndex] = useState(1)
  const [tyreWear, setTyreWear] = useState(100)
  const [fuelRate, setFuelRate] = useState(100)
  const [damage, setDamage] = useState(50)
  const [tyresOut, setTyresOut] = useState(2)
  const [stability, setStability] = useState(false)
  const [autoClutch, setAutoClutch] = useState(true)
  const [autoShifter, setAutoShifter] = useState(true)
  const [blankets, setBlankets] = useState(true)
  const [aiDifficulty, setAiDifficulty] = useState(1)
  const [aiCount, setAiCount] = useState(12)

  const [hostCarOrigin, setHostCarOrigin] = useState<"all" | ContentOrigin>("all")
  const [hostCarSearch, setHostCarSearch] = useState("")
  const [selectedHostCarIds, setSelectedHostCarIds] = useState<string[]>([])
  const [hostMyCarId, setHostMyCarId] = useState("")

  const [aiWizardOpen, setAiWizardOpen] = useState(false)
  const [hostConfirmOpen, setHostConfirmOpen] = useState(false)
  const [startingServer, setStartingServer] = useState(false)
  const logEndRef = useRef<HTMLDivElement | null>(null)

  useEffect(() => {
    logEndRef.current?.scrollIntoView({ behavior: "smooth" })
  }, [serverLogs.length])

  useEffect(() => {
    if (!hostTrackKey && tracks.length > 0) {
      setHostTrackKey(tracks[0].fullKey)
    }
  }, [tracks, hostTrackKey])

  useEffect(() => {
    if (selectedHostCarIds.length === 0 && cars.length > 0) {
      setSelectedHostCarIds([cars[0].id])
      setHostMyCarId(cars[0].id)
    }
  }, [cars, selectedHostCarIds.length])

  useEffect(() => {
    if (selectedHostCarIds.length > 0 && !selectedHostCarIds.includes(hostMyCarId)) {
      setHostMyCarId(selectedHostCarIds[0])
    }
  }, [selectedHostCarIds, hostMyCarId])

  useEffect(() => {
    if (!joinCarId && cars.length > 0) {
      setJoinCarId(cars[0].id)
    }
  }, [cars, joinCarId])

  const selectedHostTrack = useMemo(
    () => tracks.find((tr) => tr.fullKey === hostTrackKey) ?? tracks[0] ?? null,
    [tracks, hostTrackKey]
  )

  const filteredHostTracks = useMemo(() => {
    return tracks.filter((tr) => hostTrackOrigin === "all" || tr.origin === hostTrackOrigin)
  }, [tracks, hostTrackOrigin])

  const filteredHostCars = useMemo(() => {
    const q = hostCarSearch.trim().toLowerCase()
    return cars.filter((c) => {
      if (hostCarOrigin !== "all" && c.origin !== hostCarOrigin) return false
      if (!q) return true
      return c.displayName.toLowerCase().includes(q) || c.id.toLowerCase().includes(q)
    })
  }, [cars, hostCarOrigin, hostCarSearch])

  const hostCarSet = useMemo(() => new Set(selectedHostCarIds), [selectedHostCarIds])

  const hostHasModContent = useMemo(() => {
    if (selectedHostTrack?.origin === 2) return true
    return cars.some((c) => hostCarSet.has(c.id) && c.origin === 2)
  }, [selectedHostTrack, cars, hostCarSet])

  const joinCarOptions = useMemo(() => {
    if (joinAllowedCarIds.length === 0) {
      return cars.map((c) => ({ id: c.id, label: c.displayName, missing: false }))
    }
    return joinAllowedCarIds.map((id) => {
      const found = cars.find((c) => c.id.toLowerCase() === id.toLowerCase())
      return {
        id,
        label: found ? found.displayName : `${id} (Missing MOD)`,
        missing: !found,
      }
    })
  }, [cars, joinAllowedCarIds])

  function handleEngineToggle(aiMode: boolean) {
    setUseAssettoServer(aiMode)
    if (aiMode) {
      setSavedHumanMode(hostMode)
      setHostMode(0) // Practice only for AssettoServer AI Traffic
    } else {
      setHostMode(savedHumanMode)
    }
  }

  function selectRoom(room: LanRoomItem) {
    setSelectedRoomKey(room.key)
    setJoinIp(room.hostIp)
    setJoinPort(room.port)
    setJoinHttpPort(room.httpPort)
    setJoinRoomName(room.name)
    setJoinTrack(room.track)
    setJoinTrackConfig(room.trackConfig)
    setJoinIsAi(room.isAiServer)
    const carList = room.cars
      ? room.cars
          .split(";")
          .map((x) => x.trim())
          .filter(Boolean)
      : []
    setJoinAllowedCarIds(carList)
    if (carList.length > 0) setJoinCarId(carList[0])
  }

  async function handleProbe() {
    setProbing(true)
    try {
      const info = await onProbeRoom(joinIp.trim(), joinHttpPort)
      setJoinRoomName(info.name || "AC LAN Room")
      setJoinTrack(info.track || "")
      setJoinTrackConfig(info.trackConfig || "")
      if (info.cars && info.cars.length > 0) {
        setJoinAllowedCarIds(info.cars)
        setJoinCarId(info.cars[0])
      }
    } finally {
      setProbing(false)
    }
  }

  async function handleJoin() {
    setJoining(true)
    try {
      await onJoinServer({
        ip: joinIp.trim(),
        port: joinPort,
        httpPort: joinHttpPort,
        carId: joinCarId,
        trackId: joinTrack,
        trackConfig: joinTrackConfig,
        password: joinPassword,
        roomName: joinRoomName,
        autoShifter: joinAutoShifter,
        isAiRoom: joinIsAi,
      })
    } finally {
      setJoining(false)
    }
  }

  function buildHostRequest(): HostServerRequest {
    return {
      useAssettoServer,
      roomName: roomName.trim() || "AC LAN Room",
      trackId: selectedHostTrack?.id || "",
      trackConfig: selectedHostTrack?.config || "",
      carIds: selectedHostCarIds,
      maxClients,
      usePassword,
      password: usePassword ? hostPassword.trim() : "",
      port: hostPort,
      httpPort: hostHttpPort,
      mode: useAssettoServer ? 0 : hostMode,
      practiceMin,
      qualifyMin,
      raceLaps,
      weather,
      timeIndex,
      absIndex,
      tcIndex,
      tyreWear,
      fuelRate,
      damage,
      tyresOut,
      stability,
      autoClutch,
      autoShifter,
      blankets,
      aiDifficultyIndex: aiDifficulty,
      aiCount,
    }
  }

  async function executeStartServer() {
    setStartingServer(true)
    try {
      await onStartServer(buildHostRequest())
      setHostConfirmOpen(false)
    } finally {
      setStartingServer(false)
    }
  }

  function handleStartClick() {
    if (confirmBeforeHost) {
      setHostConfirmOpen(true)
    } else {
      executeStartServer()
    }
  }

  const hostModeLabels = [
    t("host.mode.0", "Practice"),
    t("host.mode.1", "Sprint"),
    t("host.mode.2", "Practice + Race"),
    t("host.mode.3", "Race Weekend"),
  ]

  const aiDiffLabels = [
    t("host.ai_diff.0", "Casual"),
    t("host.ai_diff.1", "Standard"),
    t("host.ai_diff.2", "Fast"),
    t("host.ai_diff.3", "Aggressive"),
  ]

  const timeLabels = [
    t("time.0", "08:30"),
    t("time.1", "10:30"),
    t("time.2", "13:00"),
    t("time.3", "15:30"),
    t("time.4", "17:30"),
  ]

  const assistLevels = [
    t("assist.0", "Off"),
    t("assist.1", "Factory"),
    t("assist.2", "On"),
  ]

  return (
    <div className="space-y-5 pb-6">
      <Tabs value={activeSubTab} onValueChange={setActiveSubTab}>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <TabsList className="grid w-full sm:w-[360px] grid-cols-2">
            <TabsTrigger value="join" className="gap-2">
              <span>{t("mp.tab_join", "Join Room")}</span>
              {rooms.length > 0 && (
                <span className="font-mono tabular-nums text-xs text-muted-foreground">
                  {rooms.length}
                </span>
              )}
            </TabsTrigger>
            <TabsTrigger value="host" className="gap-2">
              {serverState.running && <StatusDot tone="live" />}
              <span>{t("mp.tab_host", "Host Server")}</span>
            </TabsTrigger>
          </TabsList>

          <Button
            size="sm"
            variant="outline"
            onClick={onCopyIp}
            className="font-mono tabular-nums"
          >
            <Copy className="text-muted-foreground" />
            <span>LAN IP {localIp}</span>
          </Button>
        </div>

        {/* ==================== JOIN TAB ==================== */}
        <TabsContent value="join" className="mt-5">
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
            {/* LAN Rooms Timing Table */}
            <Card className="lg:col-span-7">
              <CardHeader className="pb-4 flex flex-row items-center justify-between gap-3 space-y-0">
                <CardTitle>{t("join.card_list", "LAN Rooms")}</CardTitle>
                <Button size="sm" variant="outline" onClick={onRefreshRooms}>
                  <RefreshCw className="text-muted-foreground" />
                  {t("join.btn_refresh", "Refresh")}
                </Button>
              </CardHeader>
              <CardContent>
                <ScrollArea className="h-[464px] rounded-lg border border-border">
                  <Table>
                    <TableHeader>
                      <TableRow className="bg-muted/50 hover:bg-muted/50">
                        <TableHead>{t("join.col_room", "Room")}</TableHead>
                        <TableHead>{t("join.col_ip", "Address")}</TableHead>
                        <TableHead>{t("join.col_track", "Circuit")}</TableHead>
                        <TableHead>{t("join.col_tags", "Content")}</TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {rooms.map((rm) => (
                        <TableRow
                          key={rm.key}
                          tabIndex={0}
                          data-state={selectedRoomKey === rm.key ? "selected" : undefined}
                          onClick={() => selectRoom(rm)}
                          onKeyDown={(e) => {
                            if (e.key === " " || e.key === "Enter") {
                              e.preventDefault()
                              selectRoom(rm)
                            }
                          }}
                          className="cursor-pointer"
                        >
                          <TableCell className="font-medium text-foreground">
                            <div className="flex items-center gap-2">
                              {rm.hasPassword && (
                                <Lock className="h-4 w-4 stroke-[1.5] text-caution shrink-0" />
                              )}
                              <span className="truncate max-w-[160px]">{rm.name}</span>
                            </div>
                          </TableCell>
                          <TableCell className="font-mono tabular-nums text-xs text-muted-foreground">
                            {rm.hostIp}:{rm.port}
                          </TableCell>
                          <TableCell className="font-mono text-xs text-secondaryText truncate max-w-[140px]">
                            {rm.trackConfig ? `${rm.track}/${rm.trackConfig}` : rm.track}
                          </TableCell>
                          <TableCell>
                            <div className="flex flex-wrap items-center gap-2 text-xs">
                              {rm.isAiServer && (
                                <span className="inline-flex items-center gap-1.5 text-caution font-medium">
                                  <StatusDot tone="caution" />
                                  <span>AI Traffic</span>
                                </span>
                              )}
                              {rm.contentTags && (
                                <span className="text-muted-foreground truncate max-w-[150px]">
                                  {rm.contentTags}
                                </span>
                              )}
                            </div>
                          </TableCell>
                        </TableRow>
                      ))}
                      {rooms.length === 0 && (
                        <TableRow className="hover:bg-transparent">
                          <TableCell colSpan={4} className="h-48 text-center text-xs text-muted-foreground px-6">
                            {t("join.detail_default", "Scanning LAN (UDP 45678). Select a room or enter a host IP on the right.")}
                          </TableCell>
                        </TableRow>
                      )}
                    </TableBody>
                  </Table>
                </ScrollArea>
              </CardContent>
            </Card>

            {/* Direct Connect Form */}
            <Card className="lg:col-span-5">
              <CardHeader className="pb-4">
                <CardTitle>{t("join.card_direct", "Direct Connect")}</CardTitle>
              </CardHeader>
              <CardContent className="space-y-4">
                <div className="grid grid-cols-12 gap-3">
                  <div className="col-span-6 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">
                      {t("join.lbl_ip", "Host IP")}
                    </Label>
                    <Input
                      value={joinIp}
                      onChange={(e) => setJoinIp(e.target.value)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="col-span-3 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">UDP/TCP</Label>
                    <Input
                      type="number"
                      value={joinPort}
                      onChange={(e) => setJoinPort(Number(e.target.value) || 9600)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="col-span-3 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">HTTP</Label>
                    <Input
                      type="number"
                      value={joinHttpPort}
                      onChange={(e) => setJoinHttpPort(Number(e.target.value) || 8081)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                </div>

                <Button
                  variant="outline"
                  disabled={probing || !joinIp.trim()}
                  onClick={handleProbe}
                  className="w-full"
                >
                  <Search className="text-muted-foreground" />
                  {t("join.btn_probe", "Probe Room Info (HTTP)")}
                </Button>

                {joinTrack && (
                  <div className="rounded-lg border border-border bg-raised/60 px-3 py-2.5 text-xs space-y-0.5">
                    <div className="font-medium text-foreground truncate">{joinRoomName}</div>
                    <div className="font-mono text-muted-foreground">
                      {joinTrackConfig ? `${joinTrack}/${joinTrackConfig}` : joinTrack}
                    </div>
                  </div>
                )}

                <div className="space-y-1.5">
                  <Label className="text-xs text-muted-foreground">
                    {t("join.lbl_pwd", "Room Password")}
                  </Label>
                  <Input
                    type="password"
                    value={joinPassword}
                    onChange={(e) => setJoinPassword(e.target.value)}
                  />
                </div>

                <div className="space-y-1.5">
                  <Label className="text-xs text-muted-foreground">
                    {t("join.lbl_car", "Vehicle")}
                  </Label>
                  <Select value={joinCarId} onValueChange={setJoinCarId}>
                    <SelectTrigger>
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      {joinCarOptions.map((c) => (
                        <SelectItem key={c.id} value={c.id}>
                          <span className={cn(c.missing && "text-destructive")}>
                            {c.label}
                          </span>
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                </div>

                <label className="flex items-center justify-between text-xs pt-1 cursor-pointer">
                  <span className="text-secondaryText">
                    {t("host.chk_autoshifter", "Auto Shifter")}
                  </span>
                  <Switch checked={joinAutoShifter} onCheckedChange={setJoinAutoShifter} />
                </label>

                <Button
                  size="lg"
                  disabled={!acValid || !joinIp.trim() || !joinCarId || joining || gameRunning}
                  onClick={handleJoin}
                  className="w-full"
                >
                  <Play className="fill-current" />
                  {gameRunning
                    ? t("ui.game_running_tag", "acs.exe active")
                    : t("join.btn_join", "Join Server")}
                </Button>
              </CardContent>
            </Card>
          </div>
        </TabsContent>

        {/* ==================== HOST TAB ==================== */}
        <TabsContent value="host" className="mt-5 space-y-5">
          {/* Server Engine Selector + AI Advisory */}
          <Card>
            <CardContent className="p-5 space-y-4">
              <div className="flex flex-wrap items-center justify-between gap-4">
                <div className="flex flex-wrap items-center gap-3">
                  <Label className="text-xs font-medium text-muted-foreground">
                    {t("host.lbl_engine", "Server Engine")}
                  </Label>
                  <div className="flex items-center gap-1 p-1 rounded-lg border border-border bg-muted">
                    <button
                      type="button"
                      disabled={serverState.running}
                      onClick={() => handleEngineToggle(false)}
                      className={cn(
                        "h-8 px-3 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out",
                        !useAssettoServer
                          ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.05)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                          : "text-muted-foreground hover:text-foreground"
                      )}
                    >
                      {t("host.engine.0", "Official acServer")}
                    </button>
                    <button
                      type="button"
                      disabled={serverState.running}
                      onClick={() => handleEngineToggle(true)}
                      className={cn(
                        "h-8 px-3 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out",
                        useAssettoServer
                          ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.05)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                          : "text-muted-foreground hover:text-foreground"
                      )}
                    >
                      {t("host.engine.1", "AssettoServer (AI Traffic)")}
                    </button>
                  </div>
                </div>

                {useAssettoServer && (
                  <div className="flex flex-wrap items-center gap-4">
                    <span className="inline-flex items-center gap-1.5 text-xs text-secondaryText">
                      <StatusDot tone={aiStatus.assettoServerConfigured ? "live" : "error"} />
                      <span>AssettoServer</span>
                    </span>
                    <span className="inline-flex items-center gap-1.5 text-xs text-secondaryText">
                      <StatusDot tone={aiStatus.cspInstalled ? "live" : "caution"} />
                      <span>CSP</span>
                    </span>
                    <Button
                      size="sm"
                      variant="outline"
                      onClick={() => {
                        onRefreshAiStatus()
                        setAiWizardOpen(true)
                      }}
                    >
                      <Download className="text-muted-foreground" />
                      {t("host.btn_ai_guide", "AI Setup Guide")}
                    </Button>
                  </div>
                )}
              </div>

              {useAssettoServer && (
                <Alert className="border-caution/30 bg-caution/10 text-foreground">
                  <AlertTriangle className="h-4 w-4 stroke-[1.5] text-caution" />
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <div className="space-y-0.5">
                      <AlertTitle className="text-[13px] font-semibold text-foreground">
                        {t("host.ai_freeroam_only_title", "AI Traffic runs in Practice / Freeroam only")}
                      </AlertTitle>
                      <AlertDescription className="text-xs text-secondaryText">
                        {t(
                          "host.ai_freeroam_only_desc",
                          "Assetto Corsa multiplayer does not support racing AI in Qualifying or Race sessions. Use Single-Player Race Weekend for AI opponents in Qualifying and Race."
                        )}
                      </AlertDescription>
                    </div>
                    <Button
                      size="sm"
                      variant="outline"
                      onClick={onGoSinglePlayerWeekend}
                      className="shrink-0"
                    >
                      <span>{t("host.btn_go_sp_weekend", "Switch to Single-Player AI Weekend")}</span>
                      <ArrowRight className="text-muted-foreground" />
                    </Button>
                  </div>
                </Alert>
              )}
            </CardContent>
          </Card>

          {/* Main Host Grid */}
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
            {/* Room & Session Rules */}
            <Card className="lg:col-span-7">
              <CardHeader className="pb-4">
                <CardTitle>{t("host.card_rules", "Room & Session Rules")}</CardTitle>
              </CardHeader>
              <CardContent className="space-y-4">
                <div className="grid grid-cols-1 sm:grid-cols-12 gap-3">
                  <div className="sm:col-span-6 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">
                      {t("host.lbl_room_name", "Room Name")}
                    </Label>
                    <Input
                      value={roomName}
                      onChange={(e) => setRoomName(e.target.value)}
                    />
                  </div>
                  <div className="sm:col-span-2 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">
                      {t("host.lbl_max_clients", "Max")}
                    </Label>
                    <Input
                      type="number"
                      min={2}
                      max={32}
                      value={maxClients}
                      onChange={(e) => setMaxClients(Number(e.target.value) || 12)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="sm:col-span-2 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">UDP/TCP</Label>
                    <Input
                      type="number"
                      value={hostPort}
                      onChange={(e) => setHostPort(Number(e.target.value) || 9600)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="sm:col-span-2 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">HTTP</Label>
                    <Input
                      type="number"
                      value={hostHttpPort}
                      onChange={(e) => setHostHttpPort(Number(e.target.value) || 8081)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                </div>

                {/* Track + Password */}
                <div className="grid grid-cols-1 sm:grid-cols-12 gap-3">
                  <div className="sm:col-span-7 space-y-1.5">
                    <div className="flex items-center justify-between gap-2">
                      <Label className="text-xs text-muted-foreground">
                        {t("host.lbl_track", "Circuit")}
                      </Label>
                      {selectedHostTrack && (
                        <span className="inline-flex items-center gap-1.5 text-xs font-mono text-muted-foreground">
                          <StatusDot tone={selectedHostTrack.hasAiSpline ? "live" : "idle"} />
                          <span>
                            {selectedHostTrack.hasAiSpline
                              ? t("ui.ai_spline_ok", "AI spline")
                              : t("ui.ai_spline_none", "No AI spline")}
                          </span>
                        </span>
                      )}
                    </div>
                    <Select value={hostTrackKey} onValueChange={setHostTrackKey}>
                      <SelectTrigger>
                        <SelectValue />
                      </SelectTrigger>
                      <SelectContent>
                        {filteredHostTracks.map((tr) => (
                          <SelectItem key={tr.fullKey} value={tr.fullKey}>
                            {tr.displayName} ({tr.fullKey})
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>

                  <div className="sm:col-span-5 space-y-1.5">
                    <div className="flex items-center justify-between gap-2">
                      <Label className="text-xs text-muted-foreground">
                        {t("host.chk_use_pwd", "Password")}
                      </Label>
                      <Switch checked={usePassword} onCheckedChange={setUsePassword} />
                    </div>
                    <Input
                      type="password"
                      disabled={!usePassword}
                      value={hostPassword}
                      onChange={(e) => setHostPassword(e.target.value)}
                      placeholder="******"
                    />
                  </div>
                </div>

                {/* Session Mode + Timing */}
                <div className="grid grid-cols-2 sm:grid-cols-5 gap-3">
                  <div className="col-span-2 space-y-1.5">
                    <Label className="text-xs text-muted-foreground">
                      {t("host.lbl_mode", "Session Mode")}
                    </Label>
                    <Select
                      disabled={useAssettoServer}
                      value={String(useAssettoServer ? 0 : hostMode)}
                      onValueChange={(v) => setHostMode(Number(v))}
                    >
                      <SelectTrigger>
                        <SelectValue />
                      </SelectTrigger>
                      <SelectContent>
                        {hostModeLabels.map((lbl, idx) => (
                          <SelectItem key={idx} value={String(idx)}>
                            {lbl}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_practice", "Practice")}
                    </Label>
                    <Input
                      type="number"
                      min={0}
                      max={180}
                      value={practiceMin}
                      onChange={(e) => setPracticeMin(Number(e.target.value) || 0)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_qualify", "Qualify")}
                    </Label>
                    <Input
                      type="number"
                      min={0}
                      max={120}
                      disabled={useAssettoServer}
                      value={qualifyMin}
                      onChange={(e) => setQualifyMin(Number(e.target.value) || 0)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_laps", "Laps")}
                    </Label>
                    <Input
                      type="number"
                      min={1}
                      max={100}
                      disabled={useAssettoServer}
                      value={raceLaps}
                      onChange={(e) => setRaceLaps(Number(e.target.value) || 1)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                </div>

                {/* AI Traffic Settings */}
                {useAssettoServer && (
                  <div className="grid grid-cols-2 gap-3 p-3 rounded-lg border border-border bg-raised/50">
                    <div className="space-y-1.5">
                      <Label className="text-xs text-muted-foreground">
                        {t("host.lbl_ai_diff", "AI Tier")}
                      </Label>
                      <Select
                        value={String(aiDifficulty)}
                        onValueChange={(v) => setAiDifficulty(Number(v))}
                      >
                        <SelectTrigger>
                          <SelectValue />
                        </SelectTrigger>
                        <SelectContent>
                          {aiDiffLabels.map((lbl, idx) => (
                            <SelectItem key={idx} value={String(idx)}>
                              {lbl}
                            </SelectItem>
                          ))}
                        </SelectContent>
                      </Select>
                    </div>
                    <div className="space-y-1.5">
                      <Label className="text-xs text-muted-foreground">
                        {t("host.lbl_ai_count", "AI Count")}
                      </Label>
                      <Input
                        type="number"
                        min={1}
                        max={40}
                        value={aiCount}
                        onChange={(e) => setAiCount(Number(e.target.value) || 1)}
                        className="font-mono tabular-nums"
                      />
                    </div>
                  </div>
                )}

                {/* Weather, Time & Assists */}
                <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_weather", "Weather")}
                    </Label>
                    <Select value={weather} onValueChange={setWeather}>
                      <SelectTrigger className="font-mono text-xs">
                        <SelectValue />
                      </SelectTrigger>
                      <SelectContent>
                        {WEATHER_OPTIONS.map((w) => (
                          <SelectItem key={w} value={w} className="font-mono text-xs">
                            {w}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_time", "Time")}
                    </Label>
                    <Select value={String(timeIndex)} onValueChange={(v) => setTimeIndex(Number(v))}>
                      <SelectTrigger>
                        <SelectValue />
                      </SelectTrigger>
                      <SelectContent>
                        {timeLabels.map((lbl, idx) => (
                          <SelectItem key={idx} value={String(idx)}>
                            {lbl}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">ABS</Label>
                    <Select value={String(absIndex)} onValueChange={(v) => setAbsIndex(Number(v))}>
                      <SelectTrigger>
                        <SelectValue />
                      </SelectTrigger>
                      <SelectContent>
                        {assistLevels.map((lbl, idx) => (
                          <SelectItem key={idx} value={String(idx)}>
                            {lbl}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">TC</Label>
                    <Select value={String(tcIndex)} onValueChange={(v) => setTcIndex(Number(v))}>
                      <SelectTrigger>
                        <SelectValue />
                      </SelectTrigger>
                      <SelectContent>
                        {assistLevels.map((lbl, idx) => (
                          <SelectItem key={idx} value={String(idx)}>
                            {lbl}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>
                </div>

                <div className="grid grid-cols-4 gap-3">
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_tyre_wear", "Tyre %")}
                    </Label>
                    <Input
                      type="number"
                      value={tyreWear}
                      onChange={(e) => setTyreWear(Number(e.target.value) || 0)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_fuel_rate", "Fuel %")}
                    </Label>
                    <Input
                      type="number"
                      value={fuelRate}
                      onChange={(e) => setFuelRate(Number(e.target.value) || 0)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_damage", "Damage %")}
                    </Label>
                    <Input
                      type="number"
                      value={damage}
                      onChange={(e) => setDamage(Number(e.target.value) || 0)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                  <div className="space-y-1.5">
                    <Label className="text-xs text-muted-foreground truncate block">
                      {t("host.lbl_tyres_out", "Tyres Out")}
                    </Label>
                    <Input
                      type="number"
                      value={tyresOut}
                      onChange={(e) => setTyresOut(Number(e.target.value) || 0)}
                      className="font-mono tabular-nums"
                    />
                  </div>
                </div>

                <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 pt-1">
                  <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                    <span className="text-secondaryText truncate">{t("host.chk_stability", "Stability")}</span>
                    <Switch checked={stability} onCheckedChange={setStability} />
                  </label>
                  <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                    <span className="text-secondaryText truncate">{t("host.chk_autoclutch", "Auto Clutch")}</span>
                    <Switch checked={autoClutch} onCheckedChange={setAutoClutch} />
                  </label>
                  <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                    <span className="text-secondaryText truncate">{t("host.chk_autoshifter", "Auto Shift")}</span>
                    <Switch checked={autoShifter} onCheckedChange={setAutoShifter} />
                  </label>
                  <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                    <span className="text-secondaryText truncate">{t("host.chk_blankets", "Blankets")}</span>
                    <Switch checked={blankets} onCheckedChange={setBlankets} />
                  </label>
                </div>
              </CardContent>
            </Card>

            {/* Allowed Cars Multi-Select */}
            <Card className="lg:col-span-5 flex flex-col">
              <CardHeader className="pb-4 flex flex-row items-center justify-between gap-3 space-y-0">
                <CardTitle>{t("host.lbl_cars", "Allowed Cars")}</CardTitle>
                <span className="inline-flex items-center gap-1.5 text-xs font-mono tabular-nums text-muted-foreground shrink-0">
                  {hostHasModContent && <StatusDot tone="armed" />}
                  <span>
                    {selectedHostCarIds.length}
                    {hostHasModContent ? " · MOD" : ""}
                  </span>
                </span>
              </CardHeader>
              <CardContent className="space-y-3 flex-1 flex flex-col">
                <div className="flex items-center gap-2">
                  <div className="relative flex-1">
                    <Search className="h-4 w-4 stroke-[1.5] text-muted-foreground absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
                    <Input
                      value={hostCarSearch}
                      onChange={(e) => setHostCarSearch(e.target.value)}
                      placeholder={t("ui.search_cars", "Search vehicles")}
                      className="pl-9"
                    />
                  </div>
                  <Select
                    value={String(hostCarOrigin)}
                    onValueChange={(v) =>
                      setHostCarOrigin(v === "all" ? "all" : (Number(v) as ContentOrigin))
                    }
                  >
                    <SelectTrigger className="w-24">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="all">{t("filter.all", "All")}</SelectItem>
                      <SelectItem value="0">{t("origin.base", "Base")}</SelectItem>
                      <SelectItem value="1">{t("origin.dlc", "DLC")}</SelectItem>
                      <SelectItem value="2">{t("origin.mod", "MOD")}</SelectItem>
                    </SelectContent>
                  </Select>
                </div>

                <ScrollArea className="h-64 rounded-lg border border-border bg-background/60">
                  <div className="p-1.5 space-y-0.5">
                    {filteredHostCars.map((car) => {
                      const checked = hostCarSet.has(car.id)
                      return (
                        <label
                          key={car.id}
                          className={cn(
                            "relative h-9 flex items-center justify-between gap-2 px-3 rounded-md text-[13px] cursor-pointer transition-[background-color,color] duration-150 ease-out",
                            checked
                              ? "bg-raised text-foreground font-medium"
                              : "text-secondaryText hover:bg-accent/60 hover:text-foreground"
                          )}
                        >
                          {checked && (
                            <span
                              aria-hidden="true"
                              className="absolute left-0 top-2 bottom-2 w-[2px] rounded-full bg-primary"
                            />
                          )}
                          <div className="flex items-center gap-2.5 min-w-0">
                            <Checkbox
                              checked={checked}
                              onCheckedChange={() =>
                                setSelectedHostCarIds((prev) =>
                                  prev.includes(car.id)
                                    ? prev.filter((id) => id !== car.id)
                                    : [...prev, car.id]
                                )
                              }
                            />
                            <span className="truncate">{car.displayName}</span>
                          </div>
                          <OriginBadge origin={car.origin} />
                        </label>
                      )
                    })}
                  </div>
                </ScrollArea>

                <div className="space-y-1.5 pt-1">
                  <Label className="text-xs text-muted-foreground">
                    {t("host.lbl_my_car", "My Vehicle")}
                  </Label>
                  <Select value={hostMyCarId} onValueChange={setHostMyCarId}>
                    <SelectTrigger>
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      {selectedHostCarIds.map((id) => {
                        const c = cars.find((x) => x.id === id)
                        return (
                          <SelectItem key={id} value={id}>
                            {c ? c.displayName : id}
                          </SelectItem>
                        )
                      })}
                    </SelectContent>
                  </Select>
                </div>
              </CardContent>
            </Card>
          </div>

          {/* Server Control & Theme-Aware Pit Console */}
          <Card>
            <CardHeader className="py-4 flex flex-row flex-wrap items-center justify-between gap-3 space-y-0">
              <div className="flex items-center gap-3">
                <CardTitle>{t("host.card_console", "Server Console")}</CardTitle>
                {serverState.running && (
                  <span className="inline-flex items-center gap-1.5 text-xs font-mono tabular-nums text-positive">
                    <StatusDot tone="live" />
                    <span>
                      {serverState.hostIp}:{serverState.port}
                    </span>
                  </span>
                )}
              </div>
              <div className="flex flex-wrap items-center gap-2">
                {!serverState.running ? (
                  <Button
                    size="sm"
                    disabled={!acValid || selectedHostCarIds.length === 0 || startingServer}
                    onClick={handleStartClick}
                  >
                    <Play className="fill-current" />
                    {t("host.btn_start", "Start Server")}
                  </Button>
                ) : (
                  <Button size="sm" variant="destructive" onClick={onStopServer}>
                    <Square className="fill-current" />
                    {t("host.btn_stop", "Stop Server")}
                  </Button>
                )}
                <Button
                  size="sm"
                  variant="outline"
                  disabled={!serverState.running || !hostMyCarId || gameRunning}
                  onClick={() => onJoinOwnServer(hostMyCarId, autoShifter)}
                >
                  <Play className="text-muted-foreground" />
                  {t("host.btn_join_own", "Join Own Server")}
                </Button>
                <Button size="sm" variant="ghost" onClick={onClearLogs}>
                  <Trash2 className="text-muted-foreground" />
                  {t("ui.clear_log", "Clear")}
                </Button>
              </div>
            </CardHeader>
            <CardContent className="pt-0">
              <ScrollArea className="h-48 rounded-lg border border-border bg-terminal p-4 font-mono text-xs leading-relaxed">
                {serverLogs.length === 0 ? (
                  <div className="text-muted-foreground">
                    {t("host.log_waiting", "Server idle. Configure rules above and click Start Server.")}
                  </div>
                ) : (
                  serverLogs.map((line, idx) => (
                    <div
                      key={idx}
                      className={cn(
                        "whitespace-pre-wrap break-all",
                        /error|fail|exception|10048/i.test(line)
                          ? "text-destructive"
                          : /warn|hint|csp/i.test(line)
                            ? "text-caution"
                            : "text-secondaryText"
                      )}
                    >
                      {line}
                    </div>
                  ))
                )}
                <div ref={logEndRef} />
              </ScrollArea>
            </CardContent>
          </Card>
        </TabsContent>
      </Tabs>

      {/* Start Server Confirmation Dialog */}
      <Dialog open={hostConfirmOpen} onOpenChange={setHostConfirmOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t("host.btn_start", "Start Server")}</DialogTitle>
            <DialogDescription className="font-mono tabular-nums text-xs">
              {roomName} · {selectedHostTrack?.displayName} · {selectedHostCarIds.length} ·{" "}
              {hostPort} / {hostHttpPort}
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setHostConfirmOpen(false)}>
              {t("common.cancel", "Cancel")}
            </Button>
            <Button disabled={startingServer} onClick={executeStartServer}>
              {t("host.btn_start", "Start Server")}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* AI Setup Wizard Dialog */}
      <Dialog open={aiWizardOpen} onOpenChange={setAiWizardOpen}>
        <DialogContent className="max-w-xl">
          <DialogHeader>
            <DialogTitle>{t("host.btn_ai_guide", "AssettoServer AI Traffic Setup")}</DialogTitle>
            <DialogDescription>
              {t(
                "host.ai_freeroam_only_desc",
                "Install AssettoServer and Custom Shaders Patch (CSP) for multiplayer AI traffic."
              )}
            </DialogDescription>
          </DialogHeader>

          <div className="space-y-3 text-xs">
            {/* Step 1: AssettoServer */}
            <div className="rounded-lg border border-border bg-raised/40 p-4 space-y-2.5">
              <div className="flex items-center justify-between gap-2">
                <span className="font-medium text-foreground">1. AssettoServer (win-x64)</span>
                <span className="inline-flex items-center gap-1.5 font-medium">
                  <StatusDot tone={aiStatus.assettoServerConfigured ? "live" : "error"} />
                  <span
                    className={
                      aiStatus.assettoServerConfigured ? "text-positive" : "text-destructive"
                    }
                  >
                    {aiStatus.assettoServerConfigured
                      ? t("ui.status_ready", "Ready")
                      : t("ui.status_missing", "Missing")}
                  </span>
                </span>
              </div>
              {aiStatus.assettoServerPath && (
                <div className="font-mono text-xs text-muted-foreground truncate">
                  {aiStatus.assettoServerPath}
                </div>
              )}
              <div className="flex flex-wrap gap-2">
                <Button
                  size="sm"
                  variant="outline"
                  onClick={() =>
                    onOpenUrl("https://github.com/compujuckel/AssettoServer/releases/latest")
                  }
                >
                  <ExternalLink className="text-muted-foreground" />
                  Download
                </Button>
                <Button size="sm" variant="secondary" onClick={onScanDownloadsAssettoServer}>
                  <FolderSearch className="text-muted-foreground" />
                  Scan Downloads
                </Button>
                <Button size="sm" variant="secondary" onClick={onImportAssettoServer}>
                  {t("set.btn_browse_short", "Browse")} .zip / .exe
                </Button>
              </div>
            </div>

            {/* Step 2: CSP */}
            <div className="rounded-lg border border-border bg-raised/40 p-4 space-y-2.5">
              <div className="flex items-center justify-between gap-2">
                <span className="font-medium text-foreground">
                  2. Custom Shaders Patch (CSP / dwrite.dll)
                </span>
                <span className="inline-flex items-center gap-1.5 font-medium">
                  <StatusDot tone={aiStatus.cspInstalled ? "live" : "caution"} />
                  <span className={aiStatus.cspInstalled ? "text-positive" : "text-caution"}>
                    {aiStatus.cspInstalled
                      ? t("ui.status_ready", "Ready")
                      : t("ui.status_missing", "Missing")}
                  </span>
                </span>
              </div>
              <div className="flex flex-wrap gap-2">
                <Button
                  size="sm"
                  variant="outline"
                  onClick={() => onOpenUrl("https://acstuff.club/patch/")}
                >
                  <ExternalLink className="text-muted-foreground" />
                  Download CSP
                </Button>
                <Button size="sm" variant="secondary" onClick={onScanDownloadsCsp}>
                  <FolderSearch className="text-muted-foreground" />
                  Scan Downloads
                </Button>
                <Button size="sm" variant="secondary" onClick={onImportCsp}>
                  {t("set.btn_browse_short", "Browse")} CSP .zip
                </Button>
              </div>
            </div>

            {/* Step 3: .NET Runtime */}
            <div className="rounded-lg border border-border bg-raised/40 p-4 flex items-center justify-between gap-3">
              <div className="space-y-0.5">
                <div className="font-medium text-foreground">3. ASP.NET Core Runtime</div>
                <div className="text-xs text-muted-foreground">{aiStatus.dotnetMessage}</div>
              </div>
              {!aiStatus.dotnetReady && (
                <Button
                  size="sm"
                  variant="outline"
                  onClick={() => onOpenUrl("https://dotnet.microsoft.com/en-us/download/dotnet/8.0")}
                >
                  <ExternalLink className="text-muted-foreground" />
                  .NET 8
                </Button>
              )}
            </div>
          </div>

          <DialogFooter>
            <Button variant="outline" onClick={() => setAiWizardOpen(false)}>
              {t("common.cancel", "Close")}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
