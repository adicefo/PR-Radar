import { RiskLevelIcon } from '@/components/RiskBadge'
import type { RiskLevel } from '@/lib/api'

/** What the thresholds mean, for example "Low 0–29 · Medium 30–59 · High 60–100". */
export function RiskBands({ medium, high }: { medium: number; high: number }) {
  const bands: { level: RiskLevel; from: number; to: number }[] = [
    { level: 'Low', from: 0, to: medium - 1 },
    { level: 'Medium', from: medium, to: high - 1 },
    { level: 'High', from: high, to: 100 },
  ]

  return (
    <ul className="flex flex-wrap gap-x-4 gap-y-1 border-t pt-3 text-sm" aria-label="Score ranges">
      {bands.map(({ level, from, to }) => (
        <li key={level} className="flex items-center gap-1.5">
          <RiskLevelIcon level={level} className="size-4" />
          <span className="font-medium">{level}</span>
          <span className="text-muted-foreground tabular-nums">
            {from > to ? 'never' : from === to ? from : `${from}–${to}`}
          </span>
        </li>
      ))}
    </ul>
  )
}
