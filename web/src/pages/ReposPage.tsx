import { CircleAlert, FolderGit2, Search, SearchX } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router'
import { EmptyState } from '@/components/EmptyState'
import { RepoCard, RepoCardSkeleton, type RepoCardData } from '@/components/RepoCard'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { isApiError, type TrackedRepo } from '@/lib/api'
import { plural } from '@/lib/format'
import { useRepos, useTrackedRepos } from '@/lib/queries'
import { cn } from '@/lib/utils'

const SKELETON_COUNT = 6

// Which repositories to show, kept in the URL (?show=reviewing) like the pull request filters.
const SHOW_PARAM = 'show'
const SHOW_OPTIONS = [
  { value: 'all', label: 'All', includes: () => true },
  { value: 'mine', label: 'Mine', includes: (repo: RepoCardData) => repo.isMember },
  { value: 'reviewing', label: 'Reviewing', includes: (repo: RepoCardData) => repo.isReviewer },
] as const

/** A tracked repository GitHub's list no longer has, for example because the user's reviews there are old. */
function fromTracked(tracked: TrackedRepo): RepoCardData {
  return {
    owner: tracked.owner,
    name: tracked.name,
    fullName: tracked.fullName,
    description: null,
    isPrivate: tracked.isPrivate,
    language: null,
    htmlUrl: tracked.htmlUrl,
    pushedAt: null,
    isMember: !tracked.reviewerOnly,
    isReviewer: tracked.reviewerOnly,
  }
}

function matches(repo: RepoCardData, term: string): boolean {
  return (
    repo.fullName.toLowerCase().includes(term) ||
    (repo.description?.toLowerCase().includes(term) ?? false) ||
    (repo.language?.toLowerCase().includes(term) ?? false)
  )
}

