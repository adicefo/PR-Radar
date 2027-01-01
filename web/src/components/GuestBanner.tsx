import { LogIn, Sparkles } from 'lucide-react'
import { loginUrl } from '@/lib/api'

/** Tells a guest the data is made up, and offers GitHub sign-in to see their own repositories. */
export function GuestBanner() {
  return (
    <div className="border-b bg-primary/5 text-sm" role="status">
      <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-x-4 gap-y-1 px-4 py-2 sm:px-6">
        <p className="flex items-center gap-2">
          <Sparkles className="size-4 shrink-0 text-primary" aria-hidden />
          <span>
            <span className="font-medium">Demo:</span> every repository and pull request here is made up. Your
            guest session and settings are deleted when you sign out.
          </span>
        </p>
        {/* A real navigation, not fetch: the API redirects the browser to GitHub. */}
        <a
          href={loginUrl('/repos')}
          className="flex items-center gap-1 font-medium text-primary underline-offset-4 hover:underline"
        >
          <LogIn className="size-4" aria-hidden />
          Use your own repositories
        </a>
      </div>
    </div>
  )
}
