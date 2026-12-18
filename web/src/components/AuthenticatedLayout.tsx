import { CircleAlert, Loader2 } from 'lucide-react'
import { Suspense } from 'react'
import { Navigate, Outlet, useLocation } from 'react-router'
import { AppHeader } from '@/components/AppHeader'
import { FullPageStatus } from '@/components/FullPageStatus'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { useCurrentUser } from '@/lib/queries'

/** Wraps every signed-in page: checks the session, then shows the header and the page. */
export function AuthenticatedLayout() {
  const currentUser = useCurrentUser()
  const location = useLocation()

  if (currentUser.isPending) {
    return (
      <FullPageStatus>
        <p className="flex items-center gap-2 text-muted-foreground">
          <Loader2 className="size-4 animate-spin" aria-hidden /> Checking your sign-in…
        </p>
      </FullPageStatus>
    )
  }

  if (currentUser.isError) {
    return (
      <FullPageStatus>
        <Alert variant="destructive" className="max-w-md">
          <CircleAlert aria-hidden />
          <AlertTitle>Can't reach PR Radar</AlertTitle>
          <AlertDescription className="flex flex-col items-start gap-3">
            <span>{currentUser.error.message}</span>
            <Button variant="outline" size="sm" onClick={() => void currentUser.refetch()}>
              Try again
            </Button>
          </AlertDescription>
        </Alert>
      </FullPageStatus>
    )
  }

  if (currentUser.data === null) {
    // Remember where they were going so sign-in can bring them back.
    return <Navigate to="/" replace state={{ from: location.pathname + location.search }} />
  }

  return (
    <div className="min-h-svh bg-muted/40">
      <AppHeader user={currentUser.data} />
      <main className="mx-auto max-w-6xl p-4 sm:p-6">
        <Suspense
          fallback={
            <p className="flex items-center justify-center gap-2 py-12 text-muted-foreground" aria-live="polite">
              <Loader2 className="size-4 animate-spin" aria-hidden /> Loading…
            </p>
          }
        >
          <Outlet />
        </Suspense>
      </main>
    </div>
  )
}
