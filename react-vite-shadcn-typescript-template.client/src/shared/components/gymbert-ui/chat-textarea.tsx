import type { ComponentProps, FormEvent } from "react"
import { ArrowUp, MessageCircle } from "lucide-react"
import { Button } from "./button"
import { cn } from "@/shared/lib/utils"

type ChatTextareaProps = Omit<ComponentProps<"textarea">, "value" | "onChange"> & {
  value: string
  onChange: (value: string) => void
  onSend: () => void
  busy?: boolean
  formClassName?: string
}

export function ChatTextarea({ value, onChange, onSend, busy, className, formClassName, ...props }: ChatTextareaProps) {
  const canSend = !busy && !props.disabled && !props.readOnly && Boolean(value.trim())

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (canSend) onSend()
  }

  return (
    <form
      onSubmit={submit}
      className={cn("flex items-center gap-[13px] rounded-[18px] border-2 border-[var(--ink)] bg-white py-[7px] pr-[7px] pl-4 focus-within:shadow-[0_0_0_3px_color-mix(in_srgb,var(--brand-accent)_29%,transparent)]", formClassName)}
    >
      <MessageCircle size={20} className="shrink-0" aria-hidden="true" />
      <textarea
        rows={1}
        {...props}
        readOnly={busy || props.readOnly}
        value={value}
        onChange={event => onChange(event.target.value)}
        onKeyDown={event => {
          props.onKeyDown?.(event)
          if (!event.defaultPrevented && event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing) {
            event.preventDefault()
            if (canSend) onSend()
          }
        }}
        className={cn("min-w-0 flex-1 resize-none [field-sizing:content] max-h-32 outline-none focus-visible:outline-none!", className)}
      />
      <Button type="submit" variant="primary-flat" size="icon" disabled={!canSend} aria-label="Send">
        <ArrowUp aria-hidden="true" />
      </Button>
    </form>
  )
}
