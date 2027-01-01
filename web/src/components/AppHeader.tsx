import { LogOut, Radar, SlidersHorizontal } from 'lucide-react'
import { Link, NavLink } from 'react-router'
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import type { CurrentUser } from '@/lib/api'
import { initials } from '@/lib/format'
import { useLogout } from '@/lib/queries'

export function AppHeader({ user }: { user: CurrentUser }) {
  const logout = useLogout()
  const displayName = user.name ?? user.login

  return (
    <header className="border-b bg-background">
      <div className="mx-auto flex h-14 max-w-6xl items-center justify-between gap-4 px-4 sm:px-6">
        <Link to="/repos" className="flex items-center gap-2 font-semibold">
          <Radar className="size-5 text-primary" aria-hidden />
          PR Radar
        </Link>

        <div className="flex items-center gap-3">
          <Button asChild variant="ghost" size="sm">
            <NavLink to="/settings" className="aria-[current=page]:bg-muted">
              <SlidersHorizontal aria-hidden />
              <span className="hidden sm:inline">Scoring settings</span>
              <span className="sr-only sm:hidden">Scoring settings</span>
            </NavLink>
          </Button>
          <div className="flex items-center gap-2">
            <Avatar className="size-7">
              {user.avatarUrl && <AvatarImage src={user.avatarUrl} alt="" />}
              <AvatarFallback className="text-xs">{initials(displayName)}</AvatarFallback>
            </Avatar>
            <span className="hidden text-sm sm:inline">{displayName}</span>
            {user.isGuest && <Badge variant="secondary">Demo</Badge>}
          </div>
          <Button
            variant="ghost"
            size="sm"
            onClick={() => logout.mutate()}
            disabled={logout.isPending}
            title={logout.isError ? 'Sign-out failed. Try again.' : undefined}
          >
            <LogOut aria-hidden />
            {logout.isPending ? 'Signing out…' : 'Sign out'}
          </Button>
        </div>
      </div>
    </header>
  )
}
