import { ChevronUp, ExternalLink } from 'lucide-react'
import { useId, useState } from 'react'
import { PullRequestChips } from '@/components/PullRequestChips'
import { RiskBadge } from '@/components/RiskBadge'
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import type { PullRequestSummary, SignalScore } from '@/lib/api'
import { formatDateTime, formatRelative, initials, plural } from '@/lib/format'
import type { RankedPullRequest } from '@/lib/pullRequestFilters'

const TOP_REASONS = 2
const MAX_LABELS = 3

/** The signals that added points, biggest first. Signals that added nothing are not reasons to look. */
function topSignals(signals: SignalScore[]): SignalScore[] {
  return signals.filter((signal) => signal.points > 0).sort((a, b) => b.points - a.points)
}

function Columns() {
  return (
    <TableHeader>
      <TableRow className="hover:bg-transparent">
        <TableHead className="w-10 text-right">
          <span aria-hidden>#</span>
          <span className="sr-only">Rank</span>
        </TableHead>
        <TableHead className="w-32">Risk</TableHead>
        <TableHead>Pull request</TableHead>
        <TableHead className="hidden lg:table-cell">Alerts</TableHead>
        <TableHead className="hidden md:table-cell">Why</TableHead>
        <TableHead className="hidden text-right sm:table-cell">Size</TableHead>
        <TableHead className="hidden text-right lg:table-cell">Updated</TableHead>
      </TableRow>
    </TableHeader>
  )
}

/**
 * Open pull requests in the order given (the API ranks them highest score first). Each keeps its rank in the full
 * list, so filtering never renumbers them. Selecting a title opens its details.
 */
export function PullRequestTable({
  rows,
  selectedId,
  onOpen,
}: {
  rows: RankedPullRequest[]
  selectedId: number | null
  onOpen: (id: number) => void
}) {
  return (
    <Table>
      <Columns />
      <TableBody>
        {rows.map(({ pr, rank }) => (
          <PullRequestRow key={pr.id} pr={pr} rank={rank} selected={pr.id === selectedId} onOpen={onOpen} />
        ))}
      </TableBody>
    </Table>
  )
}

function PullRequestRow({
  pr,
  rank,
  selected,
  onOpen,
}: {
  pr: PullRequestSummary
  rank: number
  selected: boolean
  onOpen: (id: number) => void
}) {
  const reasons = topSignals(pr.signals)
  const opened = formatRelative(pr.createdAt)
  const updated = formatRelative(pr.updatedAt)

  // Every cell is top-aligned, so expanding the reasons only makes the row taller downwards.
  return (
    <TableRow data-state={selected ? 'selected' : undefined}>
      <TableCell className="pt-3 text-right align-top text-muted-foreground tabular-nums">{rank}</TableCell>

      <TableCell className="pt-2.5 align-top">
        <RiskBadge level={pr.riskLevel} score={pr.score} />
      </TableCell>

      <TableCell className="min-w-52 align-top whitespace-normal">
        <div className="flex flex-col gap-1">
          <div className="flex items-baseline gap-1.5">
            <button
              type="button"
              onClick={() => onOpen(pr.id)}
              aria-haspopup="dialog"
              className="cursor-pointer rounded-sm text-left font-medium underline-offset-2 hover:underline focus-visible:ring-2 focus-visible:ring-ring/50 focus-visible:outline-none"
            >
              {pr.title}
              <span className="sr-only">, show score details</span>
            </button>
            <a
              href={pr.htmlUrl}
              target="_blank"
              rel="noreferrer"
              title="Open on GitHub"
              className="shrink-0 self-center rounded-sm p-0.5 text-muted-foreground hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring/50 focus-visible:outline-none"
            >
              <ExternalLink className="size-3" aria-hidden />
              <span className="sr-only">Open pull request #{pr.number} on GitHub in a new tab</span>
            </a>
          </div>

          <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-muted-foreground">
            <span className="tabular-nums">#{pr.number}</span>
            <span className="flex items-center gap-1">
              <Avatar className="size-4">
                {pr.authorAvatarUrl && <AvatarImage src={pr.authorAvatarUrl} alt="" />}
                <AvatarFallback className="text-[8px]">{initials(pr.author)}</AvatarFallback>
              </Avatar>
              {pr.author}
            </span>
            {opened && <span title={formatDateTime(pr.createdAt)}>opened {opened}</span>}
            {pr.isDraft && <Badge variant="outline">Draft</Badge>}
            {pr.labels.slice(0, MAX_LABELS).map((label) => (
              <Badge key={label} variant="secondary">
                {label}
              </Badge>
            ))}
            {pr.labels.length > MAX_LABELS && (
              <span title={pr.labels.slice(MAX_LABELS).join(', ')}>+{pr.labels.length - MAX_LABELS} labels</span>
            )}
          </div>

          {/* The "Alerts" column is hidden on narrow screens, so the chips show here instead. */}
          <PullRequestChips pr={pr} onOpen={() => onOpen(pr.id)} className="lg:hidden" />

          {/* The "Why" column is hidden on narrow screens, so show the biggest reason here instead. */}
          {reasons[0] && <p className="text-xs md:hidden">{reasons[0].reason}</p>}
        </div>
      </TableCell>

      <TableCell className="hidden pt-2.5 align-top lg:table-cell">
        <PullRequestChips
          pr={pr}
          onOpen={() => onOpen(pr.id)}
          fallback={
            <span className="text-xs text-muted-foreground">
              <span aria-hidden>—</span>
              <span className="sr-only">No alerts</span>
            </span>
          }
        />
      </TableCell>

      <TableCell className="hidden max-w-sm min-w-48 align-top whitespace-normal md:table-cell">
        <SignalReasons reasons={reasons} />
      </TableCell>

      <TableCell className="hidden pt-3 text-right align-top text-xs sm:table-cell">
        <div className="tabular-nums">
          <span className="text-green-700 dark:text-green-400">+{pr.additions.toLocaleString()}</span>{' '}
          <span className="text-red-700 dark:text-red-400">−{pr.deletions.toLocaleString()}</span>
          <span className="sr-only">
            {' '}
            ({plural(pr.additions, 'line')} added, {plural(pr.deletions, 'line')} removed)
          </span>
        </div>
        <div className="text-muted-foreground">{plural(pr.changedFiles, 'file')}</div>
      </TableCell>

      <TableCell className="hidden pt-3 text-right align-top text-xs text-muted-foreground lg:table-cell">
        {updated && <span title={formatDateTime(pr.updatedAt)}>{updated}</span>}
      </TableCell>
    </TableRow>
  )
}

