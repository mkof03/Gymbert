import type { ComponentProps } from "react"

import { ScrollArea as ShadcnScrollArea } from "@/shared/components/ui/scroll-area"
import { cn } from "@/shared/lib/utils"

type ScrollAreaProps = ComponentProps<typeof ShadcnScrollArea>

export function ScrollArea({ className, ...props }: ScrollAreaProps) {
  return (
    <ShadcnScrollArea
      className={cn(
        "min-h-0 [&_[data-slot=scroll-area-scrollbar]]:bg-transparent [&_[data-slot=scroll-area-thumb]]:bg-[var(--line,var(--border))] [&_[data-slot=scroll-area-thumb]:hover]:bg-[color-mix(in_srgb,var(--line,var(--border))_70%,var(--muted-ink,var(--muted-foreground)))]",
        "[&_[data-slot=scroll-area-viewport]:focus-visible]:outline-[var(--brand-accent,var(--ring))]",
        className,
      )}
      {...props}
    />
  )
}
