import type { CSSProperties } from "react"

import { cn } from "@/shared/lib/utils"

type QuipProps = {
  items: readonly (readonly [string, string])[]
  className?: string
  tailClassName?: string
}

const secondsPerQuip = 4
const wipeSeconds = 0.22

export function Quip({ items, className, tailClassName }: QuipProps) {
  if (items.length === 0) return null

  const duration = items.length * secondsPerQuip
  const animationName = `gymbert-quip-wipe-${items.length}`
  const wipePercent = (wipeSeconds / duration) * 100
  const slotPercent = 100 / items.length

  return (
    <div
      className={cn(
        "group relative w-max max-w-full -rotate-6 rounded-[20px] border-[3px] border-[var(--ink)] bg-[#fffef6] px-[1.05em] pt-[.6em] pb-[.77em] text-center font-[family-name:'Permanent_Marker',cursive] text-[length:clamp(1.1rem,1.72vw,1.48rem)] leading-[1.16] font-normal shadow-[5px_5px_var(--ink)] max-[740px]:text-[length:clamp(1rem,4vw,1.23rem)]",
        className,
      )}
      role="group"
      aria-label="Gymbert's quip"
      tabIndex={0}
    >
      {items.length > 1 && (
        <style href={animationName} precedence="default">{`
          @keyframes ${animationName} {
            0% { clip-path: inset(0 100% 0 0); visibility: hidden; }
            0.01% { visibility: visible; }
            ${wipePercent}% { clip-path: inset(0 0 0 0); visibility: visible; }
            ${slotPercent - wipePercent}% { clip-path: inset(0 0 0 0); visibility: visible; }
            ${slotPercent}% { clip-path: inset(0 0 0 100%); visibility: hidden; }
            100% { clip-path: inset(0 0 0 100%); visibility: hidden; }
          }
        `}</style>
      )}
      <svg className={cn("pointer-events-none absolute -top-7 left-[16%] h-8 w-9 overflow-visible", tailClassName)} viewBox="0 0 36 32" aria-hidden="true">
        <path
          d="M 8 30 L 3 3 L 33 30"
          fill="#fffef6"
          stroke="var(--ink)"
          strokeWidth="3"
          strokeLinejoin="round"
          strokeLinecap="round"
        />
      </svg>

      <span className="sr-only">{items[0].join(" ")}</span>
      <div className="grid" aria-hidden="true">
        {items.map(([firstLine, secondLine], index) => (
          <span
            className={cn(
              "col-start-1 row-start-1",
              items.length > 1 && "motion-safe:animate-[var(--quip-animation)] group-hover:[animation-play-state:paused] group-focus-within:[animation-play-state:paused]",
              index > 0 && "motion-reduce:hidden",
            )}
            style={{
              "--quip-animation": `${animationName} ${duration}s linear ${index * secondsPerQuip - wipeSeconds}s infinite both`,
            } as CSSProperties}
            key={index}
          >
            {firstLine}
            <br />
            {secondLine}
          </span>
        ))}
      </div>
    </div>
  )
}
