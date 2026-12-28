const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '')

let csrfToken: string | null = null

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

async function ensureCsrfToken(): Promise<string> {
  if (csrfToken) return csrfToken
  const payload = await request<{ token: string }>('/api/v1/member-portal/csrf', { method: 'GET' })
  csrfToken = payload.token
  return csrfToken
}

async function mutatingHeaders(contentType?: string): Promise<HeadersInit> {
  const token = await ensureCsrfToken()
  return {
    'X-CSRF-TOKEN': token,
    ...(contentType ? { 'Content-Type': contentType } : {}),
  }
}

export function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  return request<T>(path, { method: 'GET', signal })
}

export async function apiPost<T>(path: string, body?: unknown): Promise<T> {
  try {
    return await request<T>(path, {
      method: 'POST',
      headers: await mutatingHeaders(body === undefined ? undefined : 'application/json'),
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch (cause) {
    if (cause instanceof ApiError && cause.status === 400 && cause.message.includes('could not be verified')) {
      csrfToken = null
      return request<T>(path, {
        method: 'POST',
        headers: await mutatingHeaders(body === undefined ? undefined : 'application/json'),
        body: body === undefined ? undefined : JSON.stringify(body),
      })
    }
    throw cause
  }
}

export async function apiPut<T>(path: string, body: unknown): Promise<T> {
  try {
    return await request<T>(path, {
      method: 'PUT',
      headers: await mutatingHeaders('application/json'),
      body: JSON.stringify(body),
    })
  } catch (cause) {
    if (cause instanceof ApiError && cause.status === 400 && cause.message.includes('could not be verified')) {
      csrfToken = null
      return request<T>(path, {
        method: 'PUT',
        headers: await mutatingHeaders('application/json'),
        body: JSON.stringify(body),
      })
    }
    throw cause
  }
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

export async function apiGetBlob(path: string): Promise<Blob> {
  const response = await fetch(`${apiBaseUrl}${path}`, {
    method: 'GET',
    credentials: 'include',
    cache: 'no-store',
  })
  if (!response.ok) {
    throw await parseError(response, path)
  }
  return response.blob()
}

export function clearCsrfToken() {
  csrfToken = null
}
