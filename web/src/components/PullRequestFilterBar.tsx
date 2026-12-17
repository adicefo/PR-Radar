import { Search, X } from 'lucide-react'
import { useId } from 'react'
import { RiskLevelIcon } from '@/components/RiskBadge'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { RISK_LEVELS, SCORING_SIGNALS, type PullRequestSummary, type RiskLevel } from '@/lib/api'
import { plural } from '@/lib/format'
import { hasActiveFilters, NO_FILTERS, type PullRequestFilters } from '@/lib/pullRequestFilters'
import { cn } from '@/lib/utils'
import { SIGNAL_LABELS } from '@/lib/signals'

const LEVEL_ORDER: RiskLevel[] = [...RISK_LEVELS].reverse()

/** One row of controls that scopes the pull request table below it. The filters themselves live in the URL. */
export function PullRequestFilterBar({
  pullRequests,
  filters,
  shown,
  onChange,
}: {
  /** Every open pull request, for the per-level counts. */
  pullRequests: PullRequestSummary[]
  filters: PullRequestFilters
  /** How many pull requests pass the filters. */
  shown: number
  onChange: (filters: PullRequestFilters) => void
}) {
  const draftsId = useId()
  const signalId = useId()
  const active = hasActiveFilters(filters)

  const toggleLevel = (level: RiskLevel) => {
    const riskLevels = filters.riskLevels.includes(level)
      ? filters.riskLevels.filter((l) => l !== level)
      : RISK_LEVELS.filter((l) => l === level || filters.riskLevels.includes(l))
    onChange({ ...filters, riskLevels })
  }

  return (
    <div className="flex flex-wrap items-center gap-2">
      <div className="relative w-full sm:w-52">
        <Search
          className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
          aria-hidden
        />
        <Input
          type="search"
          placeholder="Search pull requests"
          aria-label="Search pull requests"
          className="bg-background pl-8"
          value={filters.search}
          onChange={(event) => onChange({ ...filters, search: event.target.value })}
        />
      </div>

      <div role="group" aria-label="Risk level" className="flex items-center gap-1">
        {LEVEL_ORDER.map((level) => {
          const pressed = filters.riskLevels.includes(level)
          const count = pullRequests.filter((pr) => pr.riskLevel === level).length
          return (
            <Button
              key={level}
              variant="outline"
              size="sm"
              aria-pressed={pressed}
              onClick={() => toggleLevel(level)}
              className={cn(pressed && 'border-foreground/40 bg-muted')}
            >
              <RiskLevelIcon level={level} />
              {level}
              <span className="text-muted-foreground tabular-nums">{count}</span>
            </Button>
          )
        })}
      </div>

      <Label htmlFor={signalId} className="sr-only">
        Flagged by signal
      </Label>
      <NativeSelect
        id={signalId}
        size="sm"
        className="bg-background"
        value={filters.signal ?? ''}
        onChange={(event) => {
          const signal = SCORING_SIGNALS.find((s) => s === event.target.value) ?? null
          onChange({ ...filters, signal })
        }}
      >
        <NativeSelectOption value="">Any reason</NativeSelectOption>
        {SCORING_SIGNALS.map((signal) => (
          <NativeSelectOption key={signal} value={signal}>
            Flagged: {SIGNAL_LABELS[signal]}
          </NativeSelectOption>
        ))}
      </NativeSelect>

      <div className="flex items-center gap-2 px-1">
        <Checkbox
          id={draftsId}
          checked={filters.hideDrafts}
          onCheckedChange={(checked) => onChange({ ...filters, hideDrafts: checked === true })}
        />
        <Label htmlFor={draftsId} className="font-normal">
          Hide drafts
        </Label>
      </div>

      {active && (
        <Button variant="ghost" size="sm" onClick={() => onChange(NO_FILTERS)}>
          <X aria-hidden />
          Clear filters
        </Button>
      )}

      <p className="ml-auto text-xs text-muted-foreground" aria-live="polite">
        {active ? `Showing ${shown} of ${plural(pullRequests.length, 'pull request')}` : null}
      </p>
    </div>
  )
}
