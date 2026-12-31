import type { ComponentProps } from "react"
import { Button } from "./button"
import { cn } from "@/shared/lib/utils"

type BadgeProps = ComponentProps<typeof Button>

export function Badge({ className, type = "button", ...props }: BadgeProps) {
  return (
    <Button
      variant="outline"
      size="compact"
      type={type}
      {...props}
      className={cn(
        "min-h-0 rounded-[30px] px-[13px] py-2 text-[0.85rem] font-semibold",
        "max-[740px]:min-h-0 max-[740px]:p-[9px] max-[740px]:text-[0.785rem] max-[370px]:p-2 max-[370px]:text-[0.715rem]",
        className,
      )}
    />
  )
}
