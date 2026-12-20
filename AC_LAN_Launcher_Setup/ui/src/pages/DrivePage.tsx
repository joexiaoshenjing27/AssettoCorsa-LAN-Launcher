import { useEffect, useMemo, useState } from "react"
import { Play, Search } from "lucide-react"
import type { CarItem, ContentOrigin, SinglePlayerLaunchRequest, TrackItem } from "@/types/launcher"
import { useI18n } from "@/lib/i18n"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Switch } from "@/components/ui/switch"
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select"
import { ScrollArea } from "@/components/ui/scroll-area"
import { OriginBadge } from "@/components/OriginBadge"
import { MediaPreview } from "@/components/MediaPreview"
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

interface DrivePageProps {
  cars: CarItem[]
  tracks: TrackItem[]
  gameRunning: boolean
  acValid: boolean
  forcedModeSignal?: { mode: number; seq: number } | null
  onLaunch: (req: SinglePlayerLaunchRequest) => Promise<void>
}

export function DrivePage({
  cars,
  tracks,
  gameRunning,
  acValid,
  forcedModeSignal,
  onLaunch,
}: DrivePageProps) {
  const { t, tf } = useI18n()

  const [carOrigin, setCarOrigin] = useState<"all" | ContentOrigin>("all")
  const [carSearch, setCarSearch] = useState("")
  const [selectedCarId, setSelectedCarId] = useState("")
  const [selectedSkin, setSelectedSkin] = useState("")

  const [trackOrigin, setTrackOrigin] = useState<"all" | ContentOrigin>("all")
  const [trackSearch, setTrackSearch] = useState("")
  const [selectedTrackKey, setSelectedTrackKey] = useState("")

  const [mode, setMode] = useState(1) // 0=Hotlap,1=Practice,2=Sprint,3=Race,4=Weekend
  const [practiceMin, setPracticeMin] = useState(15)
  const [qualifyMin, setQualifyMin] = useState(10)
  const [raceLaps, setRaceLaps] = useState(5)
  const [aiCount, setAiCount] = useState(7)
  const [aiLevel, setAiLevel] = useState(92)
  const [weather, setWeather] = useState("3_clear")
  const [timeIndex, setTimeIndex] = useState(2)

  const [absIndex, setAbsIndex] = useState(1)
  const [tcIndex, setTcIndex] = useState(1)
  const [tyreWear, setTyreWear] = useState(100)
  const [fuelRate, setFuelRate] = useState(100)
  const [damage, setDamage] = useState(50)
  const [penalties, setPenalties] = useState(true)
  const [tyresOut, setTyresOut] = useState(2)
  const [stability, setStability] = useState(false)
  const [autoClutch, setAutoClutch] = useState(true)
  const [autoShifter, setAutoShifter] = useState(false)
  const [blankets, setBlankets] = useState(true)
  const [launching, setLaunching] = useState(false)

  useEffect(() => {
    if (forcedModeSignal) {
      setMode(forcedModeSignal.mode)
    }
  }, [forcedModeSignal])

  const filteredCars = useMemo(() => {
    const q = carSearch.trim().toLowerCase()
    return cars.filter((c) => {
      if (carOrigin !== "all" && c.origin !== carOrigin) return false
      if (!q) return true
      return (
        c.displayName.toLowerCase().includes(q) ||
        c.id.toLowerCase().includes(q) ||
        (c.brand || "").toLowerCase().includes(q)
      )
    })
  }, [cars, carOrigin, carSearch])

  const filteredTracks = useMemo(() => {
    const q = trackSearch.trim().toLowerCase()
    return tracks.filter((tr) => {
      if (trackOrigin !== "all" && tr.origin !== trackOrigin) return false
      if (!q) return true
      return (
        tr.displayName.toLowerCase().includes(q) ||
        tr.fullKey.toLowerCase().includes(q)
      )
    })
  }, [tracks, trackOrigin, trackSearch])

  useEffect(() => {
    if (!selectedCarId && cars.length > 0) {
      setSelectedCarId(cars[0].id)
    }
  }, [cars, selectedCarId])

  useEffect(() => {
    if (!selectedTrackKey && tracks.length > 0) {
      setSelectedTrackKey(tracks[0].fullKey)
    }
  }, [tracks, selectedTrackKey])

  const selectedCar = useMemo(
    () => cars.find((c) => c.id === selectedCarId) ?? cars[0] ?? null,
    [cars, selectedCarId]
  )

  const selectedTrack = useMemo(
    () => tracks.find((tr) => tr.fullKey === selectedTrackKey) ?? tracks[0] ?? null,
    [tracks, selectedTrackKey]
  )

  useEffect(() => {
    if (!selectedCar) return
    if (selectedCar.skins.length === 0) {
      setSelectedSkin("")
    } else if (!selectedCar.skins.includes(selectedSkin)) {
      setSelectedSkin(selectedCar.skins[0])
    }
  }, [selectedCar, selectedSkin])

  const carPreviewUrl = useMemo(() => {
    if (!selectedCar) return ""
    if (selectedSkin) {
      return `cars/${selectedCar.id}/skins/${selectedSkin}/preview.jpg`
    }
    return selectedCar.previewRelUrl
  }, [selectedCar, selectedSkin])

  const hasAi = mode === 2 || mode === 3 || mode === 4
  const showPractice = mode === 1 || mode === 4
  const showQualify = mode === 4
  const showLaps = mode === 2 || mode === 3 || mode === 4

  const modeLabels = [
    t("home.mode.0", "Hotlap"),
    t("home.mode.1", "Practice"),
    t("home.mode.2", "Sprint"),
    t("home.mode.3", "Race"),
    t("home.mode.4", "Full Race Weekend"),
  ]

  const timeLabels = [
    t("time.0", "08:30 Morning"),
    t("time.1", "10:30 Late Morning"),
    t("time.2", "13:00 Noon"),
    t("time.3", "15:30 Afternoon"),
    t("time.4", "17:30 Sunset"),
  ]

  const assistLevels = [
    t("assist.0", "Off"),
    t("assist.1", "Factory"),
    t("assist.2", "On"),
  ]

  const originFilters: Array<{ value: "all" | ContentOrigin; label: string }> = [
    { value: "all", label: t("filter.all", "All") },
    { value: 0, label: t("origin.base", "Base") },
    { value: 1, label: t("origin.dlc", "DLC") },
    { value: 2, label: t("origin.mod", "MOD") },
  ]

  async function handleLaunch() {
    if (!selectedCar || !selectedTrack) return
    setLaunching(true)
    try {
      await onLaunch({
        carId: selectedCar.id,
        skin: selectedSkin,
        trackId: selectedTrack.id,
        trackConfig: selectedTrack.config || "",
        mode,
        practiceMin,
        qualifyMin,
        raceLaps,
        aiCount,
        aiLevel,
        weather,
        timeIndex,
        absIndex,
        tcIndex,
        tyreWear,
        fuelRate,
        damage,
        penalties,
        tyresOut,
        stability,
        autoClutch,
        autoShifter,
        blankets,
      })
    } finally {
      setLaunching(false)
    }
  }

  return (
    <div className="space-y-5 pb-6">
      {/* Row 1: Paddock Staging Pair (Car & Circuit visual moment) */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
        {/* Car Picker */}
        <Card className="overflow-hidden">
          <CardHeader className="pb-4 flex flex-row items-center justify-between gap-3 space-y-0">
            <div className="flex items-baseline gap-2 min-w-0">
              <CardTitle>{t("home.lbl_car", "Vehicle")}</CardTitle>
              <span className="text-xs font-mono tabular-nums text-muted-foreground">
                {filteredCars.length}
              </span>
            </div>
            <div className="flex items-center gap-1 p-1 rounded-lg border border-border bg-muted">
              {originFilters.map((f) => (
                <button
                  key={String(f.value)}
                  type="button"
                  onClick={() => setCarOrigin(f.value)}
                  className={cn(
                    "h-6 px-2 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out",
                    carOrigin === f.value
                      ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.05)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                      : "text-muted-foreground hover:text-foreground"
                  )}
                >
                  {f.label}
                </button>
              ))}
            </div>
          </CardHeader>
          <CardContent className="space-y-3">
            <MediaPreview
              relUrl={carPreviewUrl}
              kind="car"
              alt={selectedCar?.displayName ?? t("ui.no_preview", "No preview")}
            >
              {selectedCar && (
                <div className="absolute inset-x-4 bottom-3 flex items-end justify-between gap-3">
                  <div className="min-w-0">
                    <div className="text-sm font-semibold text-white truncate">
                      {selectedCar.displayName}
                    </div>
                    <div className="text-xs font-mono text-white/75 truncate">
                      {selectedCar.id}
                    </div>
                  </div>
                  <OriginBadge origin={selectedCar.origin} overlay />
                </div>
              )}
            </MediaPreview>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div className="relative">
                <Search className="h-4 w-4 stroke-[1.5] text-muted-foreground absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
                <Input
                  value={carSearch}
                  onChange={(e) => setCarSearch(e.target.value)}
                  placeholder={t("ui.search_cars", "Search vehicles")}
                  className="pl-9"
                />
              </div>
              <Select
                value={selectedSkin || "__default__"}
                onValueChange={(v) => setSelectedSkin(v === "__default__" ? "" : v)}
                disabled={!selectedCar || selectedCar.skins.length === 0}
              >
                <SelectTrigger>
                  <SelectValue placeholder={t("home.lbl_skin", "Livery")} />
                </SelectTrigger>
                <SelectContent>
                  {selectedCar && selectedCar.skins.length > 0 ? (
                    selectedCar.skins.map((sk) => (
                      <SelectItem key={sk} value={sk} className="font-mono text-xs">
                        {sk}
                      </SelectItem>
                    ))
                  ) : (
                    <SelectItem value="__default__">
                      {t("ui.default_skin", "Default")}
                    </SelectItem>
                  )}
                </SelectContent>
              </Select>
            </div>

            <ScrollArea className="h-40 rounded-lg border border-border bg-background/60">
              <div className="p-1.5 space-y-0.5">
                {filteredCars.map((car) => {
                  const active = selectedCar?.id === car.id
                  return (
                    <button
                      key={car.id}
                      type="button"
                      onClick={() => setSelectedCarId(car.id)}
                      className={cn(
                        "relative w-full h-9 flex items-center justify-between gap-3 px-3 rounded-md text-left text-[13px] transition-[background-color,color] duration-150 ease-out focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring",
                        active
                          ? "bg-raised text-foreground font-medium dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.06)]"
                          : "text-secondaryText hover:bg-accent/60 hover:text-foreground"
                      )}
                    >
                      {active && (
                        <span
                          aria-hidden="true"
                          className="absolute left-0 top-2 bottom-2 w-[2px] rounded-full bg-primary"
                        />
                      )}
                      <span className="truncate">{car.displayName}</span>
                      <div className="flex items-center gap-2 shrink-0">
                        <span className="text-xs font-mono text-muted-foreground hidden xl:inline">
                          {car.id}
                        </span>
                        <OriginBadge origin={car.origin} />
                      </div>
                    </button>
                  )
                })}
                {filteredCars.length === 0 && (
                  <div className="py-10 text-center text-xs text-muted-foreground">
                    {t("ui.no_matches", "No matching items")}
                  </div>
                )}
              </div>
            </ScrollArea>
          </CardContent>
        </Card>

        {/* Track Picker */}
        <Card className="overflow-hidden">
          <CardHeader className="pb-4 flex flex-row items-center justify-between gap-3 space-y-0">
            <div className="flex items-baseline gap-2 min-w-0">
              <CardTitle>{t("home.lbl_track", "Circuit")}</CardTitle>
              <span className="text-xs font-mono tabular-nums text-muted-foreground">
                {filteredTracks.length}
              </span>
            </div>
            <div className="flex items-center gap-1 p-1 rounded-lg border border-border bg-muted">
              {originFilters.map((f) => (
                <button
                  key={String(f.value)}
                  type="button"
                  onClick={() => setTrackOrigin(f.value)}
                  className={cn(
                    "h-6 px-2 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out",
                    trackOrigin === f.value
                      ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.05)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                      : "text-muted-foreground hover:text-foreground"
                  )}
                >
                  {f.label}
                </button>
              ))}
            </div>
          </CardHeader>
          <CardContent className="space-y-3">
            <MediaPreview
              relUrl={selectedTrack?.previewRelUrl ?? ""}
              kind="track"
              alt={selectedTrack?.displayName ?? t("ui.no_preview", "No preview")}
            >
              {selectedTrack && (
                <div className="absolute inset-x-4 bottom-3 flex items-end justify-between gap-3">
                  <div className="min-w-0">
                    <div className="text-sm font-semibold text-white truncate">
                      {selectedTrack.displayName}
                    </div>
                    <div className="text-xs font-mono text-white/75 truncate">
                      {selectedTrack.fullKey}
                    </div>
                  </div>
                  <div className="flex items-center gap-2 shrink-0">
                    {selectedTrack.hasAiSpline && (
                      <span className="inline-flex items-center gap-1.5 rounded-sm border border-white/15 bg-black/65 px-2 py-0.5 text-xs font-medium text-white leading-4">
                        <StatusDot tone="live" />
                        <span>{t("ui.ai_spline_ok", "AI spline")}</span>
                      </span>
                    )}
                    <OriginBadge origin={selectedTrack.origin} overlay />
                  </div>
                </div>
              )}
            </MediaPreview>

            <div className="relative">
              <Search className="h-4 w-4 stroke-[1.5] text-muted-foreground absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
              <Input
                value={trackSearch}
                onChange={(e) => setTrackSearch(e.target.value)}
                placeholder={t("ui.search_tracks", "Search circuits")}
                className="pl-9"
              />
            </div>

            <ScrollArea className="h-40 rounded-lg border border-border bg-background/60">
              <div className="p-1.5 space-y-0.5">
                {filteredTracks.map((tr) => {
                  const active = selectedTrack?.fullKey === tr.fullKey
                  return (
                    <button
                      key={tr.fullKey}
                      type="button"
                      onClick={() => setSelectedTrackKey(tr.fullKey)}
                      className={cn(
                        "relative w-full h-9 flex items-center justify-between gap-3 px-3 rounded-md text-left text-[13px] transition-[background-color,color] duration-150 ease-out focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring",
                        active
                          ? "bg-raised text-foreground font-medium dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.06)]"
                          : "text-secondaryText hover:bg-accent/60 hover:text-foreground"
                      )}
                    >
                      {active && (
                        <span
                          aria-hidden="true"
                          className="absolute left-0 top-2 bottom-2 w-[2px] rounded-full bg-primary"
                        />
                      )}
                      <span className="truncate">{tr.displayName}</span>
                      <div className="flex items-center gap-2 shrink-0">
                        <span className="text-xs font-mono text-muted-foreground hidden xl:inline">
                          {tr.fullKey}
                        </span>
                        <OriginBadge origin={tr.origin} />
                      </div>
                    </button>
                  )
                })}
                {filteredTracks.length === 0 && (
                  <div className="py-10 text-center text-xs text-muted-foreground">
                    {t("ui.no_matches", "No matching items")}
                  </div>
                )}
              </div>
            </ScrollArea>
          </CardContent>
        </Card>
      </div>

      {/* Row 2: Session & AI Opponents (7 cols) + Assists & Realism (5 cols) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
        <Card className="lg:col-span-7">
          <CardHeader className="pb-4 flex flex-row items-center justify-between gap-3 space-y-0">
            <CardTitle>{t("home.card_drive", "Session & AI Opponents")}</CardTitle>
            {hasAi && (
              <span className="inline-flex items-center gap-1.5 text-xs font-mono tabular-nums text-secondaryText">
                <StatusDot tone="live" />
                <span>{tf("ui.ai_grid_summary", aiCount, aiLevel)}</span>
              </span>
            )}
          </CardHeader>
          <CardContent className="space-y-4">
            {/* Mode Segmented Control */}
            <div className="space-y-2">
              <Label className="text-xs text-muted-foreground">{t("home.lbl_mode", "Mode")}</Label>
              <div className="grid grid-cols-5 gap-1 p-1 rounded-lg border border-border bg-muted">
                {modeLabels.map((lbl, idx) => (
                  <button
                    key={idx}
                    type="button"
                    onClick={() => setMode(idx)}
                    className={cn(
                      "h-8 px-2 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out truncate focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring",
                      mode === idx
                        ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.06)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                        : "text-muted-foreground hover:text-foreground"
                    )}
                  >
                    {lbl}
                  </button>
                ))}
              </div>
            </div>

            {/* Session Timings & AI */}
            <div className="grid grid-cols-2 sm:grid-cols-5 gap-3">
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("home.lbl_practice_min", "Practice (min)")}
                </Label>
                <Input
                  type="number"
                  min={0}
                  max={180}
                  disabled={!showPractice}
                  value={practiceMin}
                  onChange={(e) => setPracticeMin(Math.max(0, Math.min(180, Number(e.target.value) || 0)))}
                  className="font-mono tabular-nums"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("home.lbl_qualify_min", "Qualify (min)")}
                </Label>
                <Input
                  type="number"
                  min={0}
                  max={120}
                  disabled={!showQualify}
                  value={qualifyMin}
                  onChange={(e) => setQualifyMin(Math.max(0, Math.min(120, Number(e.target.value) || 0)))}
                  className="font-mono tabular-nums"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("home.lbl_race_laps", "Race Laps")}
                </Label>
                <Input
                  type="number"
                  min={1}
                  max={100}
                  disabled={!showLaps}
                  value={raceLaps}
                  onChange={(e) => setRaceLaps(Math.max(1, Math.min(100, Number(e.target.value) || 1)))}
                  className="font-mono tabular-nums"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("home.lbl_ai_count", "AI Cars")}
                </Label>
                <Input
                  type="number"
                  min={0}
                  max={23}
                  disabled={!hasAi}
                  value={aiCount}
                  onChange={(e) => setAiCount(Math.max(0, Math.min(23, Number(e.target.value) || 0)))}
                  className="font-mono tabular-nums"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("home.lbl_ai_level", "AI Level %")}
                </Label>
                <Input
                  type="number"
                  min={70}
                  max={100}
                  disabled={!hasAi}
                  value={aiLevel}
                  onChange={(e) => setAiLevel(Math.max(70, Math.min(100, Number(e.target.value) || 70)))}
                  className="font-mono tabular-nums"
                />
              </div>
            </div>

            {/* Weather & Time */}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground">
                  {t("home.lbl_weather", "Weather")}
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
                <Label className="text-xs text-muted-foreground">
                  {t("home.lbl_time", "Time of Day")}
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
            </div>
          </CardContent>
        </Card>

        {/* Assists & Realism */}
        <Card className="lg:col-span-5">
          <CardHeader className="pb-4">
            <CardTitle>{t("home.card_assists", "Assists & Realism")}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="grid grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground">ABS</Label>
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
                <Label className="text-xs text-muted-foreground">TC</Label>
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

            <div className="grid grid-cols-4 gap-2">
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("host.lbl_tyre_wear", "Tyre %")}
                </Label>
                <Input
                  type="number"
                  min={0}
                  max={500}
                  value={tyreWear}
                  onChange={(e) => setTyreWear(Number(e.target.value) || 0)}
                  className="font-mono tabular-nums px-2.5"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("host.lbl_fuel_rate", "Fuel %")}
                </Label>
                <Input
                  type="number"
                  min={0}
                  max={500}
                  value={fuelRate}
                  onChange={(e) => setFuelRate(Number(e.target.value) || 0)}
                  className="font-mono tabular-nums px-2.5"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("host.lbl_damage", "Damage %")}
                </Label>
                <Input
                  type="number"
                  min={0}
                  max={100}
                  value={damage}
                  onChange={(e) => setDamage(Number(e.target.value) || 0)}
                  className="font-mono tabular-nums px-2.5"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground truncate block">
                  {t("host.lbl_tyres_out", "Tyres Out")}
                </Label>
                <Input
                  type="number"
                  min={0}
                  max={4}
                  value={tyresOut}
                  onChange={(e) => setTyresOut(Number(e.target.value) || 0)}
                  className="font-mono tabular-nums px-2.5"
                />
              </div>
            </div>

            <div className="grid grid-cols-2 gap-x-5 gap-y-2.5 pt-1">
              <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                <span className="text-secondaryText truncate">{t("home.chk_penalties", "Penalties")}</span>
                <Switch checked={penalties} onCheckedChange={setPenalties} />
              </label>
              <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                <span className="text-secondaryText truncate">{t("host.chk_stability", "Stability")}</span>
                <Switch checked={stability} onCheckedChange={setStability} />
              </label>
              <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                <span className="text-secondaryText truncate">{t("host.chk_autoclutch", "Auto Clutch")}</span>
                <Switch checked={autoClutch} onCheckedChange={setAutoClutch} />
              </label>
              <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                <span className="text-secondaryText truncate">{t("host.chk_autoshifter", "Auto Shifter")}</span>
                <Switch checked={autoShifter} onCheckedChange={setAutoShifter} />
              </label>
              <label className="flex items-center justify-between gap-2 text-xs cursor-pointer col-span-2">
                <span className="text-secondaryText truncate">{t("host.chk_blankets", "Tyre Blankets")}</span>
                <Switch checked={blankets} onCheckedChange={setBlankets} />
              </label>
            </div>
          </CardContent>
        </Card>
      </div>

      {/* Bottom Ignition Bar — sole racing-red primary CTA on the Drive screen */}
      <Card>
        <CardContent className="p-4 px-5 flex flex-wrap items-center justify-between gap-4">
          <div className="flex items-center gap-3 min-w-0">
            <StatusDot tone={acValid ? (gameRunning ? "live" : "armed") : "error"} />
            <div className="min-w-0">
              <div className="text-sm font-medium text-foreground truncate">
                {selectedCar?.displayName ?? "—"} · {selectedTrack?.displayName ?? "—"}
              </div>
              <div className="text-xs text-muted-foreground font-mono tabular-nums truncate">
                {modeLabels[mode]}
                {hasAi ? ` · ${tf("ui.ai_grid_summary", aiCount, aiLevel)} · ${raceLaps}` : ""}
                {` · ${weather}`}
              </div>
            </div>
          </div>
          <Button
            size="lg"
            disabled={!acValid || !selectedCar || !selectedTrack || launching || gameRunning}
            onClick={handleLaunch}
          >
            <Play className="fill-current" />
            {gameRunning
              ? t("ui.game_running_tag", "acs.exe active")
              : t("home.btn_start_sp", "Start Single Player")}
          </Button>
        </CardContent>
      </Card>
    </div>
  )
}
