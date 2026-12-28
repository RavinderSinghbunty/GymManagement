import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { formatInr } from '@/api/memberships'
import { getPayment, recordRefund, type Payment, type PaymentMethod } from '@/api/payments'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'

export function RefundPaymentPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const [payment, setPayment] = useState<Payment | null>(null)
  const [amount, setAmount] = useState('')
  const [method, setMethod] = useState<PaymentMethod>('Cash')
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    if (!id) return
    getPayment(id)
      .then((result) => {
        setPayment(result)
        setAmount(result.netAmount.toFixed(2))
        setMethod(result.method)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The payment could not be loaded.'))
  }, [id])

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (!id || submitting) return
    if (!amount || Number(amount) <= 0) {
      setError('Enter a refund amount greater than zero.')
      return
    }
    if (!reason.trim()) {
      setError('Enter a refund reason.')
      return
    }
    if (!window.confirm('Record this refund?')) return
    setSubmitting(true)
    setError(null)
    try {
      await recordRefund(id, { amount: Number(amount), method, reason })
      navigate(`/admin/payments/${id}`)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The refund could not be recorded.')
    } finally {
      setSubmitting(false)
    }
  }

  if (!payment || !id) return <p className="text-sm text-muted-foreground">{error ?? 'Loading payment...'}</p>

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Record refund</h2>
        <p className="text-sm text-muted-foreground">
          {payment.receiptNumber} · Refundable {formatInr(payment.netAmount)}
        </p>
      </div>
      <form className="grid max-w-xl gap-4" onSubmit={(event) => void onSubmit(event)}>
        <div className="space-y-2">
          <Label htmlFor="amount">Refund amount (INR)</Label>
          <Input id="amount" type="number" inputMode="decimal" min="0.01" step="0.01" value={amount} onChange={(event) => setAmount(event.target.value)} required />
        </div>
        <div className="space-y-2">
          <Label htmlFor="method">Refund method</Label>
          <select id="method" className="native-select" value={method} onChange={(event) => setMethod(event.target.value as PaymentMethod)}>
            <option value="Cash">Cash</option>
            <option value="Upi">UPI</option>
            <option value="BankTransfer">Bank Transfer</option>
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="reason">Reason</Label>
          <Textarea id="reason" value={reason} onChange={(event) => setReason(event.target.value)} required />
        </div>
        {error && <ErrorState message={error} />}
        <FormActions>
          <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={submitting}>{submitting ? 'Saving...' : 'Save refund'}</Button>
          <Button asChild type="button" variant="outline" className="w-full sm:w-auto">
            <Link to={`/admin/payments/${id}`}>Cancel</Link>
          </Button>
        </FormActions>
      </form>
    </div>
  )
}
