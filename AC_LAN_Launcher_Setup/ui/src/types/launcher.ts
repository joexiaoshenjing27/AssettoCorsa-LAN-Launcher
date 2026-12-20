export type ContentOrigin = 0 | 1 | 2 // 0 = BaseGame, 1 = OfficialDlc, 2 = UserMod

export interface CarItem {
  id: string
  name: string
  displayName: string
  brand: string
  author: string
  origin: ContentOrigin
  skins: string[]
  folderPath: string
  previewRelUrl: string
}

export interface TrackItem {
  id: string
  config: string
  fullKey: string
  name: string
  displayName: string
  author: string
  origin: ContentOrigin
  hasAiSpline: boolean
  folderPath: string
  previewRelUrl: string
}

export interface InstalledModItem {
  isCar: boolean
  kind: string
  id: string
  name: string
  author: string
  folderPath: string
}

export interface LanRoomItem {
  key: string
  name: string
  hostIp: string
  port: number
  httpPort: number
  track: string
  trackConfig: string
  cars: string
  maxClients: number
  hasPassword: boolean
  contentTags: string
  isAiServer: boolean
}

export interface LanguageItem {
  code: string
  nativeName: string
  uiFontName: string
}

export interface AppConfigData {
  acPath: string
  playerName: string
  teamName: string
  steamGuid: string
  defaultPort: number
  defaultHttpPort: number
  assettoServerPath: string
  confirmBeforeHost: boolean
  confirmBeforeInstallMod: boolean
  darkTheme: boolean
  language: string
}

export interface AiReadinessStatus {
  assettoServerConfigured: boolean
  assettoServerPath: string
  cspInstalled: boolean
  dotnetReady: boolean
  dotnetMessage: string
}

export interface ServerRuntimeState {
  running: boolean
  isAiServer: boolean
  roomName: string
  hostIp: string
  port: number
  httpPort: number
  track: string
  trackConfig: string
  cars: string[]
  password: string
}

export interface BootstrapPayload {
  version: string
  config: AppConfigData
  acValid: boolean
  localIp: string
  gameRunning: boolean
  serverState: ServerRuntimeState
  aiStatus: AiReadinessStatus
  languages: LanguageItem[]
  currentLanguage: string
  i18n: Record<string, string>
  cars: CarItem[]
  tracks: TrackItem[]
  mods: InstalledModItem[]
  rooms: LanRoomItem[]
}

export interface SinglePlayerLaunchRequest {
  carId: string
  skin: string
  trackId: string
  trackConfig: string
  mode: number // 0=Hotlap, 1=Practice, 2=Sprint, 3=Race, 4=Weekend
  practiceMin: number
  qualifyMin: number
  raceLaps: number
  aiCount: number
  aiLevel: number
  weather: string
  timeIndex: number
  absIndex: number
  tcIndex: number
  tyreWear: number
  fuelRate: number
  damage: number
  penalties: boolean
  tyresOut: number
  stability: boolean
  autoClutch: boolean
  autoShifter: boolean
  blankets: boolean
}

export interface HostServerRequest {
  useAssettoServer: boolean
  roomName: string
  trackId: string
  trackConfig: string
  carIds: string[]
  maxClients: number
  usePassword: boolean
  password: string
  port: number
  httpPort: number
  mode: number // 0=Practice, 1=Sprint, 2=Practice+Race, 3=Weekend
  practiceMin: number
  qualifyMin: number
  raceLaps: number
  weather: string
  timeIndex: number
  absIndex: number
  tcIndex: number
  tyreWear: number
  fuelRate: number
  damage: number
  tyresOut: number
  stability: boolean
  autoClutch: boolean
  autoShifter: boolean
  blankets: boolean
  aiDifficultyIndex: number
  aiCount: number
}

export interface JoinServerRequest {
  ip: string
  port: number
  httpPort: number
  carId: string
  trackId: string
  trackConfig: string
  password: string
  roomName: string
  autoShifter: boolean
  isAiRoom: boolean
}

export interface ProbeRoomResult {
  name: string
  track: string
  trackConfig: string
  cars: string[]
  maxClients: number
  clients: number
  hasPassword: boolean
}

export interface ArchiveInspectItem {
  kind: string
  id: string
  name: string
  author: string
  targetRelPath: string
  alreadyExists: boolean
}

export interface ArchiveInspectResult {
  archivePath: string
  archiveName: string
  detectedKind: "assettoserver" | "csp" | "mods" | "unknown"
  items: ArchiveInspectItem[]
  message?: string
}

export interface ToastNotice {
  id: string
  title: string
  description?: string
  variant?: "default" | "success" | "warning" | "destructive"
}
