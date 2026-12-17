import { RISK_LEVELS, SCORING_SIGNALS, type PullRequestSummary, type RiskLevel, type ScoringSignal } from '@/lib/api'

// Filters live in the URL (?q=…&risk=High,Medium&signal=CiStatus&drafts=hide), so a filtered view can be linked
// and survives a reload. These functions are the only place that knows the parameter names.

export interface PullRequestFilters {
  search: string
  /** Empty means every level. */
  riskLevels: RiskLevel[]
  /** Only pull requests this signal added points to. */
  signal: ScoringSignal | null
  hideDrafts: boolean
}

/** A pull request with its place in the full ranking, which stays the same however the list is filtered. */
export interface RankedPullRequest {
  pr: PullRequestSummary
  rank: number
}

const PARAM = { search: 'q', risk: 'risk', signal: 'signal', drafts: 'drafts', pullRequest: 'pr' } as const

export function readFilters(params: URLSearchParams): PullRequestFilters {
  const risk = (params.get(PARAM.risk) ?? '').split(',')
  const signal = params.get(PARAM.signal)

  return {
    search: params.get(PARAM.search) ?? '',
    riskLevels: RISK_LEVELS.filter((level) => risk.includes(level)),
    signal: SCORING_SIGNALS.find((candidate) => candidate === signal) ?? null,
    hideDrafts: params.get(PARAM.drafts) === 'hide',
  }
}

/** A copy of params with the filters written in. Unrelated params (the open drawer) are kept. */
export function writeFilters(params: URLSearchParams, filters: PullRequestFilters): URLSearchParams {
  const next = new URLSearchParams(params)
  setOrDelete(next, PARAM.search, filters.search)
  // Every level selected is the same as none: keep the URL short.
  setOrDelete(next, PARAM.risk, filters.riskLevels.length === RISK_LEVELS.length ? '' : filters.riskLevels.join(','))
  setOrDelete(next, PARAM.signal, filters.signal ?? '')
  setOrDelete(next, PARAM.drafts, filters.hideDrafts ? 'hide' : '')
  return next
}

export function hasActiveFilters(filters: PullRequestFilters): boolean {
  return (
    filters.search.trim() !== '' ||
    (filters.riskLevels.length > 0 && filters.riskLevels.length < RISK_LEVELS.length) ||
    filters.signal !== null ||
    filters.hideDrafts
  )
}

export const NO_FILTERS: PullRequestFilters = { search: '', riskLevels: [], signal: null, hideDrafts: false }

/** The id of the pull request open in the drawer, or null. */
export function readOpenPullRequest(params: URLSearchParams): number | null {
  const value = params.get(PARAM.pullRequest)
  if (value === null || !/^\d+$/.test(value)) return null
  const id = Number(value)
  return Number.isSafeInteger(id) && id > 0 ? id : null
}

export function writeOpenPullRequest(params: URLSearchParams, id: number | null): URLSearchParams {
  const next = new URLSearchParams(params)
  setOrDelete(next, PARAM.pullRequest, id === null ? '' : String(id))
  return next
}

function matchesSearch(pr: PullRequestSummary, term: string): boolean {
  if (term === '') return true
  const number = term.startsWith('#') ? term.slice(1) : term
  return (
    pr.title.toLowerCase().includes(term) ||
    pr.author.toLowerCase().includes(term) ||
    String(pr.number) === number ||
    pr.labels.some((label) => label.toLowerCase().includes(term))
  )
}

/** Keeps the pull requests that pass every filter, in ranked order. Ranks are 1-based positions in the full list. */
export function applyFilters(pullRequests: PullRequestSummary[], filters: PullRequestFilters): RankedPullRequest[] {
  const term = filters.search.trim().toLowerCase()

  return pullRequests
    .map((pr, index) => ({ pr, rank: index + 1 }))
    .filter(
      ({ pr }) =>
        matchesSearch(pr, term) &&
        (filters.riskLevels.length === 0 || filters.riskLevels.includes(pr.riskLevel)) &&
        (filters.signal === null || pr.signals.some((s) => s.signal === filters.signal && s.points > 0)) &&
        !(filters.hideDrafts && pr.isDraft),
    )
}

function setOrDelete(params: URLSearchParams, key: string, value: string) {
  if (value === '') params.delete(key)
  else params.set(key, value)
}
