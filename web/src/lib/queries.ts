import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import {
  getCurrentUser,
  getDefaultSettings,
  getGuestDemoStatus,
  getHealth,
  getPullRequest,
  getRepoPullRequests,
  getRepos,
  getSettings,
  getTrackedRepos,
  logout,
  saveSettings,
  startGuestDemo,
  syncRepo,
} from '@/lib/api'

// Separate roots on purpose: invalidating tracked repos or pull requests after a sync
// must not refetch the repo picker list, which calls GitHub.
export const queryKeys = {
  currentUser: ['auth', 'me'] as const,
  guestDemo: ['auth', 'demo'] as const,
  health: ['health'] as const,
  repos: ['repos'] as const,
  trackedRepos: ['tracked-repos'] as const,
  // GitHub owner and repo names are case-insensitive, so the key is too.
  allRepoPullRequests: ['repo-pulls'] as const,
  repoPullRequests: (owner: string, name: string) =>
    ['repo-pulls', owner.toLowerCase(), name.toLowerCase()] as const,
  allPullRequests: ['pull'] as const,
  pullRequest: (id: number) => ['pull', id] as const,
  settings: ['settings'] as const,
  defaultSettings: ['settings-defaults'] as const,
}

/** The signed-in user: data is null when signed out. This is the app's only auth state. */
export function useCurrentUser() {
  return useQuery({
    queryKey: queryKeys.currentUser,
    queryFn: getCurrentUser,
    staleTime: 5 * 60_000,
  })
}

/** Whether the guest demo is on. It changes only with a deploy, so it is fetched once. */
export function useGuestDemoStatus() {
  return useQuery({
    queryKey: queryKeys.guestDemo,
    queryFn: getGuestDemoStatus,
    staleTime: Infinity,
  })
}

/** Signs in as a guest, then refetches the current user, which takes the visitor into the app. */
export function useStartGuestDemo() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: startGuestDemo,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: queryKeys.currentUser }),
  })
}

/** Whether the API and its database answer. Always checked fresh. */
export function useHealth() {
  return useQuery({
    queryKey: queryKeys.health,
    queryFn: getHealth,
    staleTime: 0,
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
        // An open drawer shows files, reviews and checks the sync may have changed.
        queryClient.invalidateQueries({ queryKey: queryKeys.allPullRequests }),
      ]),
  })
}

/** One pull request with its full score breakdown, for the drawer. Disabled while no pull request is selected. */
export function usePullRequest(id: number | null) {
  return useQuery({
    queryKey: queryKeys.pullRequest(id ?? 0),
    queryFn: () => getPullRequest(id ?? 0),
    enabled: id !== null,
  })
}

/** The user's scoring settings (the defaults until they save). */
export function useSettings() {
  return useQuery({
    queryKey: queryKeys.settings,
    queryFn: getSettings,
  })
}

/** The settings every user starts with. They only change with a new release, so they are fetched once. */
export function useDefaultSettings() {
  return useQuery({
    queryKey: queryKeys.defaultSettings,
    queryFn: getDefaultSettings,
    staleTime: Infinity,
  })
}

/** Saves scoring settings. Scores are computed when read, so every cached score is refetched afterwards. */
export function useSaveSettings() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: saveSettings,
    onSuccess: (saved) => {
      queryClient.setQueryData(queryKeys.settings, saved)
      return Promise.all([
        queryClient.invalidateQueries({ queryKey: queryKeys.allRepoPullRequests }),
        queryClient.invalidateQueries({ queryKey: queryKeys.allPullRequests }),
      ])
    },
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
