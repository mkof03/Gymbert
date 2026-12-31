import { Accordion as AccordionPrimitive } from "@base-ui/react/accordion"
import { Plus } from "lucide-react"

import { cn } from "@/shared/lib/utils"

export function Accordion(props: AccordionPrimitive.Root.Props) {
  return <AccordionPrimitive.Root {...props} />
}

export function AccordionItem({ className, ...props }: AccordionPrimitive.Item.Props) {
  return (
    <AccordionPrimitive.Item
      className={cn("border-b border-[var(--line)] py-[18px]", className)}
      {...props}
    />
  )
}

export function AccordionTrigger({ className, children, ...props }: AccordionPrimitive.Trigger.Props) {
  return (
    <AccordionPrimitive.Header className="m-0! [font:inherit]!">
      <AccordionPrimitive.Trigger
        className={cn("group flex w-full items-center justify-between gap-2.5 text-left text-[1.15rem] font-[680]", className)}
        {...props}
      >
        {children}
        <Plus className="flex-none transition-transform duration-250 ease-in-out group-aria-expanded:rotate-[135deg] motion-reduce:transition-none" aria-hidden="true" />
      </AccordionPrimitive.Trigger>
    </AccordionPrimitive.Header>
  )
}

export function AccordionContent({ className, children, ...props }: AccordionPrimitive.Panel.Props) {
  return (
    <AccordionPrimitive.Panel
      className={cn(
        "h-[var(--accordion-panel-height)] overflow-hidden transition-[height,opacity] duration-250 ease-in-out",
        "data-starting-style:h-0 data-ending-style:h-0 data-starting-style:opacity-0 data-ending-style:opacity-0 motion-reduce:transition-none",
        className,
      )}
      {...props}
    >
      <div className="pt-[18px] leading-[1.65]">{children}</div>
    </AccordionPrimitive.Panel>
  )
}
