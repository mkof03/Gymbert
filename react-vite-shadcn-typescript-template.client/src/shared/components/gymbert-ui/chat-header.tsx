import type { ComponentProps, ReactNode } from "react"
import { cn } from "@/shared/lib/utils"

type ChatHeaderProps = ComponentProps<"header"> & {
  avatar?: ReactNode
  title: string
  description?: ReactNode
  actions?: ReactNode
}

export function ChatHeader({ avatar, title, description, actions, className, ...props }: ChatHeaderProps) {
  return (
    <header className={cn("flex items-center gap-[9px] border-b-2 bg-[var(--paper)] px-[5%] py-[17px] max-[740px]:px-[4%]", className)} {...props}>
      {avatar}
      <div>
        <h1 className="text-[1.75rem] -skew-x-[5deg]">{title}</h1>
        {description && <small className="text-[0.76rem] font-[530] text-[var(--muted-ink)]">{description}</small>}
      </div>
      {actions && <div className="ml-auto">{actions}</div>}
    </header>
  )
}
