import { useEffect, useState } from 'react'
import { formatInr } from '@/api/memberships'
import { formatPaymentStatus } from '@/api/payments'
import { getMemberMembership, type MemberPortalMembership } from '@/api/memberPortal'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export function MemberMembershipPage() {
  const [membership, setMembership] = useState<MemberPortalMembership | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    getMemberMembership()
      .then(setMembership)
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Your membership could not be loaded.'))
  }, [])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!membership) return <p className="text-sm text-muted-foreground">Loading your membership...</p>

  const currentFee = membership.current
    ? membership.subscriptions.find((item) => item.id === membership.current?.id)
    : undefined

  return (
    <div className="space-y-4">
      <Card>
        <CardHeader>
          <CardTitle>Current membership</CardTitle>
          <CardDescription>Plan changes, renewals, and cancellations are handled by the gym.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-2 text-sm">
          {membership.message && <p className="text-muted-foreground">{membership.message}</p>}
          {membership.current ? (
            <>
              <p className="font-medium">{membership.current.planName}</p>
              <Badge variant={membership.current.status === 'Active' ? 'default' : 'outline'}>{membership.current.status}</Badge>
              <p>
                {membership.current.startDate} to {membership.current.endDate}
              </p>
              <p>Agreed price: {formatInr(membership.current.agreedPrice)}</p>
              {currentFee && (
                <>
                  <p>Payment: {formatPaymentStatus(currentFee.paymentStatus)}</p>
                  <p className={currentFee.outstandingAmount > 0 ? 'font-medium text-destructive' : ''}>
                    Outstanding: {formatInr(currentFee.outstandingAmount)}
                  </p>
                </>
              )}
            </>
          ) : (
            <p>No current subscription is assigned.</p>
          )}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Membership history</CardTitle>
        </CardHeader>
        <CardContent className="space-y-3">
          {membership.subscriptions.length === 0 && <p className="text-sm text-muted-foreground">No membership history yet.</p>}
          {membership.subscriptions.map((subscription) => (
            <div key={subscription.id} className="rounded-lg border px-3 py-2 text-sm">
              <div className="flex items-center justify-between gap-2">
                <p className="font-medium">{subscription.planName}</p>
                <Badge variant="outline">{subscription.status}</Badge>
              </div>
              <p className="text-muted-foreground">
                {subscription.startDate} to {subscription.endDate}
              </p>
              <p>Agreed price: {formatInr(subscription.agreedPrice)}</p>
              <p>Payment: {formatPaymentStatus(subscription.paymentStatus)}</p>
              <p className={subscription.outstandingAmount > 0 ? 'font-medium text-destructive' : ''}>
                Outstanding: {formatInr(subscription.outstandingAmount)}
              </p>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}
