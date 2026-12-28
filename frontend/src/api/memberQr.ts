import { apiGet, apiPost } from '@/api/client'
import { expectResponse } from '@/lib/api-failure'

export type MemberQr = {
  /** `OnAnotherPhone`: a QR is active, but only the phone that created it can show it. */
  status: 'None' | 'Ready' | 'OnAnotherPhone'
  memberName: string
  memberCode: string
  qrContent?: string | null
  createdAtUtc?: string | null
}

const check = (qr: MemberQr) =>
  expectResponse(qr, qr?.status === 'Ready' ? Boolean(qr.qrContent) : qr?.status === 'None' || qr?.status === 'OnAnotherPhone')

export async function getMemberQr() {
  return check(await apiGet<MemberQr>('/api/v1/member-portal/qr'))
}

export async function generateMemberQr() {
  return check(await apiPost<MemberQr>('/api/v1/member-portal/qr'))
}

export async function regenerateMemberQr() {
  return check(await apiPost<MemberQr>('/api/v1/member-portal/qr/regenerate'))
}
