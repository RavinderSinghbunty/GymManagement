import { apiGet, apiPost, apiPut } from '@/api/client'
import type { AttendanceRecord } from '@/api/attendance'
import type { Gender, MemberAccountStatus, PagedResult } from '@/api/members'
import type { SubscriptionStatus } from '@/api/memberships'
import type { FeePaymentStatus, PaymentMethod, PaymentReceipt } from '@/api/payments'

export type MemberPortalDashboard = {
  fullName: string
  memberCode: string
  accountStatus: MemberAccountStatus
  currentPlanName?: string | null
  membershipStartDate?: string | null
  membershipEndDate?: string | null
  membershipStatus: string
  outstandingAmount: number
  totalReceived: number
  latestAttendanceDate?: string | null
  currentMonthAttendanceCount: number
  membershipMessage?: string | null
}

export type MemberPortalProfile = {
  fullName: string
  memberCode: string
  mobileNumber: string
  email?: string | null
  dateOfBirth?: string | null
  gender: Gender
  address?: string | null
  emergencyContactName?: string | null
  emergencyContactPhone?: string | null
  joiningDate: string
  accountStatus: MemberAccountStatus
}

export type MemberPortalProfileUpdate = {
  fullName: string
  mobileNumber: string
  email?: string
  dateOfBirth?: string
  gender?: Gender
  address?: string
  emergencyContactName?: string
  emergencyContactPhone?: string
}

export type MemberPortalSubscription = {
  id: string
  planName: string
  startDate: string
  endDate: string
  status: SubscriptionStatus
  agreedPrice: number
  paymentStatus: FeePaymentStatus
  outstandingAmount: number
  totalReceived: number
}

export type MemberPortalMembership = {
  current?: {
    id: string
    planName: string
    startDate: string
    endDate: string
    status: SubscriptionStatus
    agreedPrice: number
  } | null
  message?: string | null
  subscriptions: MemberPortalSubscription[]
}

export type MemberPortalPayment = {
  id: string
  receiptNumber: string
  planName: string
  amount: number
  method: PaymentMethod
  paidAtUtc: string
  transactionReference?: string | null
  isReversed: boolean
  refundedAmount: number
  netAmount: number
  reversal?: {
    reason: string
    reversedAtUtc: string
  } | null
  refunds: {
    id: string
    amount: number
    method: PaymentMethod
    refundedAtUtc: string
    reason: string
  }[]
}

export type MemberPortalPayments = {
  outstandingAmount: number
  totalReceived: number
  totalRefunded: number
  subscriptions: {
    subscriptionId: string
    planName: string
    startDate: string
    endDate: string
    agreedPrice: number
    totalReceived: number
    totalRefunded: number
    outstandingAmount: number
    paymentStatus: FeePaymentStatus
  }[]
  payments: MemberPortalPayment[]
}

export type MemberPortalAttendance = {
  checkedInToday: boolean
  todayCheckInAtUtc?: string | null
  currentMonthAttendanceCount: number
  history: PagedResult<AttendanceRecord>
}

export type MemberPortalDevice = {
  id: string
  deviceName: string
  createdAtUtc: string
  lastSeenAtUtc: string
  isCurrent: boolean
  isRevoked: boolean
}

export function getMemberDashboard() {
  return apiGet<MemberPortalDashboard>('/api/v1/member-portal/dashboard')
}

export function getMemberProfile() {
  return apiGet<MemberPortalProfile>('/api/v1/member-portal/profile')
}

export function updateMemberProfile(payload: MemberPortalProfileUpdate) {
  return apiPut<MemberPortalProfile>('/api/v1/member-portal/profile', payload)
}

export function getMemberMembership() {
  return apiGet<MemberPortalMembership>('/api/v1/member-portal/membership')
}

export function getMemberPaymentsPortal() {
  return apiGet<MemberPortalPayments>('/api/v1/member-portal/payments')
}

export function getMemberReceipt(paymentId: string) {
  return apiGet<PaymentReceipt>(`/api/v1/member-portal/payments/${paymentId}/receipt`)
}

export function getMemberAttendancePortal(params: { from?: string; to?: string; page: number; pageSize: number }) {
  const query = new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize) })
  if (params.from) query.set('from', params.from)
  if (params.to) query.set('to', params.to)
  return apiGet<MemberPortalAttendance>(`/api/v1/member-portal/attendance?${query.toString()}`)
}

export function getMemberDevices() {
  return apiGet<MemberPortalDevice[]>('/api/v1/member-portal/devices')
}

export function revokeMemberDevice(deviceId: string) {
  return apiPost<void>(`/api/v1/member-portal/devices/${deviceId}/revoke`)
}
