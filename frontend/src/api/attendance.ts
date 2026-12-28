import { apiGet, apiPost, apiPut } from '@/api/client'
import type { MemberAccountStatus, PagedResult } from '@/api/members'

export type AttendanceMethod = 'Qr' | 'Manual' | 'Kiosk'

export type MemberDeviceSession = {
  memberCode: string
  fullName: string
  accountStatus: MemberAccountStatus
  membershipStatus: string
  checkedInToday: boolean
  todayCheckInAtUtc?: string | null
  canCheckIn: boolean
  checkInBlockedReason?: string | null
}

export type AttendanceRecord = {
  id: string
  memberId: string
  memberCode: string
  memberName: string
  checkInAtUtc: string
  attendanceDate: string
  method: AttendanceMethod
  recordedAtUtc: string
  isCorrected: boolean
  originalCheckInAtUtc: string
  originalAttendanceDate: string
  originalMethod: AttendanceMethod
  correctedAtUtc?: string | null
  correctedByUserName?: string | null
  correctionReason?: string | null
}

export type AttendanceSummary = {
  date: string
  checkInCount: number
}

export type AttendanceQr = {
  gymName: string
  attendanceUrl: string
}

export type AttendanceSettings = {
  gymName: string
  attendanceUrl: string
  allowExpiredMembership: boolean
  maxActiveDevices: number
  monthlyAttendanceGoalDays: number
}

export function activateDevice(payload: { mobileNumber: string; pin: string; deviceName?: string }) {
  return apiPost<MemberDeviceSession>('/api/v1/member-device/activate', payload)
}

export function logoutDevice() {
  return apiPost<void>('/api/v1/member-device/logout')
}

export function getDeviceSession() {
  return apiGet<MemberDeviceSession>('/api/v1/member-device/me')
}

export function checkIn() {
  return apiPost<AttendanceRecord>('/api/v1/member-attendance/check-in')
}

export function getTodayAttendance() {
  return apiGet<{ checkedIn: boolean; record?: AttendanceRecord | null }>('/api/v1/member-attendance/today')
}

export function getMemberAttendanceHistory() {
  return apiGet<AttendanceRecord[]>('/api/v1/member-attendance/history')
}

export function listAttendance(params: { search?: string; date?: string; memberId?: string; page: number; pageSize: number }) {
  const query = new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize) })
  if (params.search) query.set('search', params.search)
  if (params.date) query.set('date', params.date)
  if (params.memberId) query.set('memberId', params.memberId)
  return apiGet<PagedResult<AttendanceRecord>>(`/api/v1/attendance?${query.toString()}`)
}

export function getAttendanceSummary(date?: string) {
  return apiGet<AttendanceSummary>(`/api/v1/attendance/summary${date ? `?date=${date}` : ''}`)
}

export function recordManualAttendance(payload: { memberId: string; checkInAtUtc?: string }) {
  return apiPost<AttendanceRecord>('/api/v1/attendance/manual', payload)
}

export function correctAttendance(id: string, payload: { checkInAtUtc: string; reason: string }) {
  return apiPost<AttendanceRecord>(`/api/v1/attendance/${id}/correct`, payload)
}

export function listMemberAttendance(memberId: string) {
  return apiGet<AttendanceRecord[]>(`/api/v1/members/${memberId}/attendance`)
}

export function getAttendanceQr() {
  return apiGet<AttendanceQr>('/api/v1/admin/attendance/qr')
}

export function getAttendanceSettings() {
  return apiGet<AttendanceSettings>('/api/v1/admin/attendance/settings')
}

export function updateAttendanceSettings(payload: AttendanceSettings) {
  return apiPut<AttendanceSettings>('/api/v1/admin/attendance/settings', payload)
}

export function formatAttendanceMethod(method: AttendanceMethod) {
  if (method === 'Kiosk') return 'Kiosk scan'
  return method === 'Qr' ? 'QR check-in' : 'Manual'
}
