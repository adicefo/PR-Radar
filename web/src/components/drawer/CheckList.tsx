import { CircleCheck, CircleMinus, CircleX, Clock } from 'lucide-react'
import { DrawerSection } from '@/components/drawer/DrawerSection'
import { StatusLabel, type StatusStyle } from '@/components/drawer/StatusLabel'
import type { CheckOutcome, PullRequestCheck } from '@/lib/api'
import { formatDateTime, formatRelative, plural } from '@/lib/format'

const CHECK_STYLES: Record<CheckOutcome, StatusStyle> = {
  Failed: { icon: CircleX, label: 'Failed', className: 'text-red-600 dark:text-red-400' },
  Pending: { icon: Clock, label: 'Running', className: 'text-amber-600 dark:text-amber-400' },
  Passed: { icon: CircleCheck, label: 'Passed', className: 'text-green-600 dark:text-green-400' },
  Skipped: { icon: CircleMinus, label: 'Skipped', className: 'text-muted-foreground' },
}

// Problems first.
const CHECK_ORDER: CheckOutcome[] = ['Failed', 'Pending', 'Passed', 'Skipped']

function sortChecks(checks: PullRequestCheck[]): PullRequestCheck[] {
  return [...checks].sort(
    (a, b) => CHECK_ORDER.indexOf(a.outcome) - CHECK_ORDER.indexOf(b.outcome) || a.name.localeCompare(b.name),
  )
}

export function CheckList({ checks, checksSynced }: { checks: PullRequestCheck[]; checksSynced: boolean }) {
  const failed = checks.filter((check) => check.outcome === 'Failed').length

  return (
    <DrawerSection
      title="Checks"
      aside={checks.length > 0 && (failed > 0 ? `${failed} of ${checks.length} failed` : plural(checks.length, 'check'))}
    >
      {checks.length === 0 ? (
        <p className="text-xs text-muted-foreground">
          {checksSynced ? 'No checks reported for the latest commit.' : "Checks haven't been fetched yet."}
        </p>
      ) : (
        <ul className="flex flex-col gap-2 text-xs">
          {sortChecks(checks).map((check, index) => (
            <li key={`${check.name}-${index}`} className="flex flex-wrap items-center gap-x-2 gap-y-0.5">
              <StatusLabel style={CHECK_STYLES[check.outcome]} />
              {check.detailsUrl ? (
                <a
                  href={check.detailsUrl}
                  target="_blank"
                  rel="noreferrer"
                  className="min-w-0 truncate font-medium underline-offset-2 hover:underline"
                >
                  {check.name}
                  <span className="sr-only"> (details open in a new tab)</span>
                </a>
              ) : (
                <span className="min-w-0 truncate font-medium">{check.name}</span>
              )}
              {check.completedAt && (
                <span className="ml-auto shrink-0 text-muted-foreground" title={formatDateTime(check.completedAt)}>
                  {formatRelative(check.completedAt)}
                </span>
              )}
              {/* On its own line, under the check's name. "Failed" alone would repeat the label. */}
              {check.failureReason && check.failureReason !== 'Failed' && (
                <p className="basis-full pl-38 break-words text-muted-foreground">{check.failureReason}</p>
              )}
            </li>
          ))}
        </ul>
      )}
    </DrawerSection>
  )
}
