import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { formatInr } from '@/api/memberships'
import { formatPaymentMethod, getPayment, listRefunds, reversePayment, type Payment, type PaymentRefund } from '@/api/payments'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function PaymentDetailsPage() {
  const { id } = useParams()
  const [payment, setPayment] = useState<Payment | null>(null)
  const [refunds, setRefunds] = useState<PaymentRefund[]>([])
  const [reason, setReason] = useState('')
  const [confirmReverse, setConfirmReverse] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function load(paymentId: string) {
    setPayment(await getPayment(paymentId))
    setRefunds(await listRefunds(paymentId))
  }

  useEffect(() => {
    if (!id) return
    load(id).catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The payment could not be loaded.'))
  }, [id])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!payment || !id) return <p className="text-sm text-muted-foreground">Loading payment...</p>

  const canRefund = !payment.isReversed && payment.netAmount > 0
  const canReverse = !payment.isReversed && payment.refundedAmount === 0

  return (
    <div className="space-y-4">
      <div className="flex flex-col gap-3 md:flex-row md:items-start md:justify-between">
        <div>
          <p className="text-sm text-muted-foreground">{payment.receiptNumber}</p>
          <h2 className="text-2xl font-semibold">{formatInr(payment.amount)}</h2>
          {payment.isReversed && <Badge className="mt-2" variant="secondary">Reversed</Badge>}
        </div>
        <div className="flex flex-wrap gap-2">
          <Button asChild variant="outline">
            <Link to={`/admin/payments/${payment.id}/receipt`}>View receipt</Link>
          </Button>
          {canRefund && (
            <Button asChild>
              <Link to={`/admin/payments/${payment.id}/refund`}>Record refund</Link>
            </Button>
          )}
        </div>
      </div>
      <Card>
        <CardHeader>
          <CardTitle>Payment details</CardTitle>
        </CardHeader>
        <CardContent className="grid gap-3 md:grid-cols-2">
          <Info label="Member" value={`${payment.memberName} · ${payment.memberCode}`} />
          <Info label="Plan" value={payment.planName} />
          <Info label="Method" value={formatPaymentMethod(payment.method)} />
          <Info label="Paid at" value={new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })} />
          <Info label="Reference" value={payment.transactionReference} />
          <Info label="Recorded by" value={payment.recordedByUserName} />
          <Info label="Refunded" value={formatInr(payment.refundedAmount)} />
          <Info label="Net amount" value={formatInr(payment.netAmount)} />
          <Info label="Notes" value={payment.notes} />
        </CardContent>
      </Card>
      {payment.reversal && (
        <Card>
          <CardHeader>
            <CardTitle>Reversal</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-3 md:grid-cols-2">
            <Info label="Reason" value={payment.reversal.reason} />
            <Info label="Reversed by" value={payment.reversal.reversedByUserName} />
            <Info label="Reversed at" value={new Date(payment.reversal.reversedAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })} />
          </CardContent>
        </Card>
      )}
      <Card>
        <CardHeader>
          <CardTitle>Refunds</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {refunds.length === 0 && <p className="text-sm text-muted-foreground">No refunds recorded.</p>}
          {refunds.map((refund) => (
            <div key={refund.id} className="rounded-lg border px-3 py-2">
              <p className="text-sm font-medium">{formatInr(refund.amount)} · {formatPaymentMethod(refund.method)}</p>
              <p className="text-xs text-muted-foreground">{refund.reason}</p>
            </div>
          ))}
        </CardContent>
      </Card>
      {canReverse && (
        <Card>
          <CardHeader>
            <CardTitle>Reverse payment</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <div className="space-y-2">
              <Label htmlFor="reason">Reason</Label>
              <Input id="reason" value={reason} onChange={(event) => setReason(event.target.value)} />
            </div>
            {!confirmReverse ? (
              <Button type="button" variant="outline" onClick={() => setConfirmReverse(true)}>Reverse payment</Button>
            ) : (
              <div className="flex gap-2">
                <Button
                  type="button"
                  onClick={() =>
                    void reversePayment(payment.id, reason)
                      .then(() => load(payment.id))
                      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The payment could not be reversed.'))
                  }
                >
                  Confirm reversal
                </Button>
                <Button type="button" variant="outline" onClick={() => setConfirmReverse(false)}>Cancel</Button>
              </div>
            )}
          </CardContent>
        </Card>
      )}
    </div>
  )
}

function Info({ label, value }: { label: string; value?: string | null }) {
  return (
    <div>
      <p className="text-xs text-muted-foreground">{label}</p>
      <p className="text-sm font-medium">{value || '—'}</p>
    </div>
  )
}
