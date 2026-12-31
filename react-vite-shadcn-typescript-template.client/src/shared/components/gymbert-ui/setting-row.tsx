import type { ComponentProps } from "react"
import { Button } from "./button"
import { cn } from "@/shared/lib/utils"

const rowClass = "flex w-full items-center justify-between gap-4 border-t border-[var(--line)] py-[17px] text-left font-[620] [&_p]:text-[0.87rem] [&_p]:font-[450] [&_span]:text-[0.87rem] [&_span]:font-[450] [&_input]:size-[21px] [&_input]:shrink-0 [&_input]:accent-[var(--ink)]"

export function SettingRow({ className, ...props }: ComponentProps<"div">) {
  return <div className={cn(rowClass, className)} {...props} />
}

export function SettingLabel({ className, ...props }: ComponentProps<"label">) {
  return <label className={cn(rowClass, className)} {...props} />
}

export function SettingAction({ className, ...props }: ComponentProps<typeof Button>) {
  return <Button variant="outline" size="compact" data-setting-action="" className={cn("mt-2 w-full justify-start text-left [&>span]:w-full [&>span]:justify-between", className)} {...props} />
}
