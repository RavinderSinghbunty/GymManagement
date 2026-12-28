import { ApiError, apiGet, apiGetBlob, apiPost, apiPut, apiUpload } from '@/api/client'

export type MemberAccountStatus = 'Active' | 'Inactive'
export type Gender = 'Unspecified' | 'Male' | 'Female' | 'Other'
export type MemberSortField = 'memberCode' | 'fullName' | 'joiningDate' | 'accountStatus'
export type SortDirection = 'asc' | 'desc'

export type MemberListItem = {
  id: string
  memberCode: string
  fullName: string
  mobileNumber: string
  email?: string | null
  joiningDate: string
  accountStatus: MemberAccountStatus
  hasPhoto: boolean
}

export type MemberDevice = {
  id: string
  deviceName: string
  createdAtUtc: string
  lastSeenAtUtc: string
  revokedAtUtc?: string | null
  isRevoked: boolean
}

export type MemberDetails = {
  id: string
  memberCode: string
  fullName: string
  mobileNumber: string
  email?: string | null
  dateOfBirth?: string | null
  gender: Gender
  address?: string | null
  emergencyContactName?: string | null
  emergencyContactPhone?: string | null
  joiningDate: string
  accountStatus: MemberAccountStatus
  hasPhoto: boolean
  hasAccount: boolean
  pinIssuedAtUtc: string
  createdAtUtc: string
  updatedAtUtc: string
  devices: MemberDevice[]
}

export type MemberUpsertRequest = {
  fullName: string
  mobileNumber: string
  email?: string
  dateOfBirth?: string
  gender?: Gender
  address?: string
  emergencyContactName?: string
  emergencyContactPhone?: string
  joiningDate: string
  accountStatus: MemberAccountStatus
}

export type PagedResult<T> = {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export type MemberCreatedResponse = {
  member: MemberDetails
  initialPin: string
}

export function listMembers(params: {
  search?: string
  accountStatus?: string
  sortBy?: MemberSortField
  sortDirection?: SortDirection
  page: number
  pageSize: number
}) {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
  })
  if (params.search) query.set('search', params.search)
  if (params.accountStatus) query.set('accountStatus', params.accountStatus)
  if (params.sortBy) query.set('sortBy', params.sortBy)
  if (params.sortDirection) query.set('sortDirection', params.sortDirection)
  return apiGet<PagedResult<MemberListItem>>(`/api/v1/members?${query.toString()}`)
}

export function getMember(id: string) {
  return apiGet<MemberDetails>(`/api/v1/members/${id}`)
}

export function createMember(payload: MemberUpsertRequest) {
  return apiPost<MemberCreatedResponse>('/api/v1/members', payload)
}

export function updateMember(id: string, payload: MemberUpsertRequest) {
  return apiPut<MemberDetails>(`/api/v1/members/${id}`, payload)
}

export function deactivateMember(id: string) {
  return apiPost<MemberDetails>(`/api/v1/members/${id}/deactivate`)
}

export function reactivateMember(id: string) {
  return apiPost<MemberDetails>(`/api/v1/members/${id}/reactivate`)
}

export function resetMemberPin(id: string) {
  return apiPost<{ initialPin: string }>(`/api/v1/members/${id}/reset-pin`)
}

export function revokeMemberDevice(memberId: string, deviceId: string) {
  return apiPost<void>(`/api/v1/members/${memberId}/devices/${deviceId}/revoke`)
}

// Missing photos are remembered until the page is reloaded so they are not requested again.
const missingPhotos = new Set<string>()
const pendingPhotos = new Map<string, Promise<Blob | null>>()

export async function uploadMemberPhoto(id: string, file: File) {
  await apiUpload(`/api/v1/members/${id}/photo`, file)
  missingPhotos.delete(id)
  pendingPhotos.delete(id)
}

/** Resolves to null when the member has no usable photo. Other failures are thrown. */
export function loadMemberPhoto(id: string): Promise<Blob | null> {
  if (missingPhotos.has(id)) return Promise.resolve(null)
  const pending = pendingPhotos.get(id)
  if (pending) return pending

  // Long enough for a 2 MB photo on a slow connection, but a stalled request must not load forever.
  const request = apiGetBlob(`/api/v1/members/${id}/photo`, AbortSignal.timeout(30_000))
    .catch((cause: unknown) => {
      if (!(cause instanceof ApiError) || cause.status !== 404) throw cause
      missingPhotos.add(id)
      return null
    })
    .finally(() => {
      if (pendingPhotos.get(id) === request) pendingPhotos.delete(id)
    })
  pendingPhotos.set(id, request)
  return request
}

export function markMemberPhotoMissing(id: string) {
  missingPhotos.add(id)
}
