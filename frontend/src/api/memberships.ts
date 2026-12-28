import { apiGet, apiPost, apiPut } from '@/api/client'
import type { PagedResult } from '@/api/members'

export type MembershipPlanStatus = 'Active' | 'Inactive'
export type DurationUnit = 'Days' | 'Months'
export type SubscriptionStatus = 'Scheduled' | 'Active' | 'Expired' | 'Cancelled'

export type MembershipPlan = {
  id: string
  name: string
  description?: string | null
  durationValue: number
  durationUnit: DurationUnit
  price: number
  status: MembershipPlanStatus
  createdAtUtc: string
  updatedAtUtc: string
}

export type MembershipPlanUpsertRequest = {
  name: string
  description?: string
  durationValue: number
  durationUnit: DurationUnit
  price: number
  status: MembershipPlanStatus
}

export type MemberSubscription = {
  id: string
  memberId: string
  memberCode: string
  memberName: string
  membershipPlanId: string
  previousSubscriptionId?: string | null
  nextSubscriptionId?: string | null
  planName: string
  startDate: string
  endDate: string
  agreedPrice: number
  durationValue: number
  durationUnit: DurationUnit
  status: SubscriptionStatus
  createdAtUtc: string
  cancelledAtUtc?: string | null
}

export type MemberSubscriptionHistory = {
  current?: MemberSubscription | null
  subscriptions: MemberSubscription[]
}

export type MembershipSummary = {
  totalActiveMembers: number
  currentlyActiveSubscriptions: number
  expiredSubscriptions: number
  subscriptionsExpiringWithin7Days: number
}

export function formatInr(amount: number) {
  return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR' }).format(amount)
}

export function formatDuration(value: number, unit: DurationUnit) {
  return `${value} ${unit === 'Days' ? (value === 1 ? 'day' : 'days') : value === 1 ? 'month' : 'months'}`
}

export function gymToday() {
  return new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Kolkata' })
}

export function listMembershipPlans(params: { search?: string; status?: string; page: number; pageSize: number }) {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
  })
  if (params.search) query.set('search', params.search)
  if (params.status) query.set('status', params.status)
  return apiGet<PagedResult<MembershipPlan>>(`/api/v1/membership-plans?${query.toString()}`)
}

export function getMembershipPlan(id: string) {
  return apiGet<MembershipPlan>(`/api/v1/membership-plans/${id}`)
}

export function createMembershipPlan(payload: MembershipPlanUpsertRequest) {
  return apiPost<MembershipPlan>('/api/v1/membership-plans', payload)
}

export function updateMembershipPlan(id: string, payload: MembershipPlanUpsertRequest) {
  return apiPut<MembershipPlan>(`/api/v1/membership-plans/${id}`, payload)
}

export function activateMembershipPlan(id: string) {
  return apiPost<MembershipPlan>(`/api/v1/membership-plans/${id}/activate`)
}

export function deactivateMembershipPlan(id: string) {
  return apiPost<MembershipPlan>(`/api/v1/membership-plans/${id}/deactivate`)
}

export function listMemberSubscriptions(memberId: string) {
  return apiGet<MemberSubscriptionHistory>(`/api/v1/members/${memberId}/subscriptions`)
}

export function assignSubscription(memberId: string, payload: { membershipPlanId: string; startDate: string }) {
  return apiPost<MemberSubscription>(`/api/v1/members/${memberId}/subscriptions`, payload)
}

export function getSubscription(id: string) {
  return apiGet<MemberSubscription>(`/api/v1/subscriptions/${id}`)
}

export function renewSubscription(id: string, payload: { membershipPlanId: string; startDate?: string }) {
  return apiPost<MemberSubscription>(`/api/v1/subscriptions/${id}/renew`, payload)
}

export function cancelSubscription(id: string) {
  return apiPost<MemberSubscription>(`/api/v1/subscriptions/${id}/cancel`)
}

export function getMembershipSummary() {
  return apiGet<MembershipSummary>('/api/v1/dashboard/membership-summary')
}
