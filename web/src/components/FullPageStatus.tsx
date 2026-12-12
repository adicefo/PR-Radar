import type { ReactNode } from 'react'

/** Centres a status message (loading, error) on an otherwise empty page. */
export function FullPageStatus({ children }: { children: ReactNode }) {
  return (
    <main className="flex min-h-svh items-center justify-center bg-muted/40 p-6" aria-live="polite">
      {children}
    </main>
  )
}
