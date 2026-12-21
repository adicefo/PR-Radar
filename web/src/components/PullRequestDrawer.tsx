import {
  CircleAlert,
  CircleCheck,
  CircleMinus,
  CircleSlash,
  CircleX,
  Clock,
  ExternalLink,
  FileWarning,
  GitBranch,
  GitMerge,
  GitPullRequestClosed,
  type LucideIcon,
  MessageSquare,
  MessageSquareWarning,
  SlidersHorizontal,
} from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { RiskBadge } from '@/components/RiskBadge'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Separator } from '@/components/ui/separator'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import {
  isApiError,
  type CheckOutcome,
  type PullRequestCheck,
  type PullRequestDetail,
  type PullRequestFile,
  type ReviewState,
  type SignalScore,
} from '@/lib/api'
import { formatDateTime, formatRelative, initials, plural } from '@/lib/format'
import { usePullRequest } from '@/lib/queries'
import { SIGNAL_LABELS } from '@/lib/signals'
import { cn } from '@/lib/utils'

const FILES_SHOWN = 25

interface StatusStyle {
  icon: LucideIcon
  label: string
  className: string
}

const REVIEW_STYLES: Record<ReviewState, StatusStyle> = {
  Approved: { icon: CircleCheck, label: 'Approved', className: 'text-green-600 dark:text-green-400' },
  ChangesRequested: { icon: CircleX, label: 'Changes requested', className: 'text-red-600 dark:text-red-400' },
  Commented: { icon: MessageSquare, label: 'Commented', className: 'text-muted-foreground' },
  Dismissed: { icon: CircleSlash, label: 'Dismissed', className: 'text-muted-foreground' },
}

const CHECK_STYLES: Record<CheckOutcome, StatusStyle> = {
  Failed: { icon: CircleX, label: 'Failed', className: 'text-red-600 dark:text-red-400' },
  Pending: { icon: Clock, label: 'Running', className: 'text-amber-600 dark:text-amber-400' },
  Passed: { icon: CircleCheck, label: 'Passed', className: 'text-green-600 dark:text-green-400' },
  Skipped: { icon: CircleMinus, label: 'Skipped', className: 'text-muted-foreground' },
}

// Problems first.
const CHECK_ORDER: CheckOutcome[] = ['Failed', 'Pending', 'Passed', 'Skipped']

/**
 * Side panel with one pull request's score breakdown, files, reviews and checks. Open while id is set; closing calls
 * onClose, and the page clears the id.
 */
export function PullRequestDrawer({ id, onClose }: { id: number | null; onClose: () => void }) {
  // Keep showing the last pull request while the panel slides out, instead of blanking it mid-animation.
  const [shownId, setShownId] = useState(id)
  if (id !== null && id !== shownId) setShownId(id)

  return (
    <Sheet open={id !== null} onOpenChange={(open) => !open && onClose()}>
      <SheetContent className="w-full gap-0 data-[side=right]:sm:max-w-xl">
        {shownId !== null && <DrawerBody id={shownId} />}
      </SheetContent>
    </Sheet>
  )
}

function DrawerBody({ id }: { id: number }) {
  const pull = usePullRequest(id)

  if (pull.isPending) return <DrawerSkeleton />

  if (pull.isError) {
    const notFound = isApiError(pull.error, 404)
    return (
      <>
        <SheetHeader className="pr-12">
          <SheetTitle>{notFound ? 'Pull request not available' : "Couldn't load this pull request"}</SheetTitle>
          <SheetDescription className="sr-only">Pull request details</SheetDescription>
        </SheetHeader>
        <div className="px-4">
          <Alert variant={notFound ? 'default' : 'destructive'}>
            <CircleAlert aria-hidden />
            <AlertTitle>{notFound ? 'Nothing to show' : 'Something went wrong'}</AlertTitle>
            <AlertDescription className="flex flex-col items-start gap-3">
              <span>
                {notFound
                  ? "It doesn't exist, or it belongs to a repository you no longer track or can't access."
                  : pull.error.message}
              </span>
              {!notFound && (
                <Button variant="outline" size="sm" onClick={() => void pull.refetch()} disabled={pull.isFetching}>
                  {pull.isFetching ? 'Retrying…' : 'Try again'}
                </Button>
              )}
            </AlertDescription>
          </Alert>
        </div>
      </>
    )
  }

  return <PullRequestDetails pr={pull.data} />
}

