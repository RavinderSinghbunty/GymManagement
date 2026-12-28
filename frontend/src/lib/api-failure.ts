import { ApiError } from '@/api/client'

export type ApiFailure = {
  kind: 'signedOut' | 'forbidden' | 'notFound' | 'server' | 'network' | 'invalid' | 'other'
  message: string
}

export class InvalidResponseError extends Error {}

export function expectResponse<T>(value: T, valid: boolean): T {
  if (!valid) throw new InvalidResponseError('Unexpected response')
  return value
}

export function describeFailure(cause: unknown): ApiFailure {
  if (cause instanceof ApiError) {
    if (cause.status === 401) return { kind: 'signedOut', message: 'Your session has ended. Sign in again to continue.' }
    if (cause.status === 403) return { kind: 'forbidden', message: 'You do not have permission to view this information.' }
    if (cause.status === 404) return { kind: 'notFound', message: cause.message }
    if (cause.status >= 500) return { kind: 'server', message: 'The server could not complete this request. Please try again.' }
    return { kind: 'other', message: cause.message }
  }
  // fetch reports an unreachable server as a TypeError, and a body that is not JSON as a SyntaxError.
  if (cause instanceof TypeError) return { kind: 'network', message: 'The server could not be reached. Check your connection and try again.' }
  if (cause instanceof SyntaxError || cause instanceof InvalidResponseError) {
    return { kind: 'invalid', message: 'The server sent an unexpected response. Please try again.' }
  }
  return { kind: 'other', message: 'Something went wrong. Please try again.' }
}
