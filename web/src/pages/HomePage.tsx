import { useQuery } from '@tanstack/react-query'
import { CircleAlert, CircleCheck, Loader2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { getHealth } from '@/lib/api'

export function HomePage() {
  const health = useQuery({ queryKey: ['health'], queryFn: getHealth })

  return (
    <main className="mx-auto flex min-h-svh max-w-xl flex-col items-center justify-center gap-6 p-6 text-center">
      <h1 className="text-3xl font-semibold tracking-tight">PR Radar</h1>

      {health.isPending && (
        <p className="flex items-center gap-2 text-muted-foreground">
          <Loader2 className="size-4 animate-spin" aria-hidden /> Checking API…
        </p>
      )}

      {health.isError && (
        <p className="flex items-center gap-2 text-red-600">
          <CircleAlert className="size-4" aria-hidden /> API unreachable: {health.error.message}
        </p>
      )}

      {health.isSuccess && (
        <div className="flex flex-col items-center gap-1">
          <p
            className={`flex items-center gap-2 ${health.data.status === 'Healthy' ? 'text-green-600' : 'text-amber-600'}`}
          >
            {health.data.status === 'Healthy' ? (
              <CircleCheck className="size-4" aria-hidden />
            ) : (
              <CircleAlert className="size-4" aria-hidden />
            )}
            API {health.data.status.toLowerCase()}
          </p>
          <ul className="text-sm text-muted-foreground">
            {Object.entries(health.data.checks).map(([name, status]) => (
              <li key={name}>
                {name}: {status}
              </li>
            ))}
          </ul>
        </div>
      )}

      <Button variant="outline" onClick={() => void health.refetch()} disabled={health.isFetching}>
        Check again
      </Button>
    </main>
  )
}
