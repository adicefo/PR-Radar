import { QueryCache, QueryClient } from '@tanstack/react-query'
import { isApiError } from '@/lib/api'
import { queryKeys } from '@/lib/queries'

// Statuses where retrying cannot help: signed out, forbidden, not found (or not tracked), or GitHub's rate limit.
const NO_RETRY_STATUSES = new Set([401, 403, 404, 429])

export const queryClient: QueryClient = new QueryClient({
  queryCache: new QueryCache({
    onError: (error) => {
      // Any 401 means the session ended (expired cookie or revoked GitHub token).
      // Marking the user as signed out makes the protected layout send them to the login page.
      if (isApiError(error, 401)) queryClient.setQueryData(queryKeys.currentUser, null)
    },
  }),
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      retry: (failureCount, error) =>
        !(isApiError(error) && NO_RETRY_STATUSES.has(error.status)) && failureCount < 1,
    },
  },
})
