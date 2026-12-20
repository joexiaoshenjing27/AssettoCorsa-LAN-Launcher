import type { ContentOrigin } from "@/types/launcher"
import { useI18n } from "@/lib/i18n"
import { cn } from "@/lib/utils"

export function OriginBadge({
  origin,
  overlay = false,
  className,
}: {
  origin: ContentOrigin
  overlay?: boolean
  className?: string
}) {
  const { t } = useI18n()

  const label =
    origin === 0
      ? t("origin.base", "Base")
      : origin === 1
        ? t("origin.dlc", "DLC")
        : t("origin.mod", "MOD")

  const dotClass =
    origin === 0
      ? "bg-muted-foreground/70"
      : origin === 1
        ? "bg-caution"
        : "bg-primary"

  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 rounded-sm border px-1.5 py-0.5 text-xs font-medium leading-4 shrink-0",
        overlay
          ? "border-white/15 bg-black/65 text-white"
          : "border-border bg-raised/70 text-secondaryText",
        className
      )}
    >
      <span className={cn("h-1.5 w-1.5 rounded-full shrink-0", dotClass)} />
      <span>{label}</span>
    </span>
  )
}
