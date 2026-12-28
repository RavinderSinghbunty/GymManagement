import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import {
  cancelSubscription,
  formatDuration,
  formatInr,
  getSubscription,
  type MemberSubscription,
} from '@/api/memberships'
import { formatPaymentMethod, formatPaymentStatus, getSubscriptionPayments, type Payment, type SubscriptionFeeSummary } from '@/api/payments'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'

export function SubscriptionDetailsPage() {
  const { id } = useParams()
  const [subscription, setSubscription] = useState<MemberSubscription | null>(null)
  const [fees, setFees] = useState<SubscriptionFeeSummary | null>(null)
  const [payments, setPayments] = useState<Payment[]>([])
  const [error, setError] = useState<string | null>(null)

  async function load(subscriptionId: string) {
    setSubscription(await getSubscription(subscriptionId))
    const feeResult = await getSubscriptionPayments(subscriptionId)
    setFees(feeResult.summary)
    setPayments(feeResult.payments)
  }

  useEffect(() => {
    if (!id) return
    load(id).catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The subscription could not be loaded.'))
  }, [id])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!subscription || !id) return <p className="text-sm text-muted-foreground">Loading subscription...</p>

  const canRenew =
    !subscription.nextSubscriptionId && (subscription.status === 'Active' || subscription.status === 'Expired' || subscription.status === 'Scheduled')
  const canCancel = subscription.status === 'Active' || subscription.status === 'Scheduled'

  return (
    <div className="space-y-4">
      <div className="flex flex-col gap-3 md:flex-row md:items-start md:justify-between">
        <div>
          <p className="text-sm text-muted-foreground">{subscription.memberCode}</p>
          <h2 className="text-2xl font-semibold">{subscription.planName}</h2>
          <Badge className="mt-2" variant={subscription.status === 'Active' ? 'default' : 'secondary'}>
            {subscription.status}
          </Badge>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button asChild variant="outline">
            <Link to={`/admin/members/${subscription.memberId}`}>Member profile</Link>
          </Button>
          {canRenew && (
            <Button asChild>
              <Link to={`/admin/subscriptions/${subscription.id}/renew`}>Renew membership</Link>
            </Button>
          )}
          {fees?.canRecordPayment && (
            <Button asChild>
              <Link to={`/admin/payments/new?subscriptionId=${subscription.id}`}>Record payment</Link>
            </Button>
          )}
          {canCancel && (
            <Button
              type="button"
              variant="outline"
              onClick={() => {
                if (!window.confirm('Cancel this subscription?')) return
                void cancelSubscription(subscription.id)
                  .then(() => load(subscription.id))
                  .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The subscription could not be cancelled.'))
              }}
            >
              Cancel subscription
            </Button>
          )}
        </div>
      </div>
      <Card>
        <CardHeader>
          <CardTitle>Subscription details</CardTitle>
        </CardHeader>
        <CardContent className="grid gap-3 md:grid-cols-2">
          <Info label="Member" value={subscription.memberName} />
          <Info label="Plan snapshot" value={subscription.planName} />
          <Info label="Start date" value={subscription.startDate} />
          <Info label="End date" value={subscription.endDate} />
          <Info label="Agreed price" value={formatInr(subscription.agreedPrice)} />
          <Info label="Duration snapshot" value={formatDuration(subscription.durationValue, subscription.durationUnit)} />
          <Info label="Status" value={subscription.status} />
          <Info label="Fee status" value={fees ? formatPaymentStatus(fees.paymentStatus) : '—'} />
          <Info label="Amount received" value={fees ? formatInr(fees.totalReceived) : '—'} />
          <Info label="Outstanding" value={fees ? formatInr(fees.outstandingAmount) : '—'} />
          {subscription.previousSubscriptionId && (
            <div>
              <p className="text-xs text-muted-foreground">Previous subscription</p>
              <Link className="text-sm font-medium underline" to={`/admin/subscriptions/${subscription.previousSubscriptionId}`}>
                View previous
              </Link>
            </div>
          )}
          {subscription.nextSubscriptionId && (
            <div>
              <p className="text-xs text-muted-foreground">Renewal</p>
              <Link className="text-sm font-medium underline" to={`/admin/subscriptions/${subscription.nextSubscriptionId}`}>
                View renewal
              </Link>
            </div>
          )}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Payment history</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {payments.length === 0 && <p className="text-sm text-muted-foreground">No payments recorded.</p>}
          {payments.map((payment) => (
            <div key={payment.id} className="flex flex-col gap-2 rounded-lg border px-3 py-2 md:flex-row md:items-center md:justify-between">
              <div>
                <p className="text-sm font-medium">{payment.receiptNumber} · {formatInr(payment.amount)}</p>
                <p className="text-xs text-muted-foreground">
                  {formatPaymentMethod(payment.method)} · {new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}
                  {payment.transactionReference ? ` · ${payment.transactionReference}` : ''}
                  {payment.isReversed ? ' · Reversed' : ''}
                </p>
              </div>
              <div className="flex gap-2">
                <Button asChild size="sm" variant="outline">
                  <Link to={`/admin/payments/${payment.id}`}>Details</Link>
                </Button>
                <Button asChild size="sm" variant="outline">
                  <Link to={`/admin/payments/${payment.id}/receipt`}>Receipt</Link>
                </Button>
              </div>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}

function Info({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <p className="text-xs text-muted-foreground">{label}</p>
      <p className="text-sm font-medium">{value}</p>
    </div>
  )
}
