import { SlidersHorizontal } from 'lucide-react'
import { Link } from 'react-router'
import { DrawerSection } from '@/components/drawer/DrawerSection'
import { RiskBadge } from '@/components/RiskBadge'
import type { PullRequestDetail, SignalScore } from '@/lib/api'
import { SIGNAL_LABELS } from '@/lib/signals'
import { cn } from '@/lib/utils'

function sortSignals(signals: SignalScore[]): SignalScore[] {
  return [...signals].sort((a, b) => b.points - a.points || b.maxPoints - a.maxPoints)
}

export function ScoreBreakdown({ pr }: { pr: PullRequestDetail }) {
  return (
    <DrawerSection
      title="Why this score"
      aside={
        <Link
          to="/settings"
          className="inline-flex items-center gap-1 underline-offset-2 hover:text-foreground hover:underline"
        >
          <SlidersHorizontal className="size-3" aria-hidden />
          Adjust weights
        </Link>
      }
    >
      <div className="flex items-center gap-3">
        <RiskBadge level={pr.riskLevel} score={pr.score} className="text-sm" />
        <span className="text-sm text-muted-foreground">out of 100</span>
      </div>

      {/* Meter list: one row per signal, its points against the most it can add. */}
      <ul className="flex flex-col gap-3">
        {sortSignals(pr.signals).map((signal) => (
          <SignalMeter key={signal.signal} signal={signal} />
        ))}
      </ul>
    </DrawerSection>
  )
}

function SignalMeter({ signal }: { signal: SignalScore }) {
  const off = signal.maxPoints === 0
  const share = off ? 0 : Math.min(100, (signal.points / signal.maxPoints) * 100)

  return (
    <li className="flex flex-col gap-1">
      <div className="flex items-baseline justify-between gap-2 text-sm">
        <span className={cn('font-medium', signal.points === 0 && 'text-muted-foreground')}>
          {SIGNAL_LABELS[signal.signal]}
        </span>
        {off ? (
          <span className="text-xs text-muted-foreground">Turned off</span>
        ) : (
          <span className="text-xs text-muted-foreground tabular-nums">
            <span className="font-semibold text-foreground">{signal.points}</span> / {signal.maxPoints}
            <span className="sr-only"> points</span>
          </span>
        )}
      </div>
      {!off && (
        <div className="h-1.5 rounded-full bg-chart-1-track" aria-hidden>
          {share > 0 && <div className="h-full rounded-full bg-chart-1" style={{ width: `${share}%` }} />}
        </div>
      )}
      <p className="text-xs text-muted-foreground">{signal.reason}</p>
    </li>
  )
}
