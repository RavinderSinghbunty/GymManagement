const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '')

const defaultCsrfPath = '/api/v1/member-portal/csrf'

// Tokens are bound to the signed-in identity, so each identity has its own endpoint and token.
const csrfTokens = new Map<string, string>()

export type MutationOptions = {
  csrfPath?: string
  signal?: AbortSignal
}

export class ApiError extends Error {
  readonly status: number
  readonly details?: unknown

  constructor(message: string, status: number, details?: unknown) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.details = details
  }
}

async function parseError(response: Response, path: string): Promise<ApiError> {
  let details: unknown
  let message = `Request failed for ${path}`
  try {
    details = await response.json()
    if (details && typeof details === 'object' && 'title' in details && typeof details.title === 'string') {
      message = details.title
    }
  } catch {
    // Keep the default message when the body is not JSON.
  }
  return new ApiError(message, response.status, details)
}

async function request<T>(path: string, init: RequestInit): Promise<T> {
  const response = await fetch(`${apiBaseUrl}${path}`, {
    credentials: 'include',
    cache: 'no-store',
    ...init,
    headers: {
      Accept: 'application/json',
      ...(init.headers ?? {}),
    },
  })

  if (!response.ok) {
    throw await parseError(response, path)
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

async function ensureCsrfToken({ csrfPath = defaultCsrfPath, signal }: MutationOptions): Promise<string> {
  const known = csrfTokens.get(csrfPath)
  if (known) return known
  const { token } = await request<{ token: string }>(csrfPath, { method: 'GET', signal })
  csrfTokens.set(csrfPath, token)
  return token
}

async function mutatingHeaders(contentType?: string, options: MutationOptions = {}): Promise<HeadersInit> {
  const token = await ensureCsrfToken(options)
  return {
    'X-CSRF-TOKEN': token,
    ...(contentType ? { 'Content-Type': contentType } : {}),
  }
}

export function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  return request<T>(path, { method: 'GET', signal })
}

async function mutate<T>(method: 'POST' | 'PUT', path: string, body: unknown, options: MutationOptions): Promise<T> {
  const send = async () =>
    request<T>(path, {
      method,
      headers: await mutatingHeaders(body === undefined ? undefined : 'application/json', options),
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: options.signal,
    })

  try {
    return await send()
  } catch (cause) {
    if (cause instanceof ApiError && cause.status === 400 && cause.message.includes('could not be verified')) {
      csrfTokens.delete(options.csrfPath ?? defaultCsrfPath)
      return send()
    }
    throw cause
  }
}

export function apiPost<T>(path: string, body?: unknown, options: MutationOptions = {}): Promise<T> {
  return mutate<T>('POST', path, body, options)
}

export function apiPut<T>(path: string, body: unknown): Promise<T> {
  return mutate<T>('PUT', path, body, {})
}

export async function apiUpload(path: string, file: File): Promise<void> {
  const form = new FormData()
  form.append('file', file)
  const response = await fetch(`${apiBaseUrl}${path}`, {
    method: 'POST',
    credentials: 'include',
    cache: 'no-store',
    headers: await mutatingHeaders(),
    body: form,
  })
  if (!response.ok) {
    throw await parseError(response, path)
  }
}

export async function apiGetBlob(path: string, signal?: AbortSignal): Promise<Blob> {
  const response = await fetch(`${apiBaseUrl}${path}`, {
    method: 'GET',
    signal,
    credentials: 'include',
    cache: 'no-store',
  })
  if (!response.ok) {
    throw await parseError(response, path)
  }
  return response.blob()
}

export function clearCsrfToken() {
  csrfTokens.clear()
}
