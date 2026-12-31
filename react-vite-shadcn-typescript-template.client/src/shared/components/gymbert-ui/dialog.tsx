import { useId, type ComponentPropsWithRef, type ReactNode } from "react"
import { X } from "lucide-react"

import { Button } from "./button"
import { cn } from "@/shared/lib/utils"

type DialogProps = Omit<ComponentPropsWithRef<"dialog">, "title"> & {
  title: ReactNode
  description?: ReactNode
  icon?: ReactNode
}

export function Dialog({ title, description, icon, children, className, ...props }: DialogProps) {
  const titleId = useId()
  const descriptionId = useId()

  return (
    <dialog
      className={cn("gymbert-dialog", className)}
      aria-labelledby={titleId}
      aria-describedby={description ? descriptionId : undefined}
      {...props}
    >
      <Button variant="ghost" size="icon" className="close" aria-label="Close" onClick={event => event.currentTarget.closest("dialog")?.close()}>
        <X aria-hidden="true" />
      </Button>
      {icon}
      <h2 id={titleId}>{title}</h2>
      {description && <p id={descriptionId}>{description}</p>}
      {children}
    </dialog>
  )
}