function PullRequestDetails({ pr }: { pr: PullRequestDetail }) {
  const opened = formatRelative(pr.createdAt)
  const updated = formatRelative(pr.updatedAt)

  return (
    <>
      <SheetHeader className="gap-2 border-b pr-12">
        <p className="text-xs text-muted-foreground">
          {pr.repoOwner}/{pr.repoName} <span className="tabular-nums">#{pr.number}</span>
        </p>
        <SheetTitle className="text-lg leading-snug">{pr.title}</SheetTitle>
        <SheetDescription className="flex flex-wrap items-center gap-x-1.5 text-xs">
          <span className="flex items-center gap-1">
            <Avatar className="size-4">
              {pr.authorAvatarUrl && <AvatarImage src={pr.authorAvatarUrl} alt="" />}
              <AvatarFallback className="text-[8px]">{initials(pr.author)}</AvatarFallback>
            </Avatar>
            {pr.author}
          </span>
          {opened && <span title={formatDateTime(pr.createdAt)}>opened {opened}</span>}
          {updated && <span title={formatDateTime(pr.updatedAt)}>· updated {updated}</span>}
        </SheetDescription>

        <div className="flex flex-wrap items-center gap-1.5">
          <StateBadge pr={pr} />
          {pr.isDraft && <Badge variant="outline">Draft</Badge>}
          {pr.labels.map((label) => (
            <Badge key={label} variant="secondary">
              {label}
            </Badge>
          ))}
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2">
          <p className="flex min-w-0 items-center gap-1 font-mono text-xs text-muted-foreground">
            <GitBranch className="size-3.5 shrink-0" aria-hidden />
            <span className="truncate" title={pr.headBranch}>
              {pr.headBranch}
            </span>
            <span aria-hidden>→</span>
            <span className="sr-only">into</span>
            <span className="truncate" title={pr.baseBranch}>
              {pr.baseBranch}
            </span>
          </p>
          <Button asChild variant="outline" size="sm">
            <a href={pr.htmlUrl} target="_blank" rel="noreferrer">
              Open on GitHub
              <ExternalLink aria-hidden />
              <span className="sr-only">(new tab)</span>
            </a>
          </Button>
        </div>
      </SheetHeader>

      <div className="flex flex-1 flex-col gap-6 overflow-y-auto p-4">
        {pr.state !== 'Open' && (
          <Alert>
            <CircleAlert aria-hidden />
            <AlertTitle>This pull request is {pr.state.toLowerCase()}</AlertTitle>
            <AlertDescription>
              It no longer appears in the ranked list. The score below is from its last sync.
            </AlertDescription>
          </Alert>
        )}

        <ScoreBreakdown pr={pr} />
        <Separator />
        <FileList
          files={pr.files}
          changedFiles={pr.changedFiles}
          additions={pr.additions}
          deletions={pr.deletions}
          detailsSynced={pr.detailsSyncedAt !== null}
        />
        <Separator />
        <ReviewList pr={pr} />
        <Separator />
        <CheckList checks={pr.checks} checksSynced={pr.checksSyncedAt !== null} />

        <p className="text-xs text-muted-foreground">
          Scored {formatRelative(pr.scoredAt) ?? formatDateTime(pr.scoredAt)} with your settings.{' '}
          {pr.detailsSyncedAt && <SyncedAt label="Files and reviews synced" iso={pr.detailsSyncedAt} />}
          {pr.checksSyncedAt && <SyncedAt label="Checks synced" iso={pr.checksSyncedAt} />}
        </p>
      </div>
    </>
  )
}

function SyncedAt({ label, iso }: { label: string; iso: string }) {
  return (
    <span title={formatDateTime(iso)}>
      {label} {formatRelative(iso) ?? formatDateTime(iso)}.{' '}
    </span>
  )
}

function StateBadge({ pr }: { pr: PullRequestDetail }) {
  if (pr.state === 'Merged') {
    return (
      <Badge variant="secondary">
        <GitMerge aria-hidden />
        Merged
      </Badge>
    )
  }
  if (pr.state === 'Closed') {
    return (
      <Badge variant="secondary">
        <GitPullRequestClosed aria-hidden />
        Closed
      </Badge>
    )
  }
  return null
}

function Section({ title, aside, children }: { title: string; aside?: ReactNode; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-3">
      <div className="flex items-baseline justify-between gap-2">
        <h3 className="text-sm font-medium">{title}</h3>
        {aside && <div className="text-xs text-muted-foreground">{aside}</div>}
      </div>
      {children}
    </section>
  )
}

