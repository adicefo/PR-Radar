// Single typed API client. Components must not call fetch directly.
// Every response is checked at runtime before it is used, so a backend change fails loudly here.

export class ApiError extends Error {
  readonly status: number
  /** Every problem a 400 ValidationProblem listed, for example each invalid setting. Empty otherwise. */
  readonly details: string[]

  constructor(status: number, message: string, details: string[] = []) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.details = details
  }
}

/** Shown when the server fails without saying why, so users never see paths, status codes or exception text. */
export const UNAVAILABLE_MESSAGE = 'PR Radar is temporarily unavailable. Please try again in a few minutes.'

export function isApiError(error: unknown, status?: number): error is ApiError {
  return error instanceof ApiError && (status === undefined || error.status === status)
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function readString(record: Record<string, unknown>, key: string): string {
  const value = record[key]
  if (typeof value !== 'string') throw new ApiError(0, `Unexpected response: "${key}" is not a string`)
  return value
}

function readOptionalString(record: Record<string, unknown>, key: string): string | null {
  const value = record[key]
  if (value === null || value === undefined) return null
  if (typeof value !== 'string') throw new ApiError(0, `Unexpected response: "${key}" is not a string`)
  return value
}

function readNumber(record: Record<string, unknown>, key: string): number {
  const value = record[key]
  if (typeof value !== 'number') throw new ApiError(0, `Unexpected response: "${key}" is not a number`)
  return value
}

function readOptionalNumber(record: Record<string, unknown>, key: string): number | null {
  const value = record[key]
  return value === null || value === undefined ? null : readNumber(record, key)
}

function readBoolean(record: Record<string, unknown>, key: string): boolean {
  const value = record[key]
  if (typeof value !== 'boolean') throw new ApiError(0, `Unexpected response: "${key}" is not a boolean`)
  return value
}

function readStringArray(record: Record<string, unknown>, key: string): string[] {
  const value = record[key]
  if (!Array.isArray(value) || !value.every((item) => typeof item === 'string')) {
    throw new ApiError(0, `Unexpected response: "${key}" is not a list of strings`)
  }
  return value
}

/** Only ever link to https URLs, never javascript: or similar. */
function readHttpsUrl(record: Record<string, unknown>, key: string): string {
  const url = readString(record, key)
  if (!url.startsWith('https://')) throw new ApiError(0, `Unexpected response: "${key}" is not an https URL`)
  return url
}

/**
 * An optional link set by a third party (a CI provider's details URL). Anything but https becomes null rather than
 * failing the whole response, because the link is a convenience and the rest of the data is still good.
 */
function readOptionalHttpsUrl(record: Record<string, unknown>, key: string): string | null {
  const url = readOptionalString(record, key)
  return url?.startsWith('https://') ? url : null
}

function readArray<T>(record: Record<string, unknown>, key: string, parse: (value: unknown) => T): T[] {
  const value = record[key]
  if (!Array.isArray(value)) throw new ApiError(0, `Unexpected response: "${key}" is not a list`)
  return value.map(parse)
}

function readOneOf<T extends string>(record: Record<string, unknown>, key: string, allowed: readonly T[]): T {
  const value = record[key]
  const match = allowed.find((option) => option === value)
  if (match === undefined) throw new ApiError(0, `Unexpected response: "${key}" has an unknown value`)
  return match
}

async function send(path: string, init?: RequestInit): Promise<{ response: Response; body: unknown }> {
  let response: Response
  try {
    response = await fetch(path, {
      ...init,
      headers: { Accept: 'application/json', ...init?.headers },
    })
  } catch {
    // The server could not be reached at all.
    throw new ApiError(0, UNAVAILABLE_MESSAGE)
  }
  const body: unknown = response.status === 204 ? null : await response.json().catch(() => null)
  return { response, body }
}

/** Every message in a ValidationProblem's "errors" map, in order. */
function readValidationErrors(body: unknown): string[] {
  if (!isRecord(body) || !isRecord(body.errors)) return []
  return Object.values(body.errors).flatMap((messages) =>
    Array.isArray(messages) ? messages.filter((message): message is string => typeof message === 'string') : [],
  )
}

/** Builds an error, preferring the ProblemDetails title the API sends (for example on 429). */
function toApiError(path: string, response: Response, body: unknown): ApiError {
  const title = isRecord(body) && typeof body.title === 'string' ? body.title : null
  // A server error's own title is kept only where the API wrote it on purpose: GitHub (502) and the database (503).
  const fallback = response.status >= 500 ? UNAVAILABLE_MESSAGE : `Request to ${path} failed with ${response.status}`
  const showTitle = response.status < 500 || response.status === 502 || response.status === 503
  return new ApiError(
    response.status,
    (showTitle ? title : null) ?? fallback,
    readValidationErrors(body),
  )
}

// ---------- Health ----------

export interface HealthResponse {
  status: string
  checks: Record<string, string>
}

export async function getHealth(): Promise<HealthResponse> {
  const path = '/api/health'
  const { response, body } = await send(path)
  // Unhealthy is reported as 503 with a normal body.
  if (!response.ok && response.status !== 503) throw toApiError(path, response, body)
  if (!isRecord(body) || !isRecord(body.checks)) throw new ApiError(0, 'Unexpected health response')

  const checks: Record<string, string> = {}
  for (const [key, value] of Object.entries(body.checks)) checks[key] = String(value)
  return { status: readString(body, 'status'), checks }
}

// ---------- Auth ----------

export interface CurrentUser {
  login: string
  name: string | null
  avatarUrl: string | null
  /** A guest trying the demo on made-up data, not signed in with GitHub. */
  isGuest: boolean
}

/** Full-page navigation target that starts GitHub sign-in. Not for fetch. */
export function loginUrl(returnUrl: string): string {
  return `/api/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`
}

/** The signed-in user, or null when nobody is signed in. */
export async function getCurrentUser(): Promise<CurrentUser | null> {
  const path = '/api/auth/me'
  const { response, body } = await send(path)
  if (response.status === 401) return null
  if (!response.ok) throw toApiError(path, response, body)
  if (!isRecord(body)) throw new ApiError(0, 'Unexpected current-user response')

  return {
    login: readString(body, 'login'),
    name: readOptionalString(body, 'name'),
    avatarUrl: readOptionalString(body, 'avatarUrl'),
    isGuest: readBoolean(body, 'isGuest'),
  }
}

export async function logout(): Promise<void> {
  const path = '/api/auth/logout'
  const { response, body } = await send(path, { method: 'POST' })
  if (!response.ok) throw toApiError(path, response, body)
}

export interface GuestDemoStatus {
  enabled: boolean
  sessionHours: number
}

/** Whether visitors can try the demo without GitHub. */
export async function getGuestDemoStatus(): Promise<GuestDemoStatus> {
  const path = '/api/auth/demo'
  const { response, body } = await send(path)
  if (!response.ok) throw toApiError(path, response, body)
  if (!isRecord(body)) throw new ApiError(0, 'Unexpected guest demo response')

  return {
    enabled: readBoolean(body, 'enabled'),
    sessionHours: readNumber(body, 'sessionHours'),
  }
}

/** Signs in as a new guest on made-up data. 429 with a readable title when too many were started. */
export async function startGuestDemo(): Promise<void> {
  const path = '/api/auth/demo'
  const { response, body } = await send(path, { method: 'POST' })
  if (!response.ok) throw toApiError(path, response, body)
}

// ---------- Repos ----------

export interface Repo {
  id: number
  owner: string
  name: string
  fullName: string
  description: string | null
  isPrivate: boolean
  language: string | null
  defaultBranch: string
  htmlUrl: string
  pushedAt: string | null
  /** The user owns it, collaborates on it or belongs to its organization. */
  isMember: boolean
  /** The user reviewed, or was asked to review, someone else's pull request in it. */
  isReviewer: boolean
}

function parseRepo(value: unknown): Repo {
  if (!isRecord(value)) throw new ApiError(0, 'Unexpected repository in response')

  return {
    id: readNumber(value, 'id'),
    owner: readString(value, 'owner'),
    name: readString(value, 'name'),
    fullName: readString(value, 'fullName'),
    description: readOptionalString(value, 'description'),
    isPrivate: readBoolean(value, 'isPrivate'),
    language: readOptionalString(value, 'language'),
    defaultBranch: readString(value, 'defaultBranch'),
    htmlUrl: readHttpsUrl(value, 'htmlUrl'),
    pushedAt: readOptionalString(value, 'pushedAt'),
    isMember: readBoolean(value, 'isMember'),
    isReviewer: readBoolean(value, 'isReviewer'),
  }
}

/** Repositories the signed-in user belongs to or reviews in, most recently pushed first. */
export async function getRepos(): Promise<Repo[]> {
  const path = '/api/repos'
  const { response, body } = await send(path)
  if (!response.ok) throw toApiError(path, response, body)
  if (!Array.isArray(body)) throw new ApiError(0, 'Unexpected repositories response')
  return body.map(parseRepo)
}

export interface RepoSyncResult {
  fullName: string
  openPullRequests: number
  detailsRefreshed: number
  checksRefreshed: number
  removed: number
  syncedAt: string
}

/** Starts tracking the repository and fetches its open pull requests now. 404 if the user cannot see it. */
export async function syncRepo(owner: string, name: string): Promise<RepoSyncResult> {
  const path = `${repoPath(owner, name)}/sync`
  const { response, body } = await send(path, { method: 'POST' })
  if (!response.ok) throw toApiError(path, response, body)
  if (!isRecord(body)) throw new ApiError(0, 'Unexpected sync response')

  return {
    fullName: readString(body, 'fullName'),
    openPullRequests: readNumber(body, 'openPullRequests'),
    detailsRefreshed: readNumber(body, 'detailsRefreshed'),
    checksRefreshed: readNumber(body, 'checksRefreshed'),
    removed: readNumber(body, 'removed'),
    syncedAt: readString(body, 'syncedAt'),
  }
}

function repoPath(owner: string, name: string): string {
  return `/api/repos/${encodeURIComponent(owner)}/${encodeURIComponent(name)}`
}

// ---------- Tracked repos ----------

export interface TrackedRepo {
  /** PR Radar's id, not GitHub's. */
  id: number
  owner: string
  name: string
  fullName: string
  isPrivate: boolean
  htmlUrl: string
  openPullRequests: number
  /** Null until the first sync finishes. */
  lastSyncedAt: string | null
  /** Why the last sync failed; null after a successful sync. */
  lastSyncError: string | null
  lastSyncErrorAt: string | null
  /** The user only reviews here, so they see just the pull requests they review. */
  reviewerOnly: boolean
}

function parseTrackedRepo(value: unknown): TrackedRepo {
  if (!isRecord(value)) throw new ApiError(0, 'Unexpected tracked repository in response')

  return {
    id: readNumber(value, 'id'),
    owner: readString(value, 'owner'),
    name: readString(value, 'name'),
    fullName: readString(value, 'fullName'),
    isPrivate: readBoolean(value, 'isPrivate'),
    htmlUrl: readHttpsUrl(value, 'htmlUrl'),
    openPullRequests: readNumber(value, 'openPullRequests'),
    lastSyncedAt: readOptionalString(value, 'lastSyncedAt'),
    lastSyncError: readOptionalString(value, 'lastSyncError'),
    lastSyncErrorAt: readOptionalString(value, 'lastSyncErrorAt'),
    reviewerOnly: readBoolean(value, 'reviewerOnly'),
  }
}

/** Repositories the signed-in user tracks, with their sync state. Read from PR Radar's database only. */
export async function getTrackedRepos(): Promise<TrackedRepo[]> {
  const path = '/api/repos/tracked'
  const { response, body } = await send(path)
  if (!response.ok) throw toApiError(path, response, body)
  if (!Array.isArray(body)) throw new ApiError(0, 'Unexpected tracked repositories response')
  return body.map(parseTrackedRepo)
}

// ---------- Pull requests ----------

export const RISK_LEVELS = ['Low', 'Medium', 'High'] as const
export type RiskLevel = (typeof RISK_LEVELS)[number]

export const SCORING_SIGNALS = [
  'Size',
  'Staleness',
  'RiskyFiles',
  'ReviewState',
  'CiStatus',
  'TestCoverage',
  'UnresolvedComments',
] as const
export type ScoringSignal = (typeof SCORING_SIGNALS)[number]

/** What one scoring signal added to a score, and why. */
export interface SignalScore {
  signal: ScoringSignal
  points: number
  maxPoints: number
  reason: string
}

function parseSignal(value: unknown): SignalScore {
  if (!isRecord(value)) throw new ApiError(0, 'Unexpected signal in response')

  return {
    signal: readOneOf(value, 'signal', SCORING_SIGNALS),
    points: readNumber(value, 'points'),
    maxPoints: readNumber(value, 'maxPoints'),
    reason: readString(value, 'reason'),
  }
}

/** A failed CI check, as the list shows it. */
export interface FailedCheck {
  name: string
  /** Why it failed, in a few words. Null until the check has been synced again. */
  reason: string | null
  /** https only; null when the CI provider gave none or a non-https link. */
  detailsUrl: string | null
}

function parseFailedCheck(value: unknown): FailedCheck {
  if (!isRecord(value)) throw new ApiError(0, 'Unexpected failed check in response')

  return {
    name: readString(value, 'name'),
    reason: readOptionalString(value, 'reason'),
    detailsUrl: readOptionalHttpsUrl(value, 'detailsUrl'),
  }
}

/** One row of the ranked pull request list. */
export interface PullRequestSummary {
  /** PR Radar's id, used for the detail view. */
  id: number
  number: number
  title: string
  author: string
  authorAvatarUrl: string | null
  isDraft: boolean
  htmlUrl: string
  labels: string[]
  requestedReviewers: string[]
  createdAt: string
  updatedAt: string
  additions: number
  deletions: number
  changedFiles: number
  /** 0 to 100. */
  score: number
  riskLevel: RiskLevel
  signals: SignalScore[]
  /** Once per check name. Listed whatever the CI weight is. */
  failedChecks: FailedCheck[]
  /** Unresolved review threads and open conversation comments; null when they have not been counted yet. */
  unresolvedThreads: number | null
}

function parsePullRequestSummary(value: unknown): PullRequestSummary {
  if (!isRecord(value) || !Array.isArray(value.signals)) {
    throw new ApiError(0, 'Unexpected pull request in response')
  }

  return {
    id: readNumber(value, 'id'),
    number: readNumber(value, 'number'),
    title: readString(value, 'title'),
    author: readString(value, 'author'),
    authorAvatarUrl: readOptionalString(value, 'authorAvatarUrl'),
    isDraft: readBoolean(value, 'isDraft'),
    htmlUrl: readHttpsUrl(value, 'htmlUrl'),
    labels: readStringArray(value, 'labels'),
    requestedReviewers: readStringArray(value, 'requestedReviewers'),
    createdAt: readString(value, 'createdAt'),
    updatedAt: readString(value, 'updatedAt'),
    additions: readNumber(value, 'additions'),
    deletions: readNumber(value, 'deletions'),
    changedFiles: readNumber(value, 'changedFiles'),
    score: readNumber(value, 'score'),
    riskLevel: readOneOf(value, 'riskLevel', RISK_LEVELS),
    signals: value.signals.map(parseSignal),
    failedChecks: readArray(value, 'failedChecks', parseFailedCheck),
    unresolvedThreads: readOptionalNumber(value, 'unresolvedThreads'),
  }
}

export interface RepoPullRequests {
  repo: TrackedRepo
  /** The moment staleness was measured from. */
  scoredAt: string
  /** Highest score first. */
  pullRequests: PullRequestSummary[]
}

/**
 * A tracked repository's open pull requests, scored with the user's settings, highest score first.
 * Fails with a 404 ApiError when the user does not track the repository; syncRepo starts tracking it.
 */
export async function getRepoPullRequests(owner: string, name: string): Promise<RepoPullRequests> {
  const path = `${repoPath(owner, name)}/pulls`
  const { response, body } = await send(path)
  if (!response.ok) throw toApiError(path, response, body)
  if (!isRecord(body) || !Array.isArray(body.pullRequests)) {
    throw new ApiError(0, 'Unexpected pull requests response')
  }

  return {
    repo: parseTrackedRepo(body.repo),
    scoredAt: readString(body, 'scoredAt'),
    pullRequests: body.pullRequests.map(parsePullRequestSummary),
  }
}

// ---------- Pull request detail ----------

export const PULL_REQUEST_STATES = ['Open', 'Closed', 'Merged'] as const
export type PullRequestState = (typeof PULL_REQUEST_STATES)[number]

export const REVIEW_STATES = ['Commented', 'Approved', 'ChangesRequested', 'Dismissed'] as const
export type ReviewState = (typeof REVIEW_STATES)[number]

export const CHECK_OUTCOMES = ['Pending', 'Passed', 'Failed', 'Skipped'] as const
export type CheckOutcome = (typeof CHECK_OUTCOMES)[number]

export interface PullRequestFile {
  path: string
  previousPath: string | null
  /** GitHub's file status: added, modified, removed, renamed, copied, changed or unchanged. */
  status: string
  additions: number
  deletions: number
  /** The path matches one of the user's risky-file patterns. */
  isRisky: boolean
}

export interface PullRequestReview {
  reviewer: string
  state: ReviewState
  submittedAt: string
}

export interface PullRequestCheck {
  name: string
  outcome: CheckOutcome
  /** https only; null when the CI provider gave none or a non-https link. */
  detailsUrl: string | null
  completedAt: string | null
  /** Why it failed, in a few words. Null unless it failed. */
  failureReason: string | null
}

/** Everything the PR drawer shows. */
export interface PullRequestDetail {
  id: number
  repoOwner: string
  repoName: string
  number: number
  title: string
  author: string
  authorAvatarUrl: string | null
  isDraft: boolean
  /** Only open pull requests appear in the ranked list; a linked drawer can still show one that closed since. */
  state: PullRequestState
  closedAt: string | null
  mergedAt: string | null
  htmlUrl: string
  baseBranch: string
  headBranch: string
  labels: string[]
  requestedReviewers: string[]
  createdAt: string
  updatedAt: string
  additions: number
  deletions: number
  changedFiles: number
  score: number
  riskLevel: RiskLevel
  scoredAt: string
  signals: SignalScore[]
  flaggedFiles: string[]
  files: PullRequestFile[]
  /** Oldest first. */
  reviews: PullRequestReview[]
  checks: PullRequestCheck[]
  /** Review threads not marked as resolved; null when they have not been counted yet. */
  unresolvedThreads: number | null
  /** Null for a pull request first seen after it closed. */
  detailsSyncedAt: string | null
  checksSyncedAt: string | null
}

function parseFile(value: unknown): PullRequestFile {
  if (!isRecord(value)) throw new ApiError(0, 'Unexpected file in response')

  return {
    path: readString(value, 'path'),
    previousPath: readOptionalString(value, 'previousPath'),
    status: readString(value, 'status'),
    additions: readNumber(value, 'additions'),
    deletions: readNumber(value, 'deletions'),
    isRisky: readBoolean(value, 'isRisky'),
  }
}

function parseReview(value: unknown): PullRequestReview {
  if (!isRecord(value)) throw new ApiError(0, 'Unexpected review in response')

  return {
    reviewer: readString(value, 'reviewer'),
    state: readOneOf(value, 'state', REVIEW_STATES),
    submittedAt: readString(value, 'submittedAt'),
  }
}

function parseCheck(value: unknown): PullRequestCheck {
  if (!isRecord(value)) throw new ApiError(0, 'Unexpected check in response')

  return {
    name: readString(value, 'name'),
    outcome: readOneOf(value, 'outcome', CHECK_OUTCOMES),
    detailsUrl: readOptionalHttpsUrl(value, 'detailsUrl'),
    completedAt: readOptionalString(value, 'completedAt'),
    failureReason: readOptionalString(value, 'failureReason'),
  }
}

function readStringValue(value: unknown): string {
  if (typeof value !== 'string') throw new ApiError(0, 'Unexpected response: a list item is not a string')
  return value
}

/** One pull request with its score breakdown. Fails with a 404 ApiError when it does not exist or the user can't see it. */
export async function getPullRequest(id: number): Promise<PullRequestDetail> {
  const path = `/api/pulls/${encodeURIComponent(id)}`
  const { response, body } = await send(path)
  if (!response.ok) throw toApiError(path, response, body)
  if (!isRecord(body)) throw new ApiError(0, 'Unexpected pull request response')

  return {
    id: readNumber(body, 'id'),
    repoOwner: readString(body, 'repoOwner'),
    repoName: readString(body, 'repoName'),
    number: readNumber(body, 'number'),
    title: readString(body, 'title'),
    author: readString(body, 'author'),
    authorAvatarUrl: readOptionalString(body, 'authorAvatarUrl'),
    isDraft: readBoolean(body, 'isDraft'),
    state: readOneOf(body, 'state', PULL_REQUEST_STATES),
    closedAt: readOptionalString(body, 'closedAt'),
    mergedAt: readOptionalString(body, 'mergedAt'),
    htmlUrl: readHttpsUrl(body, 'htmlUrl'),
    baseBranch: readString(body, 'baseBranch'),
    headBranch: readString(body, 'headBranch'),
    labels: readStringArray(body, 'labels'),
    requestedReviewers: readStringArray(body, 'requestedReviewers'),
    createdAt: readString(body, 'createdAt'),
    updatedAt: readString(body, 'updatedAt'),
    additions: readNumber(body, 'additions'),
    deletions: readNumber(body, 'deletions'),
    changedFiles: readNumber(body, 'changedFiles'),
    score: readNumber(body, 'score'),
    riskLevel: readOneOf(body, 'riskLevel', RISK_LEVELS),
    scoredAt: readString(body, 'scoredAt'),
    signals: readArray(body, 'signals', parseSignal),
    flaggedFiles: readArray(body, 'flaggedFiles', readStringValue),
    files: readArray(body, 'files', parseFile),
    reviews: readArray(body, 'reviews', parseReview),
    checks: readArray(body, 'checks', parseCheck),
    unresolvedThreads: readOptionalNumber(body, 'unresolvedThreads'),
    detailsSyncedAt: readOptionalString(body, 'detailsSyncedAt'),
    checksSyncedAt: readOptionalString(body, 'checksSyncedAt'),
  }
}

// ---------- Scoring settings ----------

/** The most points each signal can add to a score, 0 to 100 each. */
export type SignalWeights = Record<ScoringSignal, number>

/** A user's scoring settings. GET returns the defaults until the user saves; PUT replaces them whole. */
export interface ScoringSettings {
  weights: SignalWeights
  riskyFilePatterns: string[]
  testFilePatterns: string[]
  sourceFilePatterns: string[]
  staleAfterDays: number
  largeChangeLines: number
  largeChangeFiles: number
  mediumRiskThreshold: number
  highRiskThreshold: number
}

// The API names weights in camelCase (riskyFiles); signals are sent as enum names (RiskyFiles).
const WEIGHT_KEYS: Record<ScoringSignal, string> = {
  Size: 'size',
  Staleness: 'staleness',
  RiskyFiles: 'riskyFiles',
  ReviewState: 'reviewState',
  CiStatus: 'ciStatus',
  TestCoverage: 'testCoverage',
  UnresolvedComments: 'unresolvedComments',
}

function parseSettings(value: unknown): ScoringSettings {
  if (!isRecord(value) || !isRecord(value.weights)) throw new ApiError(0, 'Unexpected settings response')
  const weightsRecord = value.weights

  const weights = Object.fromEntries(
    SCORING_SIGNALS.map((signal) => [signal, readNumber(weightsRecord, WEIGHT_KEYS[signal])]),
  ) as SignalWeights

  return {
    weights,
    riskyFilePatterns: readStringArray(value, 'riskyFilePatterns'),
    testFilePatterns: readStringArray(value, 'testFilePatterns'),
    sourceFilePatterns: readStringArray(value, 'sourceFilePatterns'),
    staleAfterDays: readNumber(value, 'staleAfterDays'),
    largeChangeLines: readNumber(value, 'largeChangeLines'),
    largeChangeFiles: readNumber(value, 'largeChangeFiles'),
    mediumRiskThreshold: readNumber(value, 'mediumRiskThreshold'),
    highRiskThreshold: readNumber(value, 'highRiskThreshold'),
  }
}

export async function getSettings(): Promise<ScoringSettings> {
  const path = '/api/settings'
  const { response, body } = await send(path)
  if (!response.ok) throw toApiError(path, response, body)
  return parseSettings(body)
}

/** The settings every user starts with. Restoring them is a normal saveSettings call. */
export async function getDefaultSettings(): Promise<ScoringSettings> {
  const path = '/api/settings/defaults'
  const { response, body } = await send(path)
  if (!response.ok) throw toApiError(path, response, body)
  return parseSettings(body)
}

/**
 * Replaces the user's scoring settings and returns them as saved. An invalid setting fails with a 400 ApiError whose
 * details list every problem.
 */
export async function saveSettings(settings: ScoringSettings): Promise<ScoringSettings> {
  const path = '/api/settings'
  const weights = Object.fromEntries(SCORING_SIGNALS.map((signal) => [WEIGHT_KEYS[signal], settings.weights[signal]]))
  const { response, body } = await send(path, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ ...settings, weights }),
  })
  if (!response.ok) throw toApiError(path, response, body)
  return parseSettings(body)
}
