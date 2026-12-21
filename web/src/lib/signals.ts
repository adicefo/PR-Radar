import type { ScoringSignal } from '@/lib/api'

/** How each scoring signal is named in the UI. */
export const SIGNAL_LABELS: Record<ScoringSignal, string> = {
  Size: 'Size',
  Staleness: 'Staleness',
  RiskyFiles: 'Risky files',
  ReviewState: 'Review state',
  CiStatus: 'CI status',
  TestCoverage: 'Test coverage',
  UnresolvedComments: 'Unresolved comments',
}

/** What each signal looks at, for the settings page. */
export const SIGNAL_DESCRIPTIONS: Record<ScoringSignal, string> = {
  Size: 'Lines or files changed. Full points at the "large change" limits below.',
  Staleness: 'Days idle or waiting for a first review. Half points at "stale after", full points at twice that.',
  RiskyFiles: 'Changes to files that match a risky-file pattern.',
  ReviewState: 'No reviewer, changes requested, or no approval yet. Drafts and approved pull requests get none.',
  CiStatus: 'Failing checks get full points, missing checks half, running checks a quarter.',
  TestCoverage: 'A hint: source files changed without any test file changing.',
  UnresolvedComments: 'Unresolved review threads and conversation comments. One gives half the points, three or more give all of them.',
}