/**
 * The biggest reasons behind a score. Shows the top few; the rest open in place, which makes the row taller.
 * Whether a row is expanded is view state only, so it lives here and not in the query cache.
 */
function SignalReasons({ reasons }: { reasons: SignalScore[] }) {
  const [expanded, setExpanded] = useState(false)
  const listId = useId()

  if (reasons.length === 0) return <span className="text-xs text-muted-foreground">Nothing flagged</span>

  const hidden = reasons.length - TOP_REASONS
  const visible = expanded ? reasons : reasons.slice(0, TOP_REASONS)

  return (
    <div className="flex flex-col gap-1 text-xs">
      <ul id={listId} className="flex flex-col gap-1">
        {visible.map((signal) => (
          <li key={signal.signal} className="flex gap-1.5">
            <span className="shrink-0 font-medium text-muted-foreground tabular-nums">+{signal.points}</span>
            <span>{signal.reason}</span>
          </li>
        ))}
      </ul>

      {hidden > 0 &&
        (expanded ? (
          <button
            type="button"
            onClick={() => setExpanded(false)}
            aria-expanded
            aria-controls={listId}
            title="Show fewer reasons"
            style={{ cursor: "pointer" }}
            className="w-fit rounded-sm p-0.5 text-blue-600 hover:bg-blue-50 hover:text-blue-700 focus-visible:ring-2 focus-visible:ring-blue-500/50 focus-visible:outline-none dark:text-blue-400 dark:hover:bg-blue-950"
          >
            <ChevronUp className="size-4" aria-hidden />
            <span className="sr-only">Show fewer reasons</span>
          </button>
        ) : (
          <button
            type="button"
            onClick={() => setExpanded(true)}
            aria-expanded={false}
            aria-controls={listId}
            style={{ cursor: "pointer" }}
            className="w-fit rounded-sm text-left font-medium text-blue-600 underline-offset-2 hover:text-blue-700 hover:underline focus-visible:ring-2 focus-visible:ring-blue-500/50 focus-visible:outline-none dark:text-blue-400"
          >
            and {plural(hidden, 'more reason')}
          </button>
        ))}
    </div>
  )
}

export function PullRequestTableSkeleton({ rows = 5 }: { rows?: number }) {
  return (
    <Table aria-hidden>
      <Columns />
      <TableBody>
        {Array.from({ length: rows }, (_, index) => (
          <TableRow key={index} className="hover:bg-transparent">
            <TableCell>
              <Skeleton className="ml-auto h-4 w-4" />
            </TableCell>
            <TableCell>
              <Skeleton className="h-6 w-20" />
            </TableCell>
            <TableCell>
              <Skeleton className="h-4 w-3/4" />
              <Skeleton className="mt-2 h-3 w-1/3" />
            </TableCell>
            <TableCell className="hidden lg:table-cell">
              <Skeleton className="h-5 w-32" />
            </TableCell>
            <TableCell className="hidden md:table-cell">
              <Skeleton className="h-3 w-full" />
              <Skeleton className="mt-2 h-3 w-2/3" />
            </TableCell>
            <TableCell className="hidden sm:table-cell">
              <Skeleton className="ml-auto h-3 w-16" />
            </TableCell>
            <TableCell className="hidden lg:table-cell">
              <Skeleton className="ml-auto h-3 w-16" />
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
