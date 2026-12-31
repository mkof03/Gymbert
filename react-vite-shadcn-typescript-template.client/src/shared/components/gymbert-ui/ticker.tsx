import { Asterisk } from "lucide-react"

import { cn } from "@/shared/lib/utils"

type TickerProps = {
  items: readonly string[]
  className?: string
}

export function Ticker({ items, className }: TickerProps) {
  if (items.length === 0) return null

  return (
    <div
      className={cn(
        "group overflow-hidden bg-[var(--ink)] py-5 font-[family-name:var(--display)] text-[length:clamp(1.3rem,1.9vw,1.8rem)] leading-[1.04] font-normal tracking-[0.025em] text-[var(--paper)] uppercase max-[740px]:py-3 max-[740px]:text-[1.1rem]",
        className,
      )}
      aria-hidden="true"
    >
      <style href="gymbert-ticker-motion" precedence="default">{`
        @keyframes gymbert-ticker-scroll {
          from { transform: translateX(0); }
          to { transform: translateX(-50%); }
        }
      `}</style>
      <div
        className="flex w-max motion-safe:animate-[gymbert-ticker-scroll_24s_linear_infinite] group-hover:[animation-play-state:paused]"
        data-slot="ticker-track"
      >
        {[0, 1].map(copy => (
          <div className="flex min-w-screen flex-none items-center justify-around" key={copy}>
            {items.map((phrase, index) => (
              <span className="flex flex-none -skew-x-[5deg] items-center whitespace-nowrap" key={index}>
                <Asterisk
                  size={34}
                  strokeWidth={3}
                  className="mr-3 ml-[clamp(26px,3vw,60px)] flex-none text-[var(--brand-accent)] max-[740px]:mr-2.5 max-[740px]:ml-5 max-[740px]:w-[25px]"
                />
                {phrase}
              </span>
            ))}
          </div>
        ))}
      </div>
    </div>
  )
}
