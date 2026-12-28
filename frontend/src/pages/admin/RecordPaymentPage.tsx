import { useEffect, useMemo, useState, type FormEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { formatInr } from '@/api/memberships'
import { getSubscriptionPayments, recordPayment, type PaymentMethod, type SubscriptionFeeSummary } from '@/api/payments'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'

export function RecordPaymentPage() {
  const [params] = useSearchParams()
  const navigate = useNavigate()
  const subscriptionId = params.get('subscriptionId') ?? ''
  const idempotencyKey = useMemo(() => crypto.randomUUID(), [])
  const [summary, setSummary] = useState<SubscriptionFeeSummary | null>(null)
  const [amount, setAmount] = useState('')
  const [method, setMethod] = useState<PaymentMethod>('Cash')
  const [reference, setReference] = useState('')
  const [notes, setNotes] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    if (!subscriptionId) return
    getSubscriptionPayments(subscriptionId)
      .then((result) => {
        setSummary(result.summary)
        setAmount(result.summary.outstandingAmount.toFixed(2))
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The subscription could not be loaded.'))
  }, [subscriptionId])

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (!subscriptionId || submitting) return
    if (!amount || Number(amount) <= 0) {
      setError('Enter a payment amount greater than zero.')
      return
    }
    setSubmitting(true)
    setError(null)
    try {
      const payment = await recordPayment(subscriptionId, {
        amount: Number(amount),
        method,
        transactionReference: reference || undefined,
        notes: notes || undefined,
        idempotencyKey,
      })
      navigate(`/admin/payments/${payment.id}/receipt`)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The payment could not be recorded.')
    } finally {
      setSubmitting(false)
    }
  }

  if (!subscriptionId) return <p className="text-sm text-destructive">Select a subscription before recording a payment.</p>
  if (!summary) return <p className="text-sm text-muted-foreground">{error ?? 'Loading subscription fee...'}</p>

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Record payment</h2>
        <p className="text-sm text-muted-foreground">
          {summary.memberName} · {summary.planName} · Outstanding {formatInr(summary.outstandingAmount)}
        </p>
      </div>
      <form className="grid max-w-xl gap-4" onSubmit={(event) => void onSubmit(event)}>
        <div className="space-y-2">
          <Label htmlFor="amount">Amount (INR)</Label>
          <Input id="amount" type="number" inputMode="decimal" min="0.01" step="0.01" value={amount} onChange={(event) => setAmount(event.target.value)} required />
        </div>
        <div className="space-y-2">
          <Label htmlFor="method">Payment method</Label>
          <select id="method" className="native-select" value={method} onChange={(event) => setMethod(event.target.value as PaymentMethod)}>
            <option value="Cash">Cash</option>
            <option value="Upi">UPI</option>
            <option value="BankTransfer">Bank Transfer</option>
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="reference">Transaction reference</Label>
          <Input id="reference" value={reference} onChange={(event) => setReference(event.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="notes">Notes</Label>
          <Textarea id="notes" value={notes} onChange={(event) => setNotes(event.target.value)} />
        </div>
        {error && <ErrorState message={error} />}
        <FormActions>
          <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={submitting || !summary.canRecordPayment}>{submitting ? 'Saving...' : 'Save payment'}</Button>
          <Button asChild type="button" variant="outline" className="w-full sm:w-auto">
            <Link to={`/admin/members/${summary.memberId}`}>Cancel</Link>
          </Button>
        </FormActions>
      </form>
    </div>
  )
}
