import { useEffect, useState } from "react"
import { CarFront, MapPinned } from "lucide-react"
import { getContentAssetUrl } from "@/lib/bridge"
import { cn } from "@/lib/utils"

export function MediaPreview({
  relUrl,
  kind,
  alt,
  className,
  children,
}: {
  relUrl: string
  kind: "car" | "track"
  alt: string
  className?: string
  children?: React.ReactNode
}) {
  const [failed, setFailed] = useState(false)
  const resolved = getContentAssetUrl(relUrl)

  useEffect(() => {
    setFailed(false)
  }, [relUrl])

  return (
    <div
      className={cn(
        "relative overflow-hidden rounded-lg border border-border bg-raised aspect-[16/9] flex items-center justify-center",
        className
      )}
    >
      {resolved && !failed ? (
        <img
          src={resolved}
          alt={alt}
          onError={() => setFailed(true)}
          className="h-full w-full object-cover"
        />
      ) : (
        <div className="flex flex-col items-center justify-center gap-2 text-muted-foreground select-none px-4 text-center">
          {kind === "car" ? (
            <CarFront className="h-6 w-6 stroke-[1.5]" />
          ) : (
            <MapPinned className="h-6 w-6 stroke-[1.5]" />
          )}
          <span className="text-xs font-mono text-muted-foreground truncate max-w-full">
            {alt}
          </span>
        </div>
      )}
      <div className="pointer-events-none absolute inset-x-0 bottom-0 h-16 bg-gradient-to-t from-black/75 via-black/30 to-transparent" />
      {children}
    </div>
  )
}
