import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatInr } from '@/api/memberships'
import { formatPaymentMethod, formatPaymentStatus } from '@/api/payments'
import { getMemberPaymentsPortal, type MemberPortalPayments } from '@/api/memberPortal'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export function MemberPaymentsPage() {
  const [payments, setPayments] = useState<MemberPortalPayments | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    getMemberPaymentsPortal()
      .then(setPayments)
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Your payments could not be loaded.'))
  }, [])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!payments) return <p className="text-sm text-muted-foreground">Loading your payments...</p>

  return (
    <div className="space-y-4">
      <Card>
        <CardHeader>
          <CardTitle>My Payments</CardTitle>
          <CardDescription>Pay outstanding fees at the gym. Online payment is not available.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-2 text-sm">
          <p className={payments.outstandingAmount > 0 ? 'font-semibold text-destructive' : ''}>
            Outstanding: {formatInr(payments.outstandingAmount)}
          </p>
          <p>Total received: {formatInr(payments.totalReceived)}</p>
          <p>Total refunded: {formatInr(payments.totalRefunded)}</p>
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Outstanding by subscription</CardTitle>
        </CardHeader>
        <CardContent className="space-y-3">
          {payments.subscriptions.length === 0 && <p className="text-sm text-muted-foreground">No subscriptions yet.</p>}
          {payments.subscriptions.map((subscription) => (
            <div key={subscription.subscriptionId} className="rounded-lg border px-3 py-2 text-sm">
              <p className="font-medium">{subscription.planName}</p>
              <p className="text-muted-foreground">
                {subscription.startDate} to {subscription.endDate}
              </p>
              <p>Status: {formatPaymentStatus(subscription.paymentStatus)}</p>
              <p>Outstanding: {formatInr(subscription.outstandingAmount)}</p>
            </div>
          ))}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Payment history</CardTitle>
        </CardHeader>
        <CardContent className="space-y-3">
          {payments.payments.length === 0 && <p className="text-sm text-muted-foreground">No payments recorded yet.</p>}
          {payments.payments.map((payment) => (
            <div key={payment.id} className="space-y-2 rounded-lg border px-3 py-2 text-sm">
              <div className="flex items-center justify-between gap-2">
                <p className="font-medium">{payment.receiptNumber}</p>
                {payment.isReversed && <Badge variant="destructive">Reversed</Badge>}
              </div>
              <p>
                {formatInr(payment.amount)} · {formatPaymentMethod(payment.method)}
              </p>
              <p className="text-muted-foreground">{new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}</p>
              {payment.transactionReference && <p>Reference: {payment.transactionReference}</p>}
              {payment.reversal && <p>Reversal: {payment.reversal.reason}</p>}
              {payment.refunds.map((refund) => (
                <p key={refund.id}>
                  Refund {formatInr(refund.amount)} · {refund.reason}
                </p>
              ))}
              <Button asChild variant="outline" size="sm">
                <Link to={`/member/payments/${payment.id}/receipt`}>Open receipt</Link>
              </Button>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}
