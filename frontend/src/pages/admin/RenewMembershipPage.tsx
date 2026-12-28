import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import {
  formatDuration,
  formatInr,
  getSubscription,
  gymToday,
  listMembershipPlans,
  renewSubscription,
  type MemberSubscription,
  type MembershipPlan,
} from '@/api/memberships'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function RenewMembershipPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const [subscription, setSubscription] = useState<MemberSubscription | null>(null)
  const [plans, setPlans] = useState<MembershipPlan[]>([])
  const [planId, setPlanId] = useState('')
  const [startDate, setStartDate] = useState(gymToday())
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    if (!id) return
    Promise.all([getSubscription(id), listMembershipPlans({ status: 'Active', page: 1, pageSize: 100 })])
      .then(([details, planResult]) => {
        setSubscription(details)
        setPlans(planResult.items)
        setPlanId(planResult.items.find((plan) => plan.id === details.membershipPlanId)?.id ?? planResult.items[0]?.id ?? '')
        setStartDate(details.status === 'Expired' ? gymToday() : details.endDate)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Renewal form could not be loaded.'))
  }, [id])

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (!id || submitting) return
    setSubmitting(true)
    setError(null)
    try {
      const created = await renewSubscription(id, {
        membershipPlanId: planId,
        startDate: subscription?.status === 'Expired' ? startDate : undefined,
      })
      navigate(`/admin/subscriptions/${created.id}`)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The subscription could not be renewed.')
    } finally {
      setSubmitting(false)
    }
  }

  if (!subscription || !id) return <p className="text-sm text-muted-foreground">{error ?? 'Loading...'}</p>

  const lockedStart = subscription.status === 'Active' || subscription.status === 'Scheduled'

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Renew membership</h2>
        <p className="text-sm text-muted-foreground">
          {subscription.memberName} · current plan {subscription.planName} ends {subscription.endDate}
        </p>
      </div>
      <form className="grid max-w-xl gap-4" onSubmit={(event) => void onSubmit(event)}>
        <div className="space-y-2">
          <Label htmlFor="plan">Active plan</Label>
          <select
            id="plan"
            className="native-select"
            value={planId}
            onChange={(event) => setPlanId(event.target.value)}
            required
          >
            {plans.map((plan) => (
              <option key={plan.id} value={plan.id}>
                {plan.name} · {formatDuration(plan.durationValue, plan.durationUnit)} · {formatInr(plan.price)}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="startDate">Start date</Label>
          <Input
            id="startDate"
            type="date"
            value={lockedStart ? nextDay(subscription.endDate) : startDate}
            onChange={(event) => setStartDate(event.target.value)}
            disabled={lockedStart}
            required
          />
          {lockedStart && (
            <p className="text-xs text-muted-foreground">Advance renewal starts the day after the current subscription ends.</p>
          )}
        </div>
        {error && <ErrorState message={error} />}
        <FormActions>
          <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={submitting || !planId}>
            {submitting ? 'Renewing...' : 'Renew membership'}
          </Button>
          <Button asChild type="button" variant="outline" className="w-full sm:w-auto">
            <Link to={`/admin/subscriptions/${id}`}>Cancel</Link>
          </Button>
        </FormActions>
      </form>
    </div>
  )
}

function nextDay(value: string) {
  const date = new Date(`${value}T00:00:00`)
  date.setDate(date.getDate() + 1)
  return date.toLocaleDateString('en-CA')
}
