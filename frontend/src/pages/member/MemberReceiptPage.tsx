import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { formatInr } from '@/api/memberships'
import { formatPaymentMethod } from '@/api/payments'
import { getMemberReceipt } from '@/api/memberPortal'
import type { PaymentReceipt } from '@/api/payments'
import { Button } from '@/components/ui/button'

export function MemberReceiptPage() {
  const { id } = useParams()
  const [receipt, setReceipt] = useState<PaymentReceipt | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!id) return
    getMemberReceipt(id)
      .then(setReceipt)
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The receipt could not be loaded.'))
  }, [id])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!receipt || !id) return <p className="text-sm text-muted-foreground">Loading receipt...</p>

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap gap-2 print:hidden">
        <Button type="button" onClick={() => window.print()}>
          Print receipt
        </Button>
        <Button asChild variant="outline">
          <Link to="/member/payments">Back to payments</Link>
        </Button>
      </div>
      <div className="mx-auto max-w-xl rounded-xl border border-neutral-200 bg-white p-6 text-neutral-900 print:border-0 print:p-0">
        <p className="text-sm text-neutral-500">{receipt.gymName}</p>
        <h2 className="mt-1 text-2xl font-semibold">Payment receipt</h2>
        {receipt.isReversed && <p className="mt-2 text-sm text-red-700">This payment has been reversed.</p>}
        <dl className="mt-6 grid gap-3">
          <Row label="Receipt number" value={receipt.receiptNumber} />
          <Row label="Member" value={receipt.memberName} />
          <Row label="Member code" value={receipt.memberCode} />
          <Row label="Plan" value={receipt.planName} />
          <Row label="Subscription period" value={`${receipt.subscriptionStartDate} to ${receipt.subscriptionEndDate}`} />
          <Row label="Amount" value={formatInr(receipt.amount)} />
          <Row label="Method" value={formatPaymentMethod(receipt.method)} />
          <Row label="Payment date" value={new Date(receipt.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })} />
          <Row label="Transaction reference" value={receipt.transactionReference} />
          <Row label="Outstanding after payment" value={formatInr(receipt.outstandingBalanceAfterPayment)} />
        </dl>
      </div>
    </div>
  )
}

function Row({ label, value }: { label: string; value?: string | null }) {
  return (
    <div className="flex items-start justify-between gap-4 border-b pb-2">
      <dt className="text-sm text-neutral-500">{label}</dt>
      <dd className="text-sm font-medium text-neutral-900">{value || '—'}</dd>
    </div>
  )
}
