import { apiGet, apiPost } from '@/api/client'
import type { PagedResult } from '@/api/members'
import type { SubscriptionStatus } from '@/api/memberships'

export type PaymentMethod = 'Cash' | 'Upi' | 'BankTransfer'
export type FeePaymentStatus = 'Unpaid' | 'PartiallyPaid' | 'Paid'

export type Payment = {
  id: string
  receiptNumber: string
  memberId: string
  memberCode: string
  memberName: string
  subscriptionId: string
  planName: string
  subscriptionStartDate: string
  subscriptionEndDate: string
  amount: number
  method: PaymentMethod
  paidAtUtc: string
  transactionReference?: string | null
  notes?: string | null
  recordedByUserName: string
  createdAtUtc: string
  isReversed: boolean
  refundedAmount: number
  netAmount: number
  reversal?: {
    id: string
    paymentId: string
    reason: string
    reversedByUserName: string
    reversedAtUtc: string
  } | null
}

export type PaymentRefund = {
  id: string
  paymentId: string
  amount: number
  method: PaymentMethod
  refundedAtUtc: string
  reason: string
  recordedByUserName: string
  createdAtUtc: string
}

export type SubscriptionFeeSummary = {
  subscriptionId: string
  memberId: string
  memberCode: string
  memberName: string
  planName: string
  startDate: string
  endDate: string
  subscriptionStatus: SubscriptionStatus
  agreedPrice: number
  totalReceived: number
  totalRefunded: number
  outstandingAmount: number
  paymentStatus: FeePaymentStatus
  canRecordPayment: boolean
}

export type MemberFeeSummary = {
  memberId: string
  totalCharges: number
  totalReceived: number
  totalRefunded: number
  outstandingAmount: number
  subscriptions: SubscriptionFeeSummary[]
  payments: Payment[]
}

export type PaymentReceipt = {
  gymName: string
  receiptNumber: string
  memberName: string
  memberCode: string
  planName: string
  subscriptionStartDate: string
  subscriptionEndDate: string
  amount: number
  method: PaymentMethod
  paidAtUtc: string
  transactionReference?: string | null
  outstandingBalanceAfterPayment: number
  isReversed: boolean
}

export type FinancialSummary = {
  collectedToday: number
  collectedThisMonth: number
  totalOutstanding: number
  membersWithOutstandingBalances: number
}

export type CollectionReport = {
  from: string
  to: string
  totalNetCollected: number
  daily: { period: string; amount: number }[]
  monthly: { period: string; amount: number }[]
  byMethod: { method: PaymentMethod; amount: number }[]
}

export type OutstandingBalance = {
  memberId: string
  memberCode: string
  memberName: string
  subscriptionId: string
  planName: string
  agreedPrice: number
  totalReceived: number
  outstandingAmount: number
  paymentStatus: FeePaymentStatus
}

export function formatPaymentMethod(method: PaymentMethod) {
  return method === 'BankTransfer' ? 'Bank Transfer' : method === 'Upi' ? 'UPI' : method
}

export function formatPaymentStatus(status: FeePaymentStatus) {
  return status === 'PartiallyPaid' ? 'Partially Paid' : status
}

export function listPayments(params: { search?: string; from?: string; to?: string; method?: string; page: number; pageSize: number }) {
  const query = new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize) })
  if (params.search) query.set('search', params.search)
  if (params.from) query.set('from', params.from)
  if (params.to) query.set('to', params.to)
  if (params.method) query.set('method', params.method)
  return apiGet<PagedResult<Payment>>(`/api/v1/payments?${query.toString()}`)
}

export function getPayment(id: string) {
  return apiGet<Payment>(`/api/v1/payments/${id}`)
}

export function recordPayment(
  subscriptionId: string,
  payload: { amount: number; method: PaymentMethod; transactionReference?: string; notes?: string; idempotencyKey: string },
) {
  return apiPost<Payment>(`/api/v1/subscriptions/${subscriptionId}/payments`, payload)
}

export function getMemberPayments(memberId: string) {
  return apiGet<MemberFeeSummary>(`/api/v1/members/${memberId}/payments`)
}

export function getSubscriptionPayments(subscriptionId: string) {
  return apiGet<{ summary: SubscriptionFeeSummary; payments: Payment[] }>(`/api/v1/subscriptions/${subscriptionId}/payments`)
}

export function recordRefund(paymentId: string, payload: { amount: number; method: PaymentMethod; reason: string }) {
  return apiPost<PaymentRefund>(`/api/v1/payments/${paymentId}/refunds`, payload)
}

export function listRefunds(paymentId: string) {
  return apiGet<PaymentRefund[]>(`/api/v1/payments/${paymentId}/refunds`)
}

export function reversePayment(paymentId: string, reason: string) {
  return apiPost<Payment>(`/api/v1/payments/${paymentId}/reverse`, { reason })
}

export function getPaymentReceipt(paymentId: string) {
  return apiGet<PaymentReceipt>(`/api/v1/payments/${paymentId}/receipt`)
}

export function getFinancialSummary() {
  return apiGet<FinancialSummary>('/api/v1/dashboard/financial-summary')
}

export function getCollectionReport(from?: string, to?: string) {
  const query = new URLSearchParams()
  if (from) query.set('from', from)
  if (to) query.set('to', to)
  const suffix = query.toString()
  return apiGet<CollectionReport>(`/api/v1/reports/collections${suffix ? `?${suffix}` : ''}`)
}

export function getOutstandingBalances() {
  return apiGet<OutstandingBalance[]>('/api/v1/reports/outstanding-balances')
}
