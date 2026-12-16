// Single typed API client. Components must not call fetch directly.
// Every response is checked at runtime before it is used, so a backend change fails loudly here.

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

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

function readOneOf<T extends string>(record: Record<string, unknown>, key: string, allowed: readonly T[]): T {
  const value = record[key]
  const match = allowed.find((option) => option === value)
  if (match === undefined) throw new ApiError(0, `Unexpected response: "${key}" has an unknown value`)
  return match
}

async function send(path: string, init?: RequestInit): Promise<{ response: Response; body: unknown }> {
  const response = await fetch(path, {
    ...init,
    headers: { Accept: 'application/json', ...init?.headers },
  })
  const body: unknown = response.status === 204 ? null : await response.json().catch(() => null)
  return { response, body }
}

/** Builds an error, preferring the ProblemDetails title the API sends (for example on 429). */
function toApiError(path: string, response: Response, body: unknown): ApiError {
  const title = isRecord(body) && typeof body.title === 'string' ? body.title : null
  return new ApiError(response.status, title ?? `Request to ${path} failed with ${response.status}`)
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
  }
}

export async function logout(): Promise<void> {
  const path = '/api/auth/logout'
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
  }
}

/** Repositories the signed-in user can access, most recently pushed first. */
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

export const SCORING_SIGNALS = ['Size', 'Staleness', 'RiskyFiles', 'ReviewState', 'CiStatus', 'TestCoverage'] as const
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
