import { useMemo, useState } from "react"
import {
  Archive,
  ExternalLink,
  FolderOpen,
  Search,
  Trash2,
  Upload,
} from "lucide-react"
import type { InstalledModItem } from "@/types/launcher"
import { useI18n } from "@/lib/i18n"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Checkbox } from "@/components/ui/checkbox"
import { ScrollArea } from "@/components/ui/scroll-area"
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
import { StatusDot } from "@/components/StatusDot"
import { cn } from "@/lib/utils"

const MOD_SITES = [
  "https://www.overtake.gg/downloads/categories/assetto-corsa.1/",
  "https://www.assettoworld.com/",
  "https://www.vosan.co/",
  "https://shutokorevivalproject.com/",
  "https://racesimstudio.com/",
  "https://www.virtual-racing-cars.com/",
  "https://assettocorsa.club/",
]

interface ModsPageProps {
  mods: InstalledModItem[]
  onPickArchive: () => Promise<void>
  onExportMods: (folderPaths: string[]) => Promise<void>
  onOpenFolder: (folderPath: string) => Promise<void>
  onDeleteMods: (folderPaths: string[]) => Promise<void>
  onOpenUrl: (url: string) => Promise<void>
}

export function ModsPage({
  mods,
  onPickArchive,
  onExportMods,
  onOpenFolder,
  onDeleteMods,
  onOpenUrl,
}: ModsPageProps) {
  const { t, tf } = useI18n()
  const [filterType, setFilterType] = useState<"all" | "car" | "track">("all")
  const [search, setSearch] = useState("")
  const [selectedPaths, setSelectedPaths] = useState<string[]>([])
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false)
  const [busy, setBusy] = useState(false)

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase()
    return mods.filter((m) => {
      if (filterType === "car" && !m.isCar) return false
      if (filterType === "track" && m.isCar) return false
      if (!q) return true
      return (
        m.name.toLowerCase().includes(q) ||
        m.id.toLowerCase().includes(q) ||
        (m.author || "").toLowerCase().includes(q)
      )
    })
  }, [mods, filterType, search])

  const selectedSet = useMemo(() => new Set(selectedPaths), [selectedPaths])

  function toggleOne(path: string) {
    setSelectedPaths((prev) =>
      prev.includes(path) ? prev.filter((p) => p !== path) : [...prev, path]
    )
  }

  function toggleAllVisible() {
    const allSelected =
      filtered.length > 0 && filtered.every((m) => selectedSet.has(m.folderPath))
    if (allSelected) {
      setSelectedPaths([])
    } else {
      setSelectedPaths(filtered.map((m) => m.folderPath))
    }
  }

  async function handleConfirmDelete() {
    if (selectedPaths.length === 0) return
    setBusy(true)
    try {
      await onDeleteMods(selectedPaths)
      setSelectedPaths([])
      setConfirmDeleteOpen(false)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 pb-6">
      {/* Left: Installed MODs Manager */}
      <Card className="lg:col-span-8 flex flex-col">
        <CardHeader className="pb-4 flex flex-row items-center justify-between gap-3 space-y-0">
          <CardTitle>{t("mods.card_list", "Installed MODs")}</CardTitle>
          <span className="font-mono tabular-nums text-xs text-muted-foreground">
            {tf("ui.mods_count", filtered.length, mods.length)}
          </span>
        </CardHeader>
        <CardContent className="space-y-4 flex-1 flex flex-col">
          {/* Quiet Graphite Archive Dropzone */}
          <button
            type="button"
            onClick={() => onPickArchive()}
            className="w-full rounded-lg border border-dashed border-input bg-raised/40 hover:bg-raised hover:border-foreground/25 transition-colors duration-150 ease-out p-4 flex items-center gap-3 text-left focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
          >
            <div className="h-9 w-9 rounded-md border border-border bg-card flex items-center justify-center text-secondaryText shrink-0">
              <Upload className="h-4 w-4 stroke-[1.5]" />
            </div>
            <div className="text-[13px] text-foreground leading-snug">
              {t(
                "mods.drop_banner",
                "Drop or select .zip / .7z / .rar to install Car MOD, Track MOD, AssettoServer, or CSP"
              )}
            </div>
          </button>

          {/* Filter & Action Toolbar */}
          <div className="flex flex-wrap items-center gap-2">
            <div className="flex items-center gap-1 p-1 rounded-lg border border-border bg-muted">
              {(
                [
                  { id: "all", label: t("mods.filter.0", "All") },
                  { id: "car", label: t("mods.filter.1", "Cars") },
                  { id: "track", label: t("mods.filter.2", "Tracks") },
                ] as const
              ).map((tab) => (
                <button
                  key={tab.id}
                  type="button"
                  onClick={() => setFilterType(tab.id)}
                  className={cn(
                    "h-7 px-2.5 rounded-md text-xs font-medium transition-[background-color,color] duration-150 ease-out",
                    filterType === tab.id
                      ? "bg-card dark:bg-raised text-foreground shadow-[0_1px_2px_rgba(0,0,0,0.05)] dark:shadow-[inset_0_1px_0_rgba(255,255,255,0.08)]"
                      : "text-muted-foreground hover:text-foreground"
                  )}
                >
                  {tab.label}
                </button>
              ))}
            </div>

            <div className="relative flex-1 min-w-[180px]">
              <Search className="h-4 w-4 stroke-[1.5] text-muted-foreground absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
              <Input
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder={t("ui.search_mods", "Search MODs")}
                className="pl-9"
              />
            </div>

            <Button
              variant="outline"
              disabled={selectedPaths.length === 0}
              onClick={() => onExportMods(selectedPaths)}
            >
              <Archive className="text-muted-foreground" />
              {t("mods.btn_export", "Export ZIP")}
            </Button>
            <Button
              variant="outline"
              disabled={selectedPaths.length === 0}
              onClick={() => onOpenFolder(selectedPaths[0])}
            >
              <FolderOpen className="text-muted-foreground" />
              {t("mods.btn_open_folder", "Open Folder")}
            </Button>
            <Button
              variant="destructive"
              disabled={selectedPaths.length === 0}
              onClick={() => setConfirmDeleteOpen(true)}
            >
              <Trash2 />
              {t("mods.btn_delete", "Delete")}
            </Button>
          </div>

          {/* MODs Table */}
          <ScrollArea className="h-[464px] rounded-lg border border-border">
            <Table>
              <TableHeader>
                <TableRow className="bg-muted/50 hover:bg-muted/50">
                  <TableHead className="w-10">
                    <Checkbox
                      checked={
                        filtered.length > 0 &&
                        filtered.every((m) => selectedSet.has(m.folderPath))
                      }
                      onCheckedChange={toggleAllVisible}
                    />
                  </TableHead>
                  <TableHead className="w-24">{t("mods.col_type", "Type")}</TableHead>
                  <TableHead>{t("mods.col_name", "Name")}</TableHead>
                  <TableHead>{t("mods.col_id", "Folder ID")}</TableHead>
                  <TableHead>{t("mods.col_author", "Author")}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {filtered.map((item) => {
                  const checked = selectedSet.has(item.folderPath)
                  return (
                    <TableRow
                      key={item.folderPath}
                      tabIndex={0}
                      data-state={checked ? "selected" : undefined}
                      className="cursor-pointer"
                      onClick={() => toggleOne(item.folderPath)}
                      onKeyDown={(e) => {
                        if (e.key === " " || e.key === "Enter") {
                          e.preventDefault()
                          toggleOne(item.folderPath)
                        }
                      }}
                    >
                      <TableCell onClick={(e) => e.stopPropagation()}>
                        <Checkbox
                          checked={checked}
                          onCheckedChange={() => toggleOne(item.folderPath)}
                        />
                      </TableCell>
                      <TableCell>
                        <span className="inline-flex items-center gap-1.5 text-xs text-secondaryText">
                          <StatusDot tone={item.isCar ? "armed" : "live"} />
                          <span>{item.kind}</span>
                        </span>
                      </TableCell>
                      <TableCell className="font-medium text-foreground">{item.name}</TableCell>
                      <TableCell className="font-mono text-xs text-muted-foreground">
                        {item.id}
                      </TableCell>
                      <TableCell className="text-secondaryText">{item.author}</TableCell>
                    </TableRow>
                  )
                })}
                {filtered.length === 0 && (
                  <TableRow className="hover:bg-transparent">
                    <TableCell colSpan={5} className="h-36 text-center text-xs text-muted-foreground">
                      {t("ui.no_mods", "No user MODs installed")}
                    </TableCell>
                  </TableRow>
                )}
              </TableBody>
            </Table>
          </ScrollArea>
        </CardContent>
      </Card>

      {/* Right: Curated MOD Sources */}
      <Card className="lg:col-span-4">
        <CardHeader className="pb-4">
          <CardTitle>{t("mods.card_sites", "Curated MOD Sources")}</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {MOD_SITES.map((url, idx) => (
            <button
              key={url}
              type="button"
              onClick={() => onOpenUrl(url)}
              className="w-full text-left rounded-lg border border-border bg-background/60 hover:bg-raised transition-colors duration-150 ease-out p-3 group focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
            >
              <div className="flex items-center justify-between gap-2">
                <span className="text-[13px] font-medium text-foreground">
                  {t(`mods.site.${idx}.title`, url)}
                </span>
                <ExternalLink className="h-4 w-4 stroke-[1.5] text-muted-foreground shrink-0 group-hover:text-foreground transition-colors duration-150" />
              </div>
              <p className="mt-1 text-xs text-muted-foreground leading-relaxed">
                {t(`mods.site.${idx}.desc`, "")}
              </p>
            </button>
          ))}
        </CardContent>
      </Card>

      {/* Delete Confirm Dialog */}
      <Dialog open={confirmDeleteOpen} onOpenChange={setConfirmDeleteOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t("mods.btn_delete", "Delete Selected MODs")}</DialogTitle>
            <DialogDescription>
              {tf("mods.delete_confirm_msg", selectedPaths.length)}
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setConfirmDeleteOpen(false)}>
              {t("common.cancel", "Cancel")}
            </Button>
            <Button variant="destructive" disabled={busy} onClick={handleConfirmDelete}>
              {t("mods.btn_delete", "Delete")}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
