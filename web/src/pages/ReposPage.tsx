import { CircleAlert, FolderGit2, Search, SearchX } from 'lucide-react'
import { useMemo, useState } from 'react'
import { EmptyState } from '@/components/EmptyState'
import { RepoCard, RepoCardSkeleton } from '@/components/RepoCard'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { isApiError, type Repo, type TrackedRepo } from '@/lib/api'
import { plural } from '@/lib/format'
import { useRepos, useTrackedRepos } from '@/lib/queries'

const SKELETON_COUNT = 6

function matches(repo: Repo, term: string): boolean {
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

  // GitHub names are case-insensitive, so match tracked repos to GitHub repos by lower-cased full name.
  const trackedByName = useMemo(
    () => new Map<string, TrackedRepo>((trackedRepos.data ?? []).map((repo) => [repo.fullName.toLowerCase(), repo])),
    [trackedRepos.data],
  )

  const visibleRepos = useMemo(
    () => (repos.data ?? []).filter((repo) => term === '' || matches(repo, term)),
    [repos.data, term],
  )

  return (
    <div className="flex flex-col gap-6">
      <title>Repositories · PR Radar</title>
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Your repositories</h1>
          <p className="text-sm text-muted-foreground">
            {repos.isSuccess
              ? `${plural(repos.data.length, 'repository', 'repositories')}, most recently updated first`
              : 'Pick a repository to see its pull requests ranked by risk.'}
          </p>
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
            disabled={!repos.isSuccess || repos.data.length === 0}
          />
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

      {repos.isSuccess && repos.data.length === 0 && (
        <EmptyState
          icon={<FolderGit2 className="size-6 text-muted-foreground" aria-hidden />}
          title="No repositories yet"
          description="Repositories you own or can access on GitHub will appear here."
        />
      )}

      {repos.isSuccess && repos.data.length > 0 && visibleRepos.length === 0 && (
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
            <li key={repo.id}>
              <RepoCard repo={repo} tracked={trackedByName.get(repo.fullName.toLowerCase())} />
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
