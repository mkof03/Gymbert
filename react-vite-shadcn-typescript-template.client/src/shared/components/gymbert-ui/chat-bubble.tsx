import type { ComponentProps, ReactNode } from "react"
import { cva, type VariantProps } from "class-variance-authority"
import { cn } from "@/shared/lib/utils"

const bubbleVariants = cva("w-fit whitespace-pre-line px-[17px] py-[13px] leading-[1.46]", {
  variants: {
    variant: {
      user: "rounded-[18px_4px_18px_18px] bg-[var(--brand-accent)] text-white text-left",
      other: "rounded-[4px_18px_18px_18px] bg-[color-mix(in_srgb,var(--paper)_70%,var(--line))] text-[var(--ink)]",
    },
  },
  defaultVariants: { variant: "other" },
})

type ChatBubbleProps = ComponentProps<"article"> & VariantProps<typeof bubbleVariants> & {
  avatar?: ReactNode
  attachment?: ReactNode
  metadata?: ReactNode
}

export function ChatBubble({ variant = "other", avatar, attachment, metadata, children, className, ...props }: ChatBubbleProps) {
  return (
    <article
      className={cn(
        "mb-[21px] flex items-start gap-2.5 [overflow-wrap:anywhere] max-[740px]:gap-[7px]",
        variant === "user" && "justify-end text-right",
        className,
      )}
      {...props}
    >
      {avatar && <div className="shrink-0 max-[740px]:[&>img]:w-[30px]">{avatar}</div>}
      <div className="min-w-0 max-w-[min(82%,500px)] max-[740px]:max-w-[calc(100%-38px)]">
        {attachment}
        <p className={bubbleVariants({ variant })}>{children}</p>
        {metadata && <small className="m-[5px] block text-[0.76rem] font-[530] text-[var(--muted-ink)]">{metadata}</small>}
      </div>
    </article>
  )
}
