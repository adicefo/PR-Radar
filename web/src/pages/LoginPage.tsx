import { CircleAlert, Loader2, LogIn, Radar } from 'lucide-react'
import { Navigate, useLocation, useSearchParams } from 'react-router'
import { FullPageStatus } from '@/components/FullPageStatus'
import { ServiceUnavailable } from '@/components/ServiceUnavailable'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { loginUrl } from '@/lib/api'
import { useCurrentUser, useHealth } from '@/lib/queries'

const DEFAULT_DESTINATION = '/repos'

/** Where to go after sign-in: the page the user was sent away from, or the repo list. */
function readDestination(state: unknown): string {
  if (typeof state === 'object' && state !== null && 'from' in state) {
    const from = state.from
    if (typeof from === 'string' && from.startsWith('/') && !from.startsWith('//')) return from
  }
  return DEFAULT_DESTINATION
}

export function LoginPage() {
  const currentUser = useCurrentUser()
  // Signed-out visitors get a 401 even when the database is down, so check it before offering sign-in.
  const health = useHealth()
  const location = useLocation()
  const [searchParams] = useSearchParams()
  const destination = readDestination(location.state)

  if (currentUser.data) return <Navigate to={destination} replace />

  if (currentUser.isPending || health.isPending) {
    return (
      <FullPageStatus>
        <Loader2 className="size-5 animate-spin text-muted-foreground" aria-label="Loading" />
      </FullPageStatus>
    )
  }

  if (currentUser.isError || health.isError || health.data.status === 'Unhealthy') {
    return (
      <ServiceUnavailable
        retrying={currentUser.isFetching || health.isFetching}
        onRetry={() => void Promise.all([currentUser.refetch(), health.refetch()])}
      />
    )
  }

  return (
    <FullPageStatus>
      <title>Sign in · PR Radar</title>
      <Card className="w-full max-w-sm">
        <CardHeader className="justify-items-center text-center">
          <div className="mb-2 flex size-12 items-center justify-center rounded-full bg-primary/10">
            <Radar className="size-6 text-primary" aria-hidden />
          </div>
          <CardTitle className="text-2xl">PR Radar</CardTitle>
          <CardDescription>
            See which pull requests need attention first, and which ones are risky to merge.
          </CardDescription>
        </CardHeader>

        <CardContent className="flex flex-col gap-4">
          {searchParams.has('loginError') && (
            <Alert variant="destructive">
              <CircleAlert aria-hidden />
              <AlertTitle>Sign-in didn't finish</AlertTitle>
              <AlertDescription>GitHub sign-in was cancelled or failed. Try again.</AlertDescription>
            </Alert>
          )}

          {/* A real navigation, not fetch: the API redirects the browser to GitHub. */}
          <Button asChild size="lg" className="w-full">
            <a href={loginUrl(destination)}>
              <LogIn aria-hidden />
              Sign in with GitHub
            </a>
          </Button>
        </CardContent>

        <CardFooter>
          <p className="w-full text-center text-xs text-muted-foreground">
            PR Radar reads repository and pull request details. It never stores your code.
          </p>
        </CardFooter>
      </Card>
    </FullPageStatus>
  )
}
