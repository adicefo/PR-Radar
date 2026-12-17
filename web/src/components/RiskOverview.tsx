import { Bar, BarChart, Cell, LabelList, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { RiskLevelIcon } from '@/components/RiskBadge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { RISK_LEVELS, SCORING_SIGNALS, type PullRequestSummary, type RiskLevel, type ScoringSignal } from '@/lib/api'
import { plural } from '@/lib/format'
import { SIGNAL_LABELS } from '@/lib/signals'

const BAR_ROW_HEIGHT = 32

// Riskiest first, matching the ranking.
const LEVEL_ORDER: RiskLevel[] = [...RISK_LEVELS].reverse()

const LEVEL_FILL: Record<RiskLevel, string> = {
  High: 'bg-risk-high',
  Medium: 'bg-risk-medium',
  Low: 'bg-risk-low',
}

interface SignalDatum {
  signal: ScoringSignal
  label: string
  /** Pull requests this signal added points to. */
  flagged: number
  /** Average points among those pull requests. */
  averagePoints: number
}

function signalData(pullRequests: PullRequestSummary[]): SignalDatum[] {
  return SCORING_SIGNALS.map((signal) => {
    const points = pullRequests
      .map((pr) => pr.signals.find((s) => s.signal === signal)?.points ?? 0)
      .filter((value) => value > 0)
    return {
      signal,
      label: SIGNAL_LABELS[signal],
      flagged: points.length,
      averagePoints: points.length === 0 ? 0 : Math.round(points.reduce((sum, value) => sum + value, 0) / points.length),
    }
  }).sort((a, b) => b.flagged - a.flagged)
}

/**
 * The whole repository at a glance: how the open pull requests split by risk level, and which signals flag the most
 * of them. Always describes every open pull request, not the filtered list, so it stays a fixed reference.
 */
export function RiskOverview({
  pullRequests,
  activeSignal,
  onSelectSignal,
}: {
  pullRequests: PullRequestSummary[]
  activeSignal: ScoringSignal | null
  onSelectSignal: (signal: ScoringSignal | null) => void
}) {
  return (
    <Card>
      <CardContent className="grid gap-8 md:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <RiskSplit pullRequests={pullRequests} />
        <SignalChart pullRequests={pullRequests} activeSignal={activeSignal} onSelectSignal={onSelectSignal} />
      </CardContent>
    </Card>
  )
}

function RiskSplit({ pullRequests }: { pullRequests: PullRequestSummary[] }) {
  const counts = LEVEL_ORDER.map((level) => ({
    level,
    count: pullRequests.filter((pr) => pr.riskLevel === level).length,
  }))
  const summary = counts.map(({ level, count }) => `${count} ${level.toLowerCase()}`).join(', ')

  return (
    <section className="flex flex-col gap-4" aria-labelledby="risk-split-title">
      <CardHeader className="px-0">
        <CardTitle id="risk-split-title" className="text-sm">
          Risk split
        </CardTitle>
        <CardDescription className="text-xs">{plural(pullRequests.length, 'open pull request')}</CardDescription>
      </CardHeader>

      {/* Thin segmented bar: the legend below carries every number, so the bar itself has no text. */}
      <div className="flex h-2 gap-0.5" role="img" aria-label={`Risk split: ${summary}`}>
        {counts
          .filter(({ count }) => count > 0)
          .map(({ level, count }) => (
            <div
              key={level}
              className={`${LEVEL_FILL[level]} rounded-full`}
              style={{ flexGrow: count, flexBasis: 0 }}
              title={`${level}: ${plural(count, 'pull request')}`}
            />
          ))}
      </div>

      <ul className="grid grid-cols-3 gap-2">
        {counts.map(({ level, count }) => (
          <li key={level} className="flex flex-col gap-0.5">
            <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
              <RiskLevelIcon level={level} className="size-3.5" />
              {level}
            </span>
            <span className="text-xl font-semibold">{count.toLocaleString()}</span>
          </li>
        ))}
      </ul>
    </section>
  )
}

function SignalChart({
  pullRequests,
  activeSignal,
  onSelectSignal,
}: {
  pullRequests: PullRequestSummary[]
  activeSignal: ScoringSignal | null
  onSelectSignal: (signal: ScoringSignal | null) => void
}) {
  const data = signalData(pullRequests)
  const toggle = (signal: ScoringSignal) => onSelectSignal(activeSignal === signal ? null : signal)

  return (
    <section className="flex flex-col gap-4" aria-labelledby="signal-chart-title">
      <CardHeader className="px-0">
        <CardTitle id="signal-chart-title" className="text-sm">
          What's driving risk
        </CardTitle>
        <CardDescription className="text-xs">
          Open pull requests each signal added points to. Select a bar to filter the list.
        </CardDescription>
      </CardHeader>

      <div aria-hidden>
        <ResponsiveContainer width="100%" height={data.length * BAR_ROW_HEIGHT}>
          <BarChart data={data} layout="vertical" margin={{ top: 0, right: 32, bottom: 0, left: 0 }}>
            {/* Bars measure against the number of open pull requests, so a full bar means "all of them". */}
            <XAxis type="number" hide domain={[0, Math.max(pullRequests.length, 1)]} />
            <YAxis
              type="category"
              dataKey="label"
              width={104}
              axisLine={false}
              tickLine={false}
              tick={{ fill: 'var(--muted-foreground)', fontSize: 12 }}
            />
            <Tooltip
              cursor={{ fill: 'var(--muted)' }}
              isAnimationActive={false}
              content={({ active, label }) => {
                const datum = data.find((d) => d.label === label)
                if (!active || !datum) return null
                return <SignalTooltip datum={datum} total={pullRequests.length} />
              }}
            />
            <Bar
              dataKey="flagged"
              barSize={16}
              radius={[0, 4, 4, 0]}
              isAnimationActive={false}
              cursor="pointer"
              onClick={(_, index) => {
                const datum = data[index]
                if (datum) toggle(datum.signal)
              }}
            >
              {data.map((datum) => (
                <Cell
                  key={datum.signal}
                  fill="var(--chart-1)"
                  // Emphasis: when the list is filtered by a signal, the other bars step back.
                  fillOpacity={activeSignal === null || activeSignal === datum.signal ? 1 : 0.3}
                />
              ))}
              <LabelList dataKey="flagged" position="right" fill="var(--foreground)" fontSize={12} />
            </Bar>
          </BarChart>
        </ResponsiveContainer>
      </div>

      {/* The chart's table twin for screen readers; the filter row is the keyboard path to the same filter. */}
      <table className="sr-only">
        <caption>Open pull requests each signal added points to</caption>
        <thead>
          <tr>
            <th scope="col">Signal</th>
            <th scope="col">Pull requests flagged</th>
            <th scope="col">Average points when flagged</th>
          </tr>
        </thead>
        <tbody>
          {data.map((datum) => (
            <tr key={datum.signal}>
              <th scope="row">{datum.label}</th>
              <td>
                {datum.flagged} of {pullRequests.length}
              </td>
              <td>{datum.averagePoints}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}

function SignalTooltip({ datum, total }: { datum: SignalDatum; total: number }) {
  return (
    <div className="rounded-md border bg-popover px-2.5 py-1.5 text-xs text-popover-foreground shadow-md">
      <div className="text-sm font-semibold tabular-nums">
        {datum.flagged} of {total}
      </div>
      <div className="text-muted-foreground">{datum.label}</div>
      {datum.flagged > 0 && <div className="text-muted-foreground">Average {plural(datum.averagePoints, 'point')} when flagged</div>}
    </div>
  )
}
