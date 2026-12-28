import { apiGet, apiPost } from '@/api/client'
import { expectResponse } from '@/lib/api-failure'

export type KioskStatus = 'AwaitingActivation' | 'Active' | 'Expired' | 'Revoked'
export type KioskEventType = 'Registered' | 'ActivationCodeIssued' | 'Activated' | 'Revoked'

export type Kiosk = {
  id: string
  name: string
  status: KioskStatus
  createdAtUtc: string
  activatedAtUtc?: string | null
  lastSeenAtUtc?: string | null
  sessionExpiresAtUtc?: string | null
  revokedAtUtc?: string | null
  recentEvents: { type: KioskEventType; occurredAtUtc: string; actorUserName?: string | null }[]
}

export type KioskActivationCode = {
  kioskId: string
  kioskName: string
  activationCode: string
  expiresAtUtc: string
}

export type KioskSession = {
  kioskName: string
  sessionExpiresAtUtc: string
}

export type KioskCheckIn = {
  alreadyCheckedIn: boolean
  memberName: string
  checkInAtUtc: string
}

const requestTimeoutMs = 10_000
const kioskCsrf = '/api/v1/kiosk/csrf'
const adminCsrf = { csrfPath: '/api/v1/admin/kiosks/csrf' }

export async function getKioskSession() {
  const session = await apiGet<KioskSession>('/api/v1/kiosk/session', AbortSignal.timeout(requestTimeoutMs))
  return expectResponse(session, typeof session?.kioskName === 'string')
}

export async function activateKiosk(activationCode: string) {
  const session = await apiPost<KioskSession>(
    '/api/v1/kiosk/activate',
    { activationCode },
    { csrfPath: kioskCsrf, signal: AbortSignal.timeout(requestTimeoutMs) },
  )
  return expectResponse(session, typeof session?.kioskName === 'string')
}

/** Resolves only when the server has confirmed the attendance record. */
export async function checkInAtKiosk(qrCode: string) {
  const result = await apiPost<KioskCheckIn>(
    '/api/v1/kiosk/check-in',
    { qrCode },
    { csrfPath: kioskCsrf, signal: AbortSignal.timeout(requestTimeoutMs) },
  )
  return expectResponse(result, typeof result?.alreadyCheckedIn === 'boolean' && Boolean(result.memberName && result.checkInAtUtc))
}

export async function listKiosks() {
  const kiosks = await apiGet<Kiosk[]>('/api/v1/admin/kiosks')
  return expectResponse(kiosks, Array.isArray(kiosks))
}

export function registerKiosk(name: string) {
  return apiPost<KioskActivationCode>('/api/v1/admin/kiosks', { name }, adminCsrf)
}

export function issueKioskActivationCode(id: string) {
  return apiPost<KioskActivationCode>(`/api/v1/admin/kiosks/${id}/activation-code`, undefined, adminCsrf)
}

export function revokeKiosk(id: string) {
  return apiPost<void>(`/api/v1/admin/kiosks/${id}/revoke`, undefined, adminCsrf)
}
