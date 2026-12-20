import { useEffect, useState } from "react"
import {
  Copy,
  FolderOpen,
  Moon,
  RefreshCw,
  RotateCcw,
  Save,
  Shield,
  Sun,
  Wand2,
} from "lucide-react"
import type { AppConfigData, LanguageItem } from "@/types/launcher"
import { useI18n } from "@/lib/i18n"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Switch } from "@/components/ui/switch"
import { ScrollArea } from "@/components/ui/scroll-area"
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
import { cn } from "@/lib/utils"

interface SettingsPageProps {
  config: AppConfigData
  languages: LanguageItem[]
  currentLanguage: string
  diagnostics: string
  onSaveSettings: (cfg: AppConfigData) => Promise<void>
  onBrowseAcPath: () => Promise<string | null>
  onAutoDetectAcPath: () => Promise<string | null>
  onBrowseAssettoServer: () => Promise<string | null>
  onSetTheme: (dark: boolean) => Promise<void>
  onSetLanguage: (code: string) => Promise<void>
  onAddFirewallRules: () => Promise<void>
  onRestoreDefaults: () => Promise<void>
  onRefreshDiagnostics: () => Promise<void>
  onCopyDiagnostics: () => Promise<void>
}

export function SettingsPage({
  config,
  languages,
  currentLanguage,
  diagnostics,
  onSaveSettings,
  onBrowseAcPath,
  onAutoDetectAcPath,
  onBrowseAssettoServer,
  onSetTheme,
  onSetLanguage,
  onAddFirewallRules,
  onRestoreDefaults,
  onRefreshDiagnostics,
  onCopyDiagnostics,
}: SettingsPageProps) {
  const { t } = useI18n()
  const [draft, setDraft] = useState<AppConfigData>(config)
  const [saving, setSaving] = useState(false)
  const [resetOpen, setResetOpen] = useState(false)

  useEffect(() => {
    setDraft(config)
  }, [config])

  async function handleSave() {
    setSaving(true)
    try {
      await onSaveSettings(draft)
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 pb-6">
      {/* Left: Appearance, Paths & Profile */}
      <div className="lg:col-span-7 space-y-5">
        <Card>
          <CardHeader className="pb-4">
            <CardTitle>{t("set.card_appearance", "Appearance & Language")}</CardTitle>
          </CardHeader>
          <CardContent className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-1.5">
              <Label className="text-xs text-muted-foreground">
                {t("set.lbl_language", "Interface Language")}
              </Label>
              <Select value={currentLanguage} onValueChange={onSetLanguage}>
                <SelectTrigger>
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {languages.map((lang) => (
                    <SelectItem key={lang.code} value={lang.code}>
                      {lang.nativeName}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="space-y-1.5">
              <Label className="text-xs text-muted-foreground">
                {t("set.lbl_theme", "Theme")}
              </Label>
              <div className="grid grid-cols-2 gap-1 p-1 rounded-lg border border-border bg-muted h-9">
                <button
                  type="button"
                  onClick={() => onSetTheme(true)}
                  className={cn(
                    "flex items-center justify-center gap-2 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out",
                    config.darkTheme
                      ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.05)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                      : "text-muted-foreground hover:text-foreground"
                  )}
                >
                  <Moon className="h-4 w-4 stroke-[1.5]" />
                  <span>{t("set.theme.0", "Dark")}</span>
                </button>
                <button
                  type="button"
                  onClick={() => onSetTheme(false)}
                  className={cn(
                    "flex items-center justify-center gap-2 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out",
                    !config.darkTheme
                      ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.05)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                      : "text-muted-foreground hover:text-foreground"
                  )}
                >
                  <Sun className="h-4 w-4 stroke-[1.5]" />
                  <span>{t("set.theme.1", "Light")}</span>
                </button>
              </div>
            </div>
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="pb-4">
            <CardTitle>{t("set.card_paths", "Paths, Driver Profile & Ports")}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="space-y-1.5">
              <Label className="text-xs text-muted-foreground">
                {t("set.lbl_ac_path", "Assetto Corsa Install Path")}
              </Label>
              <div className="flex gap-2">
                <Input
                  value={draft.acPath}
                  onChange={(e) => setDraft({ ...draft, acPath: e.target.value })}
                  className="font-mono text-xs"
                />
                <Button
                  variant="outline"
                  onClick={async () => {
                    const p = await onBrowseAcPath()
                    if (p) setDraft((prev) => ({ ...prev, acPath: p }))
                  }}
                  className="shrink-0"
                >
                  <FolderOpen className="text-muted-foreground" />
                  {t("set.btn_browse_short", "Browse")}
                </Button>
                <Button
                  variant="secondary"
                  onClick={async () => {
                    const p = await onAutoDetectAcPath()
                    if (p) setDraft((prev) => ({ ...prev, acPath: p }))
                  }}
                  className="shrink-0"
                >
                  <Wand2 className="text-muted-foreground" />
                  {t("ui.btn_auto", "Auto")}
                </Button>
              </div>
            </div>

            <div className="space-y-1.5">
              <Label className="text-xs text-muted-foreground">
                {t("set.lbl_as_path", "AssettoServer.exe Path")}
              </Label>
              <div className="flex gap-2">
                <Input
                  value={draft.assettoServerPath}
                  onChange={(e) => setDraft({ ...draft, assettoServerPath: e.target.value })}
                  className="font-mono text-xs"
                />
                <Button
                  variant="outline"
                  onClick={async () => {
                    const p = await onBrowseAssettoServer()
                    if (p) setDraft((prev) => ({ ...prev, assettoServerPath: p }))
                  }}
                  className="shrink-0"
                >
                  <FolderOpen className="text-muted-foreground" />
                  {t("set.btn_browse_short", "Browse")}
                </Button>
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground">
                  {t("set.lbl_player_name", "Driver Name")}
                </Label>
                <Input
                  value={draft.playerName}
                  onChange={(e) => setDraft({ ...draft, playerName: e.target.value })}
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground">
                  {t("set.lbl_team_name", "Team Name")}
                </Label>
                <Input
                  value={draft.teamName}
                  onChange={(e) => setDraft({ ...draft, teamName: e.target.value })}
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground">
                  {t("set.lbl_steam_guid", "Steam GUID")}
                </Label>
                <Input
                  value={draft.steamGuid}
                  onChange={(e) => setDraft({ ...draft, steamGuid: e.target.value })}
                  className="font-mono tabular-nums"
                />
              </div>
            </div>

            <div className="grid grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground">
                  {t("set.lbl_port", "Default UDP/TCP Port")}
                </Label>
                <Input
                  type="number"
                  value={draft.defaultPort}
                  onChange={(e) => setDraft({ ...draft, defaultPort: Number(e.target.value) || 9600 })}
                  className="font-mono tabular-nums"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-muted-foreground">
                  {t("set.lbl_http_port", "Default HTTP Port")}
                </Label>
                <Input
                  type="number"
                  value={draft.defaultHttpPort}
                  onChange={(e) =>
                    setDraft({ ...draft, defaultHttpPort: Number(e.target.value) || 8081 })
                  }
                  className="font-mono tabular-nums"
                />
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-1">
              <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                <span className="text-secondaryText">
                  {t("set.chk_confirm_host", "Confirm before starting server")}
                </span>
                <Switch
                  checked={draft.confirmBeforeHost}
                  onCheckedChange={(v) => setDraft({ ...draft, confirmBeforeHost: v })}
                />
              </label>
              <label className="flex items-center justify-between gap-2 text-xs cursor-pointer">
                <span className="text-secondaryText">
                  {t("set.chk_confirm_mod", "Confirm before installing MODs")}
                </span>
                <Switch
                  checked={draft.confirmBeforeInstallMod}
                  onCheckedChange={(v) => setDraft({ ...draft, confirmBeforeInstallMod: v })}
                />
              </label>
            </div>

            <div className="flex flex-wrap items-center justify-between gap-3 pt-4 border-t border-border">
              <div className="flex flex-wrap gap-2">
                <Button variant="outline" onClick={onAddFirewallRules}>
                  <Shield className="text-muted-foreground" />
                  {t("set.btn_firewall", "Add Firewall Rules")}
                </Button>
                <Button variant="ghost" onClick={() => setResetOpen(true)}>
                  <RotateCcw className="text-muted-foreground" />
                  {t("set.btn_restore", "Restore Defaults")}
                </Button>
              </div>
              <Button disabled={saving} onClick={handleSave}>
                <Save />
                {t("set.btn_save", "Save Settings")}
              </Button>
            </div>
          </CardContent>
        </Card>
      </div>

      {/* Right: Theme-Aware Diagnostics Console */}
      <Card className="lg:col-span-5 flex flex-col">
        <CardHeader className="pb-4 flex flex-row items-center justify-between gap-3 space-y-0">
          <CardTitle>{t("set.card_diag", "System Diagnostics")}</CardTitle>
          <div className="flex items-center gap-2">
            <Button size="icon" variant="ghost" onClick={onRefreshDiagnostics} title="Refresh">
              <RefreshCw className="text-muted-foreground" />
            </Button>
            <Button size="sm" variant="outline" onClick={onCopyDiagnostics}>
              <Copy className="text-muted-foreground" />
              {t("ui.copy_diag", "Copy")}
            </Button>
          </div>
        </CardHeader>
        <CardContent className="flex-1">
          <ScrollArea className="h-[488px] rounded-lg border border-border bg-terminal text-secondaryText p-4 font-mono text-xs leading-relaxed">
            <pre className="whitespace-pre-wrap break-all">{diagnostics || "—"}</pre>
          </ScrollArea>
        </CardContent>
      </Card>

      {/* Restore Defaults Dialog */}
      <Dialog open={resetOpen} onOpenChange={setResetOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t("set.btn_restore", "Restore Defaults")}</DialogTitle>
            <DialogDescription>
              {t("set.restore_confirm_msg", "Reset settings to factory defaults?")}
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setResetOpen(false)}>
              {t("common.cancel", "Cancel")}
            </Button>
            <Button
              variant="destructive"
              onClick={async () => {
                await onRestoreDefaults()
                setResetOpen(false)
              }}
            >
              {t("set.btn_restore", "Restore Defaults")}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
