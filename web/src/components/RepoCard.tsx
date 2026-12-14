import { CircleAlert, CircleCheck, Code2, ExternalLink, Globe, Lock, RefreshCw } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { isApiError, type Repo } from '@/lib/api'
import { formatDateTime, formatRelative } from '@/lib/format'
import { useSyncRepo } from '@/lib/queries'

export function RepoCard({ repo }: { repo: Repo }) {
  const updated = formatRelative(repo.pushedAt)
  const sync = useSyncRepo()

  return (
    <Card className="h-full">
      <CardHeader>
        <CardTitle className="truncate" title={repo.fullName}>
          <span className="font-normal text-muted-foreground">{repo.owner}/</span>
          {repo.name}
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

      <CardFooter className="mt-auto justify-between gap-2 text-xs text-muted-foreground">
        <div className="flex min-w-0 items-center gap-3">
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
        <div className="flex shrink-0 items-center gap-1">
          <Button
            variant="outline"
            size="sm"
            onClick={() => sync.mutate({ owner: repo.owner, name: repo.name })}
            disabled={sync.isPending}
          >
            <RefreshCw className={sync.isPending ? 'animate-spin' : undefined} aria-hidden />
            {sync.isPending ? 'Syncing…' : 'Sync PRs'}
            <span className="sr-only">for {repo.fullName}</span>
          </Button>
          <Button asChild variant="ghost" size="sm">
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
            {sync.data.openPullRequests === 1
              ? '1 open pull request synced'
              : `${sync.data.openPullRequests} open pull requests synced`}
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
      <CardFooter className="mt-auto">
        <Skeleton className="h-4 w-1/3" />
      </CardFooter>
    </Card>
  )
}
