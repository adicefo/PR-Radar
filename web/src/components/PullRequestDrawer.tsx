import {
  CircleAlert,
  ExternalLink,
  GitBranch,
  GitMerge,
  GitPullRequestClosed,
} from 'lucide-react'
import { useState } from 'react'
import { CheckList } from '@/components/drawer/CheckList'
import { FileList } from '@/components/drawer/FileList'
import { ReviewList } from '@/components/drawer/ReviewList'
import { ScoreBreakdown } from '@/components/drawer/ScoreBreakdown'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Separator } from '@/components/ui/separator'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { isApiError, type PullRequestDetail } from '@/lib/api'
import { formatDateTime, formatRelative, initials } from '@/lib/format'
import { usePullRequest } from '@/lib/queries'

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
