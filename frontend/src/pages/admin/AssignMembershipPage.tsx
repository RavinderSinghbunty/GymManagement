import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { getMember, type MemberDetails } from '@/api/members'
import {
  assignSubscription,
  formatDuration,
  formatInr,
  gymToday,
  listMembershipPlans,
  type MembershipPlan,
} from '@/api/memberships'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function AssignMembershipPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const [member, setMember] = useState<MemberDetails | null>(null)
  const [plans, setPlans] = useState<MembershipPlan[]>([])
  const [planId, setPlanId] = useState('')
  const [startDate, setStartDate] = useState(gymToday())
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    if (!id) return
    Promise.all([getMember(id), listMembershipPlans({ status: 'Active', page: 1, pageSize: 100 })])
      .then(([details, planResult]) => {
        setMember(details)
        setPlans(planResult.items)
        setPlanId(planResult.items[0]?.id ?? '')
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Membership form could not be loaded.'))
  }, [id])

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (!id || submitting) return
    setSubmitting(true)
    setError(null)
    try {
      const created = await assignSubscription(id, { membershipPlanId: planId, startDate })
      navigate(`/admin/subscriptions/${created.id}`)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The subscription could not be assigned.')
    } finally {
      setSubmitting(false)
    }
  }

  const selectedPlan = plans.find((plan) => plan.id === planId)

  if (!member || !id) return <p className="text-sm text-muted-foreground">{error ?? 'Loading...'}</p>

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Assign membership</h2>
        <p className="text-sm text-muted-foreground">
          {member.fullName} · {member.memberCode}
        </p>
      </div>
      {member.accountStatus !== 'Active' && (
        <p className="text-sm text-destructive">Reactivate this member before assigning a subscription.</p>
      )}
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
            {plans.length === 0 && <option value="">No active plans available</option>}
            {plans.map((plan) => (
              <option key={plan.id} value={plan.id}>
                {plan.name} · {formatDuration(plan.durationValue, plan.durationUnit)} · {formatInr(plan.price)}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="startDate">Start date</Label>
          <Input id="startDate" type="date" value={startDate} onChange={(event) => setStartDate(event.target.value)} required />
        </div>
        {selectedPlan && (
          <p className="text-sm text-muted-foreground">
            Agreed price {formatInr(selectedPlan.price)} for {formatDuration(selectedPlan.durationValue, selectedPlan.durationUnit)}.
            Payment collection will be added later.
          </p>
        )}
        {error && <ErrorState message={error} />}
        <FormActions>
          <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={submitting || !planId || member.accountStatus !== 'Active'}>
            {submitting ? 'Assigning...' : 'Assign membership'}
          </Button>
          <Button asChild type="button" variant="outline" className="w-full sm:w-auto">
            <Link to={`/admin/members/${id}`}>Cancel</Link>
          </Button>
        </FormActions>
      </form>
    </div>
  )
}
