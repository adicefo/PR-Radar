import {
  ArrowLeft,
  CircleAlert,
  ExternalLink,
  GitPullRequest,
  Globe,
  Lock,
  Radar,
  RefreshCw,
  SearchX,
  TriangleAlert,
} from 'lucide-react'
import { lazy, Suspense, useMemo } from 'react'
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router'
import { EmptyState } from '@/components/EmptyState'
import { PullRequestDrawer } from '@/components/PullRequestDrawer'
import { PullRequestFilterBar } from '@/components/PullRequestFilterBar'
import { PullRequestTable, PullRequestTableSkeleton } from '@/components/PullRequestTable'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { isApiError } from '@/lib/api'
import { formatDateTime, formatRelative, plural } from '@/lib/format'
import {
  applyFilters,
  NO_FILTERS,
  readFilters,
  readOpenPullRequest,
  writeFilters,
  writeOpenPullRequest,
  type PullRequestFilters,
} from '@/lib/pullRequestFilters'
import { useRepoPullRequests, useSyncRepo } from '@/lib/queries'

// The overview pulls in the charting library, so it loads in its own chunk after the list.
const RiskOverview = lazy(() => import('@/components/RiskOverview').then((module) => ({ default: module.RiskOverview })))

/** Set in history state when the drawer was opened from the list, so closing it can step back instead. */
const DRAWER_STATE = 'prRadarDrawer'

function openedFromList(state: unknown): boolean {
  return typeof state === 'object' && state !== null && DRAWER_STATE in state
}

/** Route: /repos/:owner/:name. Both params always exist when this route matches. */
export function RepoPullRequestsPage() {
  const { owner = '', name = '' } = useParams()
  return <RepoPullRequests key={`${owner}/${name}`} owner={owner} name={name} />
}

