import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { getCurrentUser, getRepoPullRequests, getRepos, getTrackedRepos, logout, syncRepo } from '@/lib/api'

// Separate roots on purpose: invalidating tracked repos or pull requests after a sync
// must not refetch the repo picker list, which calls GitHub.
export const queryKeys = {
  currentUser: ['auth', 'me'] as const,
  repos: ['repos'] as const,
  trackedRepos: ['tracked-repos'] as const,
  // GitHub owner and repo names are case-insensitive, so the key is too.
  repoPullRequests: (owner: string, name: string) =>
    ['repo-pulls', owner.toLowerCase(), name.toLowerCase()] as const,
}

/** The signed-in user: data is null when signed out. This is the app's only auth state. */
export function useCurrentUser() {
  return useQuery({
    queryKey: queryKeys.currentUser,
    queryFn: getCurrentUser,
    staleTime: 5 * 60_000,
  })
}

export function useRepos() {
  return useQuery({
    queryKey: queryKeys.repos,
    queryFn: getRepos,
  })
}

/** Repositories the user tracks, with sync state. Cheap: read from PR Radar's database. */
export function useTrackedRepos() {
  return useQuery({
    queryKey: queryKeys.trackedRepos,
    queryFn: getTrackedRepos,
  })
}

/** The repository's open pull requests, ranked by score. Fails with a 404 ApiError until the repo is tracked. */
export function useRepoPullRequests(owner: string, name: string) {
  return useQuery({
    queryKey: queryKeys.repoPullRequests(owner, name),
    queryFn: () => getRepoPullRequests(owner, name),
  })
}

/** Tracks a repository and syncs its open pull requests, then refreshes what the sync changed. */
export function useSyncRepo() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ owner, name }: { owner: string; name: string }) => syncRepo(owner, name),
    onSuccess: (_result, { owner, name }) =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: queryKeys.trackedRepos }),
        queryClient.invalidateQueries({ queryKey: queryKeys.repoPullRequests(owner, name) }),
      ]),
  })
}

export function useLogout() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()

  return useMutation({
    mutationFn: logout,
    onSuccess: () => {
      // Drop every cached response so nothing from this account lingers, then mark as signed out.
      queryClient.clear()
      queryClient.setQueryData(queryKeys.currentUser, null)
      void navigate('/', { replace: true })
    },
  })
}
