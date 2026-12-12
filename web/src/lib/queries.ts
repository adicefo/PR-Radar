import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { getCurrentUser, getRepos, logout } from '@/lib/api'

export const queryKeys = {
  currentUser: ['auth', 'me'] as const,
  repos: ['repos'] as const,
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