function RepoPullRequests({ owner, name }: { owner: string; name: string }) {
  const pulls = useRepoPullRequests(owner, name)
  const sync = useSyncRepo()
  const startSync = () => sync.mutate({ owner, name })

  // Filters and the open drawer are view state kept in the URL, so a filtered view or a pull request can be linked.
  const [searchParams, setSearchParams] = useSearchParams()
  const location = useLocation()
  const navigate = useNavigate()
  const filters = useMemo(() => readFilters(searchParams), [searchParams])
  const openId = readOpenPullRequest(searchParams)

  // Typing in the search box must not add a history entry per keystroke.
  const setFilters = (next: PullRequestFilters) =>
    setSearchParams((params) => writeFilters(params, next), { replace: true })
  // Opening adds a history entry, so the browser's Back button closes the drawer.
  const openPullRequest = (id: number) =>
    setSearchParams((params) => writeOpenPullRequest(params, id), { state: { [DRAWER_STATE]: true } })
  const closePullRequest = () => {
    if (openedFromList(location.state)) void navigate(-1)
    else setSearchParams((params) => writeOpenPullRequest(params, null), { replace: true })
  }

  const allPullRequests = pulls.data?.pullRequests
  const rows = useMemo(() => applyFilters(allPullRequests ?? [], filters), [allPullRequests, filters])

  const repo = pulls.data?.repo
  const notTracked = isApiError(pulls.error, 404)
  const lastSynced = formatRelative(repo?.lastSyncedAt ?? null)

  return (
    <div className="flex flex-col gap-6">
      <title>{`${repo?.fullName ?? `${owner}/${name}`} · PR Radar`}</title>
      <div className="flex flex-col gap-3">
        <Button asChild variant="ghost" size="sm" className="-ml-2 w-fit text-muted-foreground">
          <Link to="/repos">
            <ArrowLeft aria-hidden />
            Repositories
          </Link>
        </Button>

        <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
          <div className="min-w-0">
            <h1 className="flex items-center gap-2 text-2xl font-semibold tracking-tight">
              <span className="truncate">
                <span className="font-normal text-muted-foreground">{repo?.owner ?? owner}/</span>
                {repo?.name ?? name}
              </span>
              {repo && (
                <Badge variant={repo.isPrivate ? 'secondary' : 'outline'}>
                  {repo.isPrivate ? <Lock aria-hidden /> : <Globe aria-hidden />}
                  {repo.isPrivate ? 'Private' : 'Public'}
                </Badge>
              )}
            </h1>
            <p className="text-sm text-muted-foreground">
              {pulls.isSuccess ? (
                <>
                  {plural(pulls.data.pullRequests.length, 'open pull request')}, riskiest first
                  {repo?.reviewerOnly && ' · showing only pull requests you review'}
                  {repo?.lastSyncedAt && lastSynced && (
                    <>
                      {' · '}
                      <span title={formatDateTime(repo.lastSyncedAt)}>synced {lastSynced}</span>
                    </>
                  )}
                </>
              ) : (
                'Open pull requests ranked by risk score, with the reasons behind each score.'
              )}
            </p>
          </div>

          {!notTracked && (
            <div className="flex shrink-0 items-center gap-2">
              <Button variant="outline" size="sm" onClick={startSync} disabled={sync.isPending || pulls.isPending}>
                <RefreshCw className={sync.isPending ? 'animate-spin' : undefined} aria-hidden />
                {sync.isPending ? 'Syncing…' : 'Sync now'}
              </Button>
              {repo && (
                <Button asChild variant="ghost" size="sm">
                  <a href={repo.htmlUrl} target="_blank" rel="noreferrer">
                    GitHub
                    <ExternalLink aria-hidden />
                    <span className="sr-only">(opens {repo.fullName} in a new tab)</span>
                  </a>
                </Button>
              )}
            </div>
          )}
        </div>
      </div>

      <div aria-live="polite" className="empty:hidden">
        {sync.isError && (
          <Alert variant="destructive">
            <CircleAlert aria-hidden />
            <AlertTitle>{isApiError(sync.error, 429) ? 'Sync limit reached' : "Sync didn't finish"}</AlertTitle>
            <AlertDescription>
              {isApiError(sync.error, 404)
                ? "This repository doesn't exist on GitHub, or your account can't see it."
                : sync.error.message}
            </AlertDescription>
          </Alert>
        )}
      </div>

      {repo?.lastSyncError && (
        <Alert>
          <TriangleAlert className="text-amber-600" aria-hidden />
          <AlertTitle>The last background sync failed</AlertTitle>
          <AlertDescription>
            <p>{repo.lastSyncError}</p>
            <p>
              {repo.lastSyncErrorAt && (
                <span title={formatDateTime(repo.lastSyncErrorAt)}>
                  Failed {formatRelative(repo.lastSyncErrorAt) ?? formatDateTime(repo.lastSyncErrorAt)}.{' '}
                </span>
              )}
              The list below may be out of date.
            </p>
          </AlertDescription>
        </Alert>
      )}

      {pulls.isPending && (
        <Card className="py-2" aria-busy="true" aria-label="Loading pull requests">
          <PullRequestTableSkeleton />
        </Card>
      )}

      {notTracked && (
        <EmptyState
          icon={<Radar className="size-6 text-muted-foreground" aria-hidden />}
          title="Not tracked yet"
          description={
            <>
              PR Radar hasn't synced <span className="font-medium">{owner}/{name}</span> for you. Start tracking it to
              fetch its open pull requests and score them. The background sync keeps it up to date after that.
            </>
          }
          action={
            <Button size="sm" onClick={startSync} disabled={sync.isPending}>
              <RefreshCw className={sync.isPending ? 'animate-spin' : undefined} aria-hidden />
              {sync.isPending ? 'Syncing…' : 'Start tracking'}
            </Button>
          }
        />
      )}

      {pulls.isError && !notTracked && (
        <Alert variant="destructive">
          <CircleAlert aria-hidden />
          <AlertTitle>Couldn't load pull requests</AlertTitle>
          <AlertDescription className="flex flex-col items-start gap-3">
            <span>{pulls.error.message}</span>
            <Button variant="outline" size="sm" onClick={() => void pulls.refetch()} disabled={pulls.isFetching}>
              {pulls.isFetching ? 'Retrying…' : 'Try again'}
            </Button>
          </AlertDescription>
        </Alert>
      )}

      {pulls.isSuccess && pulls.data.pullRequests.length === 0 && (
        <EmptyState
          icon={<GitPullRequest className="size-6 text-muted-foreground" aria-hidden />}
          title={
            !repo?.lastSyncedAt
              ? 'Waiting for the first sync'
              : repo.reviewerOnly
                ? 'Nothing for you to review'
                : 'No open pull requests'
          }
          description={
            !repo?.lastSyncedAt
              ? 'Pull requests appear here once the first sync finishes. Sync now to fetch them straight away.'
              : repo.reviewerOnly
                ? "You aren't a member of this repository, so only open pull requests you review appear here."
                : 'Nothing needs attention in this repository right now.'
          }
        />
      )}

      {pulls.isSuccess && pulls.data.pullRequests.length > 0 && (
        <>
          <Suspense fallback={<Card className="h-64" aria-busy="true" aria-label="Loading overview" />}>
            <RiskOverview
              pullRequests={pulls.data.pullRequests}
              activeSignal={filters.signal}
              onSelectSignal={(signal) => setFilters({ ...filters, signal })}
            />
          </Suspense>

          <div className="flex flex-col gap-3">
            <PullRequestFilterBar
              pullRequests={pulls.data.pullRequests}
              filters={filters}
              shown={rows.length}
              onChange={setFilters}
            />

            {rows.length > 0 ? (
              <Card className="py-2">
                <PullRequestTable rows={rows} selectedId={openId} onOpen={openPullRequest} />
              </Card>
            ) : (
              <EmptyState
                icon={<SearchX className="size-6 text-muted-foreground" aria-hidden />}
                title="No pull requests match these filters"
                description="Try a different search, or include more risk levels."
                action={
                  <Button variant="outline" size="sm" onClick={() => setFilters(NO_FILTERS)}>
                    Clear filters
                  </Button>
                }
              />
            )}
          </div>
        </>
      )}

      <PullRequestDrawer id={openId} onClose={closePullRequest} />
    </div>
  )
}
