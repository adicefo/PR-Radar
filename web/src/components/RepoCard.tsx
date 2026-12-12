import { Code2, ExternalLink, Globe, Lock } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import type { Repo } from '@/lib/api'
import { formatDateTime, formatRelative } from '@/lib/format'

export function RepoCard({ repo }: { repo: Repo }) {
  const updated = formatRelative(repo.pushedAt)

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
        <Button asChild variant="ghost" size="sm">
          <a href={repo.htmlUrl} target="_blank" rel="noreferrer">
            GitHub
            <ExternalLink aria-hidden />
            <span className="sr-only">(opens {repo.fullName} in a new tab)</span>
          </a>
        </Button>
      </CardFooter>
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
