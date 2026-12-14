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
  if (!isRecord(value) || typeof value.id !== 'number' || typeof value.isPrivate !== 'boolean') {
    throw new ApiError(0, 'Unexpected repository in response')
  }
  const htmlUrl = readString(value, 'htmlUrl')
  // Only ever link to https URLs, never javascript: or similar.
  if (!htmlUrl.startsWith('https://')) throw new ApiError(0, 'Unexpected repository URL in response')

  return {
    id: value.id,
    owner: readString(value, 'owner'),
    name: readString(value, 'name'),
    fullName: readString(value, 'fullName'),
    description: readOptionalString(value, 'description'),
    isPrivate: value.isPrivate,
    language: readOptionalString(value, 'language'),
    defaultBranch: readString(value, 'defaultBranch'),
    htmlUrl,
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

function readNumber(record: Record<string, unknown>, key: string): number {
  const value = record[key]
  if (typeof value !== 'number') throw new ApiError(0, `Unexpected response: "${key}" is not a number`)
  return value
}

/** Starts tracking the repository and fetches its open pull requests now. 404 if the user cannot see it. */
export async function syncRepo(owner: string, name: string): Promise<RepoSyncResult> {
  const path = `/api/repos/${encodeURIComponent(owner)}/${encodeURIComponent(name)}/sync`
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
