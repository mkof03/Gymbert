import type { ComponentProps } from "react"
import { cva, type VariantProps } from "class-variance-authority"

import { Button as ShadcnButton } from "@/shared/components/ui/button"
import { cn } from "@/shared/lib/utils"

// Keep the native button stationary. Only its painted surface and label move,
// so a cursor near the edge cannot repeatedly enter and leave the hover area.
const lift = [
  "relative isolate border-transparent bg-transparent active:not-aria-[haspopup]:translate-y-0",
  "before:pointer-events-none before:absolute before:-inset-0.5 before:-z-10 before:rounded-[inherit] before:border-2 before:border-[var(--ink)] before:bg-clip-border before:transition-[translate,box-shadow] before:duration-150",
  "enabled:hover:before:-translate-x-0.5 enabled:hover:before:-translate-y-0.5 enabled:hover:before:shadow-[5px_5px_var(--ink)]",
  "enabled:active:before:translate-x-0.5 enabled:active:before:translate-y-0.5 enabled:active:before:shadow-none",
  "enabled:hover:[&>span]:-translate-x-0.5 enabled:hover:[&>span]:-translate-y-0.5",
  "enabled:active:[&>span]:translate-x-0.5 enabled:active:[&>span]:translate-y-0.5",
  "motion-reduce:before:transition-none",
].join(" ")

const buttonVariants = cva(
  "h-auto gap-[11px] rounded-xl border-2 border-[var(--ink)] font-[750] tracking-[-0.02em]",
  {
    variants: {
      variant: {
        primary: `text-white before:bg-[var(--brand-accent)] before:shadow-[4px_4px_var(--ink)] ${lift}`,
        "primary-flat": "border-transparent bg-[var(--brand-accent)] text-white enabled:hover:bg-[color-mix(in_srgb,var(--brand-accent)_88%,var(--ink))]",
        ghost: "border-transparent bg-transparent text-[var(--ink)] enabled:hover:bg-[color-mix(in_srgb,var(--paper)_70%,var(--line))]",
        secondary: "bg-clip-border bg-[var(--ink)] text-[var(--paper)] enabled:hover:bg-[#393831]",
        outline: `text-[var(--ink)] before:bg-[var(--paper)] ${lift}`,
      },
      size: {
        default: "min-h-14 px-[23px] text-base",
        compact: "min-h-11 px-5 text-base max-[740px]:min-h-[39px] max-[740px]:px-3.5 max-[740px]:text-[0.9rem]",
        icon: "size-[42px] min-h-0 p-0 [&_svg:not([class*='size-'])]:size-5",
      },
    },
    defaultVariants: {
      variant: "primary",
      size: "default",
    },
  },
)

type ButtonProps = Omit<ComponentProps<typeof ShadcnButton>, "variant" | "size"> &
  VariantProps<typeof buttonVariants>

export function Button({ className, type = "button", variant = "primary", size = "default", children, ...props }: ButtonProps) {
  const lifts = variant === "primary" || variant === "outline"

  return (
    <ShadcnButton
      type={type}
      variant={null}
      size={null}
      data-gymbert-button=""
      className={cn(buttonVariants({ variant, size }), className)}
      {...props}
    >
      {lifts ? (
        <span className="pointer-events-none inline-flex items-center justify-center gap-[inherit] transition-transform duration-150 motion-reduce:transition-none">
          {children}
        </span>
      ) : children}
    </ShadcnButton>
  )
}
