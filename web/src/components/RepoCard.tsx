import { CircleAlert, CircleCheck, Code2, ExternalLink, Eye, GitPullRequest, Globe, Lock, Radar, RefreshCw } from 'lucide-react'
import { Link } from 'react-router'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { isApiError, type Repo, type TrackedRepo } from '@/lib/api'
import { formatDateTime, formatRelative, plural } from '@/lib/format'
import { pullRequestsPath } from '@/lib/paths'
import { useSyncRepo } from '@/lib/queries'

/** What a card shows. A tracked repository missing from GitHub's list has no more than this. */
export type RepoCardData = Omit<Repo, 'id' | 'defaultBranch'>

/** One repository in the picker. `tracked` is set when the user already tracks it in PR Radar. */
export function RepoCard({ repo, tracked }: { repo: RepoCardData; tracked?: TrackedRepo }) {
  const updated = formatRelative(repo.pushedAt)
  const sync = useSyncRepo()
  const startSync = () => sync.mutate({ owner: repo.owner, name: repo.name })

  return (
    <Card className="h-full">
      <CardHeader>
        <CardTitle className="truncate" title={repo.fullName}>
          <Link to={pullRequestsPath(repo)} className="hover:underline">
            <span className="font-normal text-muted-foreground">{repo.owner}/</span>
            {repo.name}
          </Link>
        </CardTitle>
        <CardAction>
          <Badge variant={repo.isPrivate ? 'secondary' : 'outline'}>
            {repo.isPrivate ? <Lock aria-hidden /> : <Globe aria-hidden />}
            {repo.isPrivate ? 'Private' : 'Public'}
          </Badge>
        </CardAction>
        <CardDescription className="line-clamp-2 min-h-10">
          {repo.description ?? <span className="italic">No description</span>}
        </CardDescription>
      </CardHeader>

      <CardFooter className="mt-auto flex-col items-stretch gap-3 text-xs text-muted-foreground">
        <div className="flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1">
          {tracked && (
            <span className="flex items-center gap-1 font-medium text-foreground">
              <Radar className="size-3.5" aria-hidden />
              Tracked · {plural(tracked.openPullRequests, 'open PR')}
            </span>
          )}
          {repo.isReviewer && (
            <Badge
              variant="secondary"
              title={repo.isMember ? 'You review pull requests here' : 'You see only the pull requests you review'}
            >
              <Eye aria-hidden />
              Reviewer
            </Badge>
          )}
          {repo.language && (
            <span className="flex items-center gap-1 truncate">
              <Code2 className="size-3.5" aria-hidden />
              {repo.language}
            </span>
          )}
          {updated && repo.pushedAt && (
            <span className="truncate" title={formatDateTime(repo.pushedAt)}>
              Updated {updated}
            </span>
          )}
        </div>

        <div className="flex items-center gap-1">
          {tracked ? (
            <>
              <Button asChild size="sm">
                <Link to={pullRequestsPath(repo)}>
                  <GitPullRequest aria-hidden />
                  View pull requests
                  <span className="sr-only">for {repo.fullName}</span>
                </Link>
              </Button>
              <Button variant="outline" size="icon-sm" onClick={startSync} disabled={sync.isPending} title="Sync now">
                <RefreshCw className={sync.isPending ? 'animate-spin' : undefined} aria-hidden />
                <span className="sr-only">{sync.isPending ? 'Syncing' : 'Sync'} {repo.fullName} now</span>
              </Button>
            </>
          ) : (
            <Button variant="outline" size="sm" onClick={startSync} disabled={sync.isPending}>
              <RefreshCw className={sync.isPending ? 'animate-spin' : undefined} aria-hidden />
              {sync.isPending ? 'Syncing…' : 'Track and sync'}
              <span className="sr-only">{repo.fullName}</span>
            </Button>
          )}
          <Button asChild variant="ghost" size="sm" className="ml-auto">
            <a href={repo.htmlUrl} target="_blank" rel="noreferrer">
              GitHub
              <ExternalLink aria-hidden />
              <span className="sr-only">(opens {repo.fullName} in a new tab)</span>
            </a>
          </Button>
        </div>
      </CardFooter>

      <div className="px-(--card-spacing) text-xs empty:hidden" aria-live="polite">
        {sync.isSuccess && (
          <p className="flex items-center gap-1.5 text-muted-foreground">
            <CircleCheck className="size-3.5" aria-hidden />
            {plural(sync.data.openPullRequests, 'open pull request')} synced
          </p>
        )}
        {sync.isError && (
          <p className="flex items-center gap-1.5 text-destructive">
            <CircleAlert className="size-3.5" aria-hidden />
            {isApiError(sync.error, 404) ? 'Repository not found or no access.' : sync.error.message}
          </p>
        )}
      </div>
    </Card>
  )
}

export function RepoCardSkeleton() {
  return (
    <Card className="h-full" aria-hidden>
      <CardHeader>
        <Skeleton className="h-5 w-2/3" />
        <Skeleton className="mt-2 h-4 w-full" />
        <Skeleton className="h-4 w-1/2" />
      </CardHeader>
      <CardFooter className="mt-auto flex-col items-stretch gap-3">
        <Skeleton className="h-4 w-1/3" />
        <Skeleton className="h-7 w-28" />
      </CardFooter>
    </Card>
  )
}
