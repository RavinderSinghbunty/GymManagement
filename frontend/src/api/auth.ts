import { apiGet, apiPost } from '@/api/client'

export type CurrentUser = {
  userName: string
  roles: string[]
}

export function login(userName: string, password: string) {
  return apiPost<CurrentUser>('/api/v1/auth/login', { userName, password })
}

export function logout() {
  return apiPost<void>('/api/v1/auth/logout')
}

export function getCurrentUser(signal?: AbortSignal) {
  return apiGet<CurrentUser>('/api/v1/auth/me', signal)
}
