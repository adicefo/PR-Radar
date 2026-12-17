import { CircleAlert, CircleCheck, type LucideIcon, TriangleAlert } from 'lucide-react'
import { cn } from '@/lib/utils'
import type { RiskLevel } from '@/lib/api'

// Red = high, amber = medium, green = low. Each level also has its own icon and text, so colour is never the only cue.
const STYLES: Record<RiskLevel, { icon: LucideIcon; label: string; className: string }> = {
  High: {
    icon: CircleAlert,
    label: 'High',
    className: 'border-red-200 bg-red-50 text-red-800 dark:border-red-900 dark:bg-red-950 dark:text-red-300',
  },
  Medium: {
    icon: TriangleAlert,
    label: 'Medium',
    className: 'border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-900 dark:bg-amber-950 dark:text-amber-300',
  },
  Low: {
    icon: CircleCheck,
    label: 'Low',
    className: 'border-green-200 bg-green-50 text-green-800 dark:border-green-900 dark:bg-green-950 dark:text-green-300',
  },
}

const ICON_COLORS: Record<RiskLevel, string> = {
  High: 'text-red-600 dark:text-red-400',
  Medium: 'text-amber-600 dark:text-amber-400',
  Low: 'text-green-600 dark:text-green-400',
}

/** The level's icon in its colour. Decorative: always put the level's name next to it. */
export function RiskLevelIcon({ level, className }: { level: RiskLevel; className?: string }) {
  const Icon = STYLES[level].icon
  return <Icon className={cn('shrink-0', ICON_COLORS[level], className)} aria-hidden />
}

/** The score with its risk level, for example "High · 82". */
export function RiskBadge({ level, score, className }: { level: RiskLevel; score: number; className?: string }) {
  const { icon: Icon, label, className: levelClassName } = STYLES[level]

  return (
    <span
      className={cn(
        'inline-flex w-fit items-center gap-1.5 rounded-md border px-2 py-1 text-xs font-medium whitespace-nowrap',
        levelClassName,
        className,
      )}
      title={`${label} risk, score ${score} out of 100`}
    >
      <Icon className="size-3.5 shrink-0" aria-hidden />
      <span aria-hidden>
        {label} · <span className="tabular-nums">{score}</span>
      </span>
      <span className="sr-only">
        {label} risk, score {score} out of 100
      </span>
    </span>
  )
}
