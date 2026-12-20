import { cn } from "@/lib/utils"

export type StatusTone = "live" | "armed" | "caution" | "error" | "idle"

export function StatusDot({
  tone = "idle",
  className,
}: {
  tone?: StatusTone
  className?: string
}) {
  return (
    <span
      aria-hidden="true"
      className={cn(
        "inline-block h-1.5 w-1.5 rounded-full shrink-0",
        tone === "live" && "bg-positive",
        tone === "armed" && "bg-primary",
        tone === "caution" && "bg-caution",
        tone === "error" && "bg-destructive",
        tone === "idle" && "bg-muted-foreground/50",
        className
      )}
    />
  )
}
