import { CircleCheck, CircleSlash, CircleX, MessageSquare, MessageSquareWarning } from 'lucide-react'
import { DrawerSection } from '@/components/drawer/DrawerSection'
import { StatusLabel, type StatusStyle } from '@/components/drawer/StatusLabel'
import type { PullRequestDetail, ReviewState } from '@/lib/api'
import { formatDateTime, formatRelative, plural } from '@/lib/format'

const REVIEW_STYLES: Record<ReviewState, StatusStyle> = {
  Approved: { icon: CircleCheck, label: 'Approved', className: 'text-green-600 dark:text-green-400' },
  ChangesRequested: { icon: CircleX, label: 'Changes requested', className: 'text-red-600 dark:text-red-400' },
  Commented: { icon: MessageSquare, label: 'Commented', className: 'text-muted-foreground' },
  Dismissed: { icon: CircleSlash, label: 'Dismissed', className: 'text-muted-foreground' },
}

export function ReviewList({ pr }: { pr: PullRequestDetail }) {
  return (
    <DrawerSection title="Reviews">
      {pr.unresolvedThreads !== null && pr.unresolvedThreads > 0 && (
        <p className="flex items-center gap-1.5 text-xs font-medium text-amber-800 dark:text-amber-300">
          <MessageSquareWarning className="size-3.5 shrink-0" aria-hidden />
          {plural(pr.unresolvedThreads, 'unresolved comment')}
        </p>
      )}
      {pr.requestedReviewers.length > 0 && (
        <p className="text-xs">
          <span className="text-muted-foreground">Waiting on </span>
          {pr.requestedReviewers.join(', ')}
        </p>
      )}

      {pr.reviews.length === 0 ? (
        <p className="text-xs text-muted-foreground">
          {pr.detailsSyncedAt === null ? "Reviews haven't been fetched yet." : 'No reviews yet.'}
        </p>
      ) : (
        <ol className="flex flex-col gap-2 text-xs">
          {pr.reviews.map((review, index) => (
            <li key={`${review.reviewer}-${review.submittedAt}-${index}`} className="flex items-center gap-2">
              <StatusLabel style={REVIEW_STYLES[review.state]} />
              <span className="font-medium">{review.reviewer}</span>
              <span className="ml-auto text-muted-foreground" title={formatDateTime(review.submittedAt)}>
                {formatRelative(review.submittedAt)}
              </span>
            </li>
          ))}
        </ol>
      )}
    </DrawerSection>
  )
}
