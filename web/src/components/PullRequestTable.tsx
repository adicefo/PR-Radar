import { ExternalLink } from 'lucide-react'
import { RiskBadge } from '@/components/RiskBadge'
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import type { PullRequestSummary, SignalScore } from '@/lib/api'
import { formatDateTime, formatRelative, initials, plural } from '@/lib/format'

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
        <TableHead className="hidden md:table-cell">Why</TableHead>
        <TableHead className="hidden text-right sm:table-cell">Size</TableHead>
        <TableHead className="hidden text-right lg:table-cell">Updated</TableHead>
      </TableRow>
    </TableHeader>
  )
}

/** Open pull requests in the order given (the API ranks them highest score first). */
export function PullRequestTable({ pullRequests }: { pullRequests: PullRequestSummary[] }) {
  return (
    <Table>
      <Columns />
      <TableBody>
        {pullRequests.map((pr, index) => (
          <PullRequestRow key={pr.id} pr={pr} rank={index + 1} />
        ))}
      </TableBody>
    </Table>
  )
}

function PullRequestRow({ pr, rank }: { pr: PullRequestSummary; rank: number }) {
  const reasons = topSignals(pr.signals)
  const shown = reasons.slice(0, TOP_REASONS)
  const hidden = reasons.length - shown.length
  const opened = formatRelative(pr.createdAt)
  const updated = formatRelative(pr.updatedAt)

  return (
    <TableRow className="align-top">
      <TableCell className="pt-3 text-right text-muted-foreground tabular-nums">{rank}</TableCell>

      <TableCell className="pt-2.5">
        <RiskBadge level={pr.riskLevel} score={pr.score} />
      </TableCell>

      <TableCell className="min-w-64 whitespace-normal">
        <div className="flex flex-col gap-1">
          <a
            href={pr.htmlUrl}
            target="_blank"
            rel="noreferrer"
            className="group/link inline-flex items-baseline gap-1 font-medium hover:underline"
          >
            <span>{pr.title}</span>
            <ExternalLink className="size-3 shrink-0 self-center text-muted-foreground opacity-0 group-hover/link:opacity-100" aria-hidden />
            <span className="sr-only">(opens pull request #{pr.number} on GitHub in a new tab)</span>
          </a>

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

          {/* The "Why" column is hidden on narrow screens, so show the biggest reason here instead. */}
          {shown[0] && <p className="text-xs md:hidden">{shown[0].reason}</p>}
        </div>
      </TableCell>

      <TableCell className="hidden max-w-sm min-w-56 whitespace-normal md:table-cell">
        {shown.length === 0 ? (
          <span className="text-xs text-muted-foreground">Nothing flagged</span>
        ) : (
          <ul className="flex flex-col gap-1 text-xs">
            {shown.map((signal) => (
              <li key={signal.signal} className="flex gap-1.5">
                <span className="shrink-0 font-medium text-muted-foreground tabular-nums">+{signal.points}</span>
                <span>{signal.reason}</span>
              </li>
            ))}
            {hidden > 0 && <li className="text-muted-foreground">and {plural(hidden, 'more reason')}</li>}
          </ul>
        )}
      </TableCell>

      <TableCell className="hidden pt-3 text-right text-xs sm:table-cell">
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

      <TableCell className="hidden pt-3 text-right text-xs text-muted-foreground lg:table-cell">
        {updated && <span title={formatDateTime(pr.updatedAt)}>{updated}</span>}
      </TableCell>
    </TableRow>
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
