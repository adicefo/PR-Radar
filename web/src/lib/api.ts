// Single typed API client. Components must not call fetch directly.

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

async function request<T>(path: string, parse: (body: unknown) => T, init?: RequestInit): Promise<T> {
  const response = await fetch(path, {
    ...init,
    headers: { Accept: 'application/json', ...init?.headers },
  })
  const body: unknown = await response.json().catch(() => null)

  // Health checks return 503 with a valid body when unhealthy, so parse before failing.
  if (!response.ok && response.status !== 503) {
    throw new ApiError(response.status, `Request to ${path} failed with ${response.status}`)
  }
  return parse(body)
}

export interface HealthResponse {
  status: string
  checks: Record<string, string>
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function parseHealth(body: unknown): HealthResponse {
  if (!isRecord(body) || typeof body.status !== 'string' || !isRecord(body.checks)) {
    throw new ApiError(0, 'Unexpected health response shape')
  }
  const checks: Record<string, string> = {}
  for (const [key, value] of Object.entries(body.checks)) {
    checks[key] = String(value)
  }
  return { status: body.status, checks }
}

export function getHealth(): Promise<HealthResponse> {
  return request('/api/health', parseHealth)
}
