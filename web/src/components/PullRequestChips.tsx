import { CircleX, MessageSquareWarning } from 'lucide-react'
import type { ReactNode } from 'react'
import { Badge } from '@/components/ui/badge'
import type { FailedCheck, PullRequestSummary } from '@/lib/api'
import { plural } from '@/lib/format'
import { cn } from '@/lib/utils'

// Unresolved comments use the same orange as a medium risk badge. The icon and text carry the meaning.
const CHIP_STYLES = {
  ciFailed:
    'border-red-600/30 bg-red-50 text-red-800 hover:bg-red-100 dark:border-red-400/30 dark:bg-red-950 dark:text-red-200 dark:hover:bg-red-900',
  unresolved:
    'border-amber-200 bg-amber-50 text-amber-800 hover:bg-amber-100 dark:border-amber-900 dark:bg-amber-950 dark:text-amber-300 dark:hover:bg-amber-900',
} as const

/** "build", "test (3 tests failed)" or "build +2". A bare "Failed" says nothing new, so it is left out. */
function summarize(checks: FailedCheck[]): string {
  const [first, ...others] = checks
  if (others.length > 0) return `${first.name} +${others.length}`
  const reason = first.reason?.replace(/^Failed(: |$)/, '')
  return reason ? `${first.name} (${reason})` : first.name
}

/**
 * What needs attention on a pull request, whatever its score: failed CI checks and unresolved review comments. Each
 * chip opens the details, where every reason is listed. The chips stack in one left-aligned column. Renders nothing when there is nothing to report.
 */
export function PullRequestChips({
  pr,
  onOpen,
  className,
  fallback = null,
}: {
  pr: PullRequestSummary
  onOpen: () => void
  className?: string
  /** Shown instead of the chips when there are none. */
  fallback?: ReactNode
}) {
  const unresolved = pr.unresolvedThreads ?? 0

  if (pr.failedChecks.length === 0 && unresolved === 0) return fallback

  return (
    <div className={cn('flex flex-col items-start gap-1', className)}>
      {pr.failedChecks.length > 0 && (
        <Badge asChild className={CHIP_STYLES.ciFailed}>
          <button
            type="button"
            onClick={onOpen}
            aria-haspopup="dialog"
            title={pr.failedChecks.map((check) => `${check.name}: ${check.reason ?? 'Failed'}`).join('\n')}
            className="max-w-56 cursor-pointer"
          >
            <CircleX className="shrink-0" aria-hidden />
            <span className="truncate">CI failed: {summarize(pr.failedChecks)}</span>
          </button>
        </Badge>
      )}
      {unresolved > 0 && (
        <Badge asChild className={CHIP_STYLES.unresolved}>
          <button
            type="button"
            onClick={onOpen}
            aria-haspopup="dialog"
            title="Unresolved review threads and conversation comments. Resolve or hide them on GitHub to clear this."
            className="cursor-pointer"
          >
            <MessageSquareWarning aria-hidden />
            {plural(unresolved, 'unresolved comment')}
          </button>
        </Badge>
      )}
    </div>
  )
}