// ---------- Score ----------

function sortSignals(signals: SignalScore[]): SignalScore[] {
  return [...signals].sort((a, b) => b.points - a.points || b.maxPoints - a.maxPoints)
}

function ScoreBreakdown({ pr }: { pr: PullRequestDetail }) {
  return (
    <Section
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
    </Section>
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

// ---------- Files ----------

function sortFiles(files: PullRequestFile[]): PullRequestFile[] {
  return [...files].sort((a, b) => Number(b.isRisky) - Number(a.isRisky) || a.path.localeCompare(b.path))
}

function FileList({
  files,
  changedFiles,
  additions,
  deletions,
  detailsSynced,
}: {
  files: PullRequestFile[]
  changedFiles: number
  additions: number
  deletions: number
  detailsSynced: boolean
}) {
  // Whether the long list is expanded is view state only.
  const [showAll, setShowAll] = useState(false)
  const risky = files.filter((file) => file.isRisky).length
  const sorted = sortFiles(files)
  const visible = showAll ? sorted : sorted.slice(0, FILES_SHOWN)

  return (
    <Section
      title={`Files (${changedFiles.toLocaleString()})`}
      aside={
        <span className="tabular-nums">
          <span className="text-green-700 dark:text-green-400">+{additions.toLocaleString()}</span>{' '}
          <span className="text-red-700 dark:text-red-400">−{deletions.toLocaleString()}</span>
          <span className="sr-only">
            {' '}
            ({plural(additions, 'line')} added, {plural(deletions, 'line')} removed)
          </span>
        </span>
      }
    >
      {risky > 0 && (
        <p className="flex items-center gap-1.5 text-xs">
          <FileWarning className="size-3.5 text-amber-600 dark:text-amber-400" aria-hidden />
          {plural(risky, 'file')} matched a risky-file pattern, listed first.
        </p>
      )}

      {files.length === 0 ? (
        <p className="text-xs text-muted-foreground">
          {!detailsSynced || changedFiles > 0
            ? "The file list hasn't been fetched yet. It arrives with the next sync."
            : 'No files changed.'}
        </p>
      ) : (
        <ul className="flex flex-col divide-y rounded-md border text-xs">
          {visible.map((file) => (
            <li key={file.path} className="flex items-start gap-2 px-2.5 py-1.5">
              {file.isRisky ? (
                <FileWarning className="mt-px size-3.5 shrink-0 text-amber-600 dark:text-amber-400" aria-hidden />
              ) : (
                <span className="size-3.5 shrink-0" aria-hidden />
              )}
              <span
                className="min-w-0 flex-1 font-mono break-all"
                title={file.previousPath ? `${file.previousPath} → ${file.path}` : file.path}
              >
                {file.path}
                {file.isRisky && <span className="sr-only"> (risky)</span>}
              </span>
              <span className="shrink-0 text-muted-foreground">{file.status}</span>
              <span className="w-20 shrink-0 text-right tabular-nums">
                <span className="text-green-700 dark:text-green-400">+{file.additions}</span>{' '}
                <span className="text-red-700 dark:text-red-400">−{file.deletions}</span>
              </span>
            </li>
          ))}
        </ul>
      )}

      {files.length > FILES_SHOWN && (
        <Button
          variant="ghost"
          size="sm"
          className="w-fit"
          onClick={() => setShowAll(!showAll)}
          aria-expanded={showAll}
        >
          {showAll ? 'Show fewer files' : `Show all ${files.length.toLocaleString()} files`}
        </Button>
      )}
      {changedFiles > files.length && files.length > 0 && (
        <p className="text-xs text-muted-foreground">
          {files.length.toLocaleString()} of {changedFiles.toLocaleString()} changed files were fetched.
        </p>
      )}
    </Section>
  )
}

// ---------- Reviews ----------

function ReviewList({ pr }: { pr: PullRequestDetail }) {
  return (
    <Section title="Reviews">
      {pr.unresolvedThreads !== null && pr.unresolvedThreads > 0 && (
        <p className="flex items-center gap-1.5 text-xs font-medium text-amber-800 dark:text-amber-300">
          <MessageSquareWarning className="size-3.5 shrink-0" aria-hidden />
          {plural(pr.unresolvedThreads, 'unresolved comment')}
        </p>
      )}
      {pr.requestedReviewers.length > 0 && (
        <p className="text-xs">
          <span className="text-muted-foreground">Waiting on </span>
          {pr.requestedReviewers.join(', ')}
        </p>
      )}

      {pr.reviews.length === 0 ? (
        <p className="text-xs text-muted-foreground">
          {pr.detailsSyncedAt === null ? "Reviews haven't been fetched yet." : 'No reviews yet.'}
        </p>
      ) : (
        <ol className="flex flex-col gap-2 text-xs">
          {pr.reviews.map((review, index) => (
            <li key={`${review.reviewer}-${review.submittedAt}-${index}`} className="flex items-center gap-2">
              <StatusLabel style={REVIEW_STYLES[review.state]} />
              <span className="font-medium">{review.reviewer}</span>
              <span className="ml-auto text-muted-foreground" title={formatDateTime(review.submittedAt)}>
                {formatRelative(review.submittedAt)}
              </span>
            </li>
          ))}
        </ol>
      )}
    </Section>
  )
}

// ---------- Checks ----------

function sortChecks(checks: PullRequestCheck[]): PullRequestCheck[] {
  return [...checks].sort(
    (a, b) => CHECK_ORDER.indexOf(a.outcome) - CHECK_ORDER.indexOf(b.outcome) || a.name.localeCompare(b.name),
  )
}

function CheckList({ checks, checksSynced }: { checks: PullRequestCheck[]; checksSynced: boolean }) {
  const failed = checks.filter((check) => check.outcome === 'Failed').length

  return (
    <Section
      title="Checks"
      aside={checks.length > 0 && (failed > 0 ? `${failed} of ${checks.length} failed` : plural(checks.length, 'check'))}
    >
      {checks.length === 0 ? (
        <p className="text-xs text-muted-foreground">
          {checksSynced ? 'No checks reported for the latest commit.' : "Checks haven't been fetched yet."}
        </p>
      ) : (
        <ul className="flex flex-col gap-2 text-xs">
          {sortChecks(checks).map((check, index) => (
            <li key={`${check.name}-${index}`} className="flex flex-wrap items-center gap-x-2 gap-y-0.5">
              <StatusLabel style={CHECK_STYLES[check.outcome]} />
              {check.detailsUrl ? (
                <a
                  href={check.detailsUrl}
                  target="_blank"
                  rel="noreferrer"
                  className="min-w-0 truncate font-medium underline-offset-2 hover:underline"
                >
                  {check.name}
                  <span className="sr-only"> (details open in a new tab)</span>
                </a>
              ) : (
                <span className="min-w-0 truncate font-medium">{check.name}</span>
              )}
              {check.completedAt && (
                <span className="ml-auto shrink-0 text-muted-foreground" title={formatDateTime(check.completedAt)}>
                  {formatRelative(check.completedAt)}
                </span>
              )}
              {/* On its own line, under the check's name. "Failed" alone would repeat the label. */}
              {check.failureReason && check.failureReason !== 'Failed' && (
                <p className="basis-full pl-38 break-words text-muted-foreground">{check.failureReason}</p>
              )}
            </li>
          ))}
        </ul>
      )}
    </Section>
  )
}

/** An icon and its word together, so the colour is never the only cue. */
function StatusLabel({ style }: { style: StatusStyle }) {
  const Icon = style.icon
  return (
    <span className={cn('flex w-36 shrink-0 items-center gap-1.5', style.className)}>
      <Icon className="size-3.5 shrink-0" aria-hidden />
      <span className="text-foreground">{style.label}</span>
    </span>
  )
}

// ---------- Loading ----------

function DrawerSkeleton() {
  return (
    <>
      <SheetHeader className="gap-2 border-b pr-12" aria-busy="true">
        <SheetTitle className="sr-only">Loading pull request</SheetTitle>
        <SheetDescription className="sr-only">Score breakdown, files, reviews and checks</SheetDescription>
        <Skeleton className="h-3 w-32" />
        <Skeleton className="h-6 w-4/5" />
        <Skeleton className="h-3 w-1/2" />
        <Skeleton className="h-7 w-28 self-end" />
      </SheetHeader>
      <div className="flex flex-col gap-5 p-4" aria-hidden>
        <Skeleton className="h-7 w-24" />
        {Array.from({ length: 6 }, (_, index) => (
          <div key={index} className="flex flex-col gap-1.5">
            <Skeleton className="h-3 w-1/3" />
            <Skeleton className="h-1.5 w-full" />
            <Skeleton className="h-3 w-2/3" />
          </div>
        ))}
      </div>
    </>
  )
}
