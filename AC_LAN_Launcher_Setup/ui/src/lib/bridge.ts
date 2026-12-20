import type { BootstrapPayload, ProbeRoomResult } from "@/types/launcher"

interface WebView2Bridge {
  postMessage: (msg: unknown) => void
  postMessageWithAdditionalObjects?: (msg: unknown, objects: ArrayLike<unknown>) => void
  addEventListener: (type: "message", listener: (e: { data: unknown }) => void) => void
  removeEventListener: (type: "message", listener: (e: { data: unknown }) => void) => void
}

declare global {
  interface Window {
    chrome?: {
      webview?: WebView2Bridge
    }
  }
}

type PendingCall = {
  resolve: (value: unknown) => void
  reject: (err: Error) => void
}

type EventHandler = (data: unknown) => void

let callSeq = 1
const pending = new Map<number, PendingCall>()
const listeners = new Map<string, Set<EventHandler>>()
let initialized = false

export function isWebView2(): boolean {
  return typeof window !== "undefined" && Boolean(window.chrome?.webview)
}

function ensureListening() {
  if (initialized || !isWebView2()) return
  initialized = true
  window.chrome!.webview!.addEventListener("message", (event) => {
    let raw = event.data
    if (typeof raw === "string") {
      try {
        raw = JSON.parse(raw)
      } catch {
        return
      }
    }
    const msg = raw as Record<string, unknown>
    if (!msg || typeof msg !== "object") return

    if (typeof msg.id === "number" && pending.has(msg.id)) {
      const entry = pending.get(msg.id)!
      pending.delete(msg.id)
      if (msg.ok) {
        entry.resolve(msg.data)
      } else {
        entry.reject(new Error(String(msg.error || "Unknown host error")))
      }
      return
    }

    if (typeof msg.event === "string") {
      const handlers = listeners.get(msg.event)
      if (handlers) {
        handlers.forEach((fn) => fn(msg.data))
      }
    }
  })
}

export function onHostEvent<T = unknown>(eventName: string, handler: (data: T) => void): () => void {
  ensureListening()
  if (!listeners.has(eventName)) {
    listeners.set(eventName, new Set())
  }
  const wrapped = handler as EventHandler
  listeners.get(eventName)!.add(wrapped)
  return () => {
    listeners.get(eventName)?.delete(wrapped)
  }
}

export function invoke<T = unknown>(action: string, payload?: unknown): Promise<T> {
  if (!isWebView2()) {
    return mockInvoke(action, payload) as Promise<T>
  }
  ensureListening()
  const id = callSeq++
  return new Promise<T>((resolve, reject) => {
    pending.set(id, {
      resolve: (v) => resolve(v as T),
      reject,
    })
    window.chrome!.webview!.postMessage({ id, action, payload: payload ?? {} })
  })
}

export function sendDroppedFiles(files: FileList): boolean {
  if (!isWebView2() || !window.chrome?.webview?.postMessageWithAdditionalObjects) {
    return false
  }
  window.chrome.webview.postMessageWithAdditionalObjects({ action: "installDroppedFiles" }, files)
  return true
}

export function getContentAssetUrl(relUrl: string): string {
  if (!relUrl) return ""
  if (!isWebView2()) return ""
  return "https://ac-content.local/" + relUrl.replace(/^\/+/, "")
}

// Browser preview mock when running `npm run dev` outside WebView2
async function mockInvoke(action: string, payload?: unknown): Promise<unknown> {
  const p = (payload ?? {}) as Record<string, unknown>
  if (action === "getBootstrap") {
    const mock: BootstrapPayload = {
      version: "3.0.0",
      acValid: true,
      localIp: "192.168.1.42",
      gameRunning: false,
      config: {
        acPath: "C:\\Program Files (x86)\\Steam\\steamapps\\common\\assettocorsa",
        playerName: "Driver01",
        teamName: "LAN Racing",
        steamGuid: "76561198000000001",
        defaultPort: 9600,
        defaultHttpPort: 8081,
        assettoServerPath: "",
        confirmBeforeHost: true,
        confirmBeforeInstallMod: true,
        darkTheme: true,
        language: "zh-CN",
      },
      serverState: {
        running: false,
        isAiServer: false,
        roomName: "",
        hostIp: "192.168.1.42",
        port: 9600,
        httpPort: 8081,
        track: "",
        trackConfig: "",
        cars: [],
        password: "",
      },
      aiStatus: {
        assettoServerConfigured: false,
        assettoServerPath: "",
        cspInstalled: true,
        dotnetReady: true,
        dotnetMessage: "ASP.NET Core 8.0 Ready",
      },
      languages: [
        { code: "zh-CN", nativeName: "简体中文 (Chinese Simplified)", uiFontName: "Microsoft YaHei UI" },
        { code: "en", nativeName: "English", uiFontName: "Segoe UI" },
      ],
      currentLanguage: "zh-CN",
      i18n: {},
      cars: [
        {
          id: "ferrari_458_gt2",
          name: "Ferrari 458 GT2",
          displayName: "Ferrari 458 GT2",
          brand: "Ferrari",
          author: "Kunos",
          origin: 0,
          skins: ["01_racing_red", "02_af_corse"],
          folderPath: "",
          previewRelUrl: "",
        },
        {
          id: "ks_porsche_911_gt3_r_2016",
          name: "Porsche 911 GT3 R",
          displayName: "Porsche 911 GT3 R",
          brand: "Porsche",
          author: "Kunos",
          origin: 1,
          skins: ["00_manthey"],
          folderPath: "",
          previewRelUrl: "",
        },
      ],
      tracks: [
        {
          id: "spa",
          config: "",
          fullKey: "spa",
          name: "Spa-Francorchamps",
          displayName: "Spa-Francorchamps",
          author: "Kunos",
          origin: 0,
          hasAiSpline: true,
          folderPath: "",
          previewRelUrl: "",
        },
        {
          id: "ks_nordschleife",
          config: "tourist",
          fullKey: "ks_nordschleife/tourist",
          name: "Nordschleife - Tourist",
          displayName: "Nordschleife - Tourist",
          author: "Kunos",
          origin: 1,
          hasAiSpline: true,
          folderPath: "",
          previewRelUrl: "",
        },
      ],
      mods: [],
      rooms: [],
    }
    return mock
  }
  if (action === "probeRoom") {
    const res: ProbeRoomResult = {
      name: "Mock LAN Room",
      track: "spa",
      trackConfig: "",
      cars: ["ferrari_458_gt2"],
      maxClients: 16,
      clients: 2,
      hasPassword: false,
    }
    return res
  }
  if (action === "getDiagnostics") {
    return "Mock diagnostics mode (browser preview)."
  }
  if (action === "setTheme") {
    return { darkTheme: Boolean(p.darkTheme) }
  }
  return { ok: true }
}
