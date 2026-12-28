import { apiGet } from '@/api/client'

export type HealthCheck = {
  name: string
  status: string
}

export type HealthResponse = {
  status: string
  application: string
  checks: HealthCheck[]
}

export function getHealth(signal?: AbortSignal) {
  return apiGet<HealthResponse>('/health', signal)
}
