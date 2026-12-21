import { CloudOff, RefreshCw } from 'lucide-react'
import { FullPageStatus } from '@/components/FullPageStatus'
import { Button } from '@/components/ui/button'

/** Replaces the whole page when the server or its database is down. Deliberately shows no technical details. */
export function ServiceUnavailable({ retrying, onRetry }: { retrying: boolean; onRetry: () => void }) {
  return (
    <FullPageStatus>
      <title>Unavailable · PR Radar</title>
      <div className="flex max-w-sm flex-col items-center gap-3 text-center">
        <CloudOff className="size-10 text-muted-foreground" aria-hidden />
        <h1 className="text-xl font-semibold tracking-tight">PR Radar is temporarily unavailable</h1>
        <p className="text-sm text-muted-foreground">
          We can't load your data right now. Please try again in a few minutes.
        </p>
        <Button variant="outline" onClick={onRetry} disabled={retrying}>
          <RefreshCw className={retrying ? 'animate-spin' : undefined} aria-hidden />
          {retrying ? 'Retrying…' : 'Try again'}
        </Button>
      </div>
    </FullPageStatus>
  )
}
