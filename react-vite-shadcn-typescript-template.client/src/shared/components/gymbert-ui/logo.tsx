import type { ComponentPropsWithoutRef } from "react"

import { cn } from "@/shared/lib/utils"

type LogoMarkProps = Omit<ComponentPropsWithoutRef<"img">, "src"> & { size?: number }

export function LogoMark({ size = 46, alt = "", ...props }: LogoMarkProps) {
  return <img src="/favicon.svg" width={size} alt={alt} {...props} />
}

type LogoProps = {
  href?: string
  size?: "default" | "compact"
  className?: string
}

export function Logo({ href, size = "default", className }: LogoProps) {
  const classes = cn(
    "inline-flex -skew-x-[6deg] items-center gap-[9px] font-[family-name:var(--display)] text-[2rem] leading-[1.04] font-normal tracking-[-0.03em] uppercase max-[740px]:gap-1.5 max-[740px]:text-[1.55rem]",
    className,
  )
  const content = (
    <>
      <LogoMark size={size === "compact" ? 36 : 46} className="max-[740px]:w-[38px]" />
      Gymbert
    </>
  )

  return href ? <a href={href} className={classes}>{content}</a> : <span className={classes}>{content}</span>
}