export function ReposPage() {
  const repos = useRepos()
  const trackedRepos = useTrackedRepos()
  // The search box is the only client state; the repo lists themselves stay in the query cache.
  const [search, setSearch] = useState('')
  const term = search.trim().toLowerCase()
  const [searchParams, setSearchParams] = useSearchParams()
  const show = SHOW_OPTIONS.find((option) => option.value === searchParams.get(SHOW_PARAM)) ?? SHOW_OPTIONS[0]
  const setShow = (value: (typeof SHOW_OPTIONS)[number]['value']) =>
    setSearchParams(
      (params) => {
        const next = new URLSearchParams(params)
        if (value === 'all') next.delete(SHOW_PARAM)
        else next.set(SHOW_PARAM, value)
        return next
      },
      { replace: true },
    )

  // GitHub names are case-insensitive, so match tracked repos to GitHub repos by lower-cased full name.
  const trackedByName = useMemo(
    () => new Map<string, TrackedRepo>((trackedRepos.data ?? []).map((repo) => [repo.fullName.toLowerCase(), repo])),
    [trackedRepos.data],
  )

  const allRepos = useMemo<RepoCardData[]>(() => {
    if (!repos.data) return []
    const listed = new Set(repos.data.map((repo) => repo.fullName.toLowerCase()))
    const missing = (trackedRepos.data ?? []).filter((repo) => !listed.has(repo.fullName.toLowerCase()))
    return [...repos.data, ...missing.map(fromTracked)]
  }, [repos.data, trackedRepos.data])

  const shownRepos = useMemo(() => allRepos.filter((repo) => show.includes(repo)), [allRepos, show])
  const visibleRepos = useMemo(
    () => shownRepos.filter((repo) => term === '' || matches(repo, term)),
    [shownRepos, term],
  )

  return (
    <div className="flex flex-col gap-6">
      <title>Repositories · PR Radar</title>
      <div className="flex flex-col gap-3 lg:flex-row lg:items-end lg:justify-between">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Repositories</h1>
          <p className="text-sm text-muted-foreground">
            {repos.isSuccess
              ? `${plural(shownRepos.length, 'repository', 'repositories')}, most recently updated first`
              : 'Pick a repository to see its pull requests ranked by risk.'}
          </p>
        </div>
        <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
          <div role="group" aria-label="Which repositories" className="flex items-center gap-1">
            {SHOW_OPTIONS.map((option) => (
              <Button
                key={option.value}
                variant="outline"
                size="sm"
                aria-pressed={option === show}
                onClick={() => setShow(option.value)}
                disabled={!repos.isSuccess}
                className={cn(option === show && 'border-foreground/40 bg-muted')}
              >
                {option.label}
                {repos.isSuccess && (
                  <span className="text-muted-foreground tabular-nums">{allRepos.filter(option.includes).length}</span>
                )}
              </Button>
            ))}
          </div>
          <div className="relative w-full sm:w-72">
            <Search
              className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
              aria-hidden
            />
            <Input
              type="search"
              placeholder="Search repositories"
              aria-label="Search repositories"
              className="pl-8"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              disabled={!repos.isSuccess || allRepos.length === 0}
            />
          </div>
        </div>
      </div>

      {repos.isPending && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3" aria-busy="true" aria-label="Loading repositories">
          {Array.from({ length: SKELETON_COUNT }, (_, index) => (
            <RepoCardSkeleton key={index} />
          ))}
        </div>
      )}

      {repos.isError && (
        <Alert variant="destructive">
          <CircleAlert aria-hidden />
          <AlertTitle>
            {isApiError(repos.error, 429) ? 'GitHub rate limit reached' : "Couldn't load your repositories"}
          </AlertTitle>
          <AlertDescription className="flex flex-col items-start gap-3">
            <span>{repos.error.message}</span>
            <Button variant="outline" size="sm" onClick={() => void repos.refetch()} disabled={repos.isFetching}>
              {repos.isFetching ? 'Retrying…' : 'Try again'}
            </Button>
          </AlertDescription>
        </Alert>
      )}

      {trackedRepos.isError && (
        <Alert>
          <CircleAlert aria-hidden />
          <AlertTitle>Couldn't load which repositories you track</AlertTitle>
          <AlertDescription className="flex flex-col items-start gap-3">
            <span>Open a repository to see its pull requests anyway. {trackedRepos.error.message}</span>
            <Button
              variant="outline"
              size="sm"
              onClick={() => void trackedRepos.refetch()}
              disabled={trackedRepos.isFetching}
            >
              {trackedRepos.isFetching ? 'Retrying…' : 'Try again'}
            </Button>
          </AlertDescription>
        </Alert>
      )}

      {repos.isSuccess && allRepos.length === 0 && (
        <EmptyState
          icon={<FolderGit2 className="size-6 text-muted-foreground" aria-hidden />}
          title="No repositories yet"
          description="Repositories you own, can access or review in on GitHub will appear here."
        />
      )}

      {repos.isSuccess && allRepos.length > 0 && shownRepos.length === 0 && (
        <EmptyState
          icon={<FolderGit2 className="size-6 text-muted-foreground" aria-hidden />}
          title={show.value === 'reviewing' ? 'No reviews yet' : 'No repositories of your own'}
          description={
            show.value === 'reviewing'
              ? "Repositories appear here when you review someone else's pull request, or are asked to."
              : 'Repositories you own, collaborate on or reach through an organisation appear here.'
          }
          action={
            <Button variant="outline" size="sm" onClick={() => setShow('all')}>
              Show all repositories
            </Button>
          }
        />
      )}

      {repos.isSuccess && shownRepos.length > 0 && visibleRepos.length === 0 && (
        <EmptyState
          icon={<SearchX className="size-6 text-muted-foreground" aria-hidden />}
          title={`No repositories match "${search.trim()}"`}
          description="Try a different name, description or language."
          action={
            <Button variant="outline" size="sm" onClick={() => setSearch('')}>
              Clear search
            </Button>
          }
        />
      )}

      {visibleRepos.length > 0 && (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {visibleRepos.map((repo) => (
            <li key={repo.fullName}>
              <RepoCard repo={repo} tracked={trackedByName.get(repo.fullName.toLowerCase())} />
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
