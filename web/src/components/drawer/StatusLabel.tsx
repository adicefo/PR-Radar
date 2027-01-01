import type { LucideIcon } from 'lucide-react'
import { cn } from '@/lib/utils'

export interface StatusStyle {
  icon: LucideIcon
  label: string
  className: string
}

/** An icon and its word together, so the colour is never the only cue. */
export function StatusLabel({ style }: { style: StatusStyle }) {
  const Icon = style.icon
  return (
    <span className={cn('flex w-36 shrink-0 items-center gap-1.5', style.className)}>
      <Icon className="size-3.5 shrink-0" aria-hidden />
      <span className="text-foreground">{style.label}</span>
    </span>
  )
}
