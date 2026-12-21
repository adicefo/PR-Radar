import { CircleAlert, RefreshCw } from 'lucide-react'
import { isRouteErrorResponse, Link, useRouteError } from 'react-router'
import { FullPageStatus } from '@/components/FullPageStatus'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'

// What browsers say when a lazily loaded chunk is gone, usually because a new release replaced it.
const STALE_CHUNK_MESSAGES = [
  'Failed to fetch dynamically imported module', // Chrome
  'error loading dynamically imported module', // Firefox
  'Importing a module script failed', // Safari
]

function describe(error: unknown): { title: string; message: string } {
  if (error instanceof Error && STALE_CHUNK_MESSAGES.some((text) => error.message.includes(text))) {
    return {
      title: 'PR Radar was updated',
      message: 'Part of this page belongs to an older version. Reload to get the latest one.',
    }
  }
  if (isRouteErrorResponse(error)) {
    return { title: 'Something went wrong', message: `${error.status} ${error.statusText}`.trim() }
  }
  return {
    title: 'Something went wrong',
    message: error instanceof Error ? error.message : 'This page stopped working because of an unexpected error.',
  }
}

/**
 * Shown when rendering a route throws, instead of a blank page. `fullPage` is for errors outside the signed-in
 * layout; inside it the header stays, so the user can still navigate away.
 */
export function RouteErrorPage({ fullPage = false }: { fullPage?: boolean }) {
  const { title, message } = describe(useRouteError())

  const alert = (
    <Alert variant="destructive" className="max-w-md">
      <CircleAlert aria-hidden />
      <AlertTitle>{title}</AlertTitle>
      <AlertDescription className="flex flex-col items-start gap-3">
        <span>{message}</span>
        <div className="flex gap-2">
          <Button variant="outline" size="sm" onClick={() => window.location.reload()}>
            <RefreshCw aria-hidden />
            Reload page
          </Button>
          <Button asChild variant="ghost" size="sm">
            <Link to="/repos">Go to repositories</Link>
          </Button>
        </div>
      </AlertDescription>
    </Alert>
  )

  return (
    <>
      <title>Error · PR Radar</title>
      {fullPage ? (
        <FullPageStatus>{alert}</FullPageStatus>
      ) : (
        <div className="flex justify-center py-12">
          {alert}
        </div>
      )}
    </>
  )
}
