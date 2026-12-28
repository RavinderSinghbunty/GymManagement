import { useEffect, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { getMembershipPlan, updateMembershipPlan, type MembershipPlan } from '@/api/memberships'
import { PlanForm } from '@/components/plans/PlanForm'

export function PlanEditPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const [plan, setPlan] = useState<MembershipPlan | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!id) return
    getMembershipPlan(id)
      .then(setPlan)
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The plan could not be loaded.'))
  }, [id])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!plan || !id) return <p className="text-sm text-muted-foreground">Loading plan...</p>

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Edit membership plan</h2>
        <p className="text-sm text-muted-foreground">Existing subscriptions keep their original price and duration.</p>
      </div>
      <PlanForm
        initial={plan}
        submitLabel="Save changes"
        onSubmit={async (payload) => {
          await updateMembershipPlan(id, payload)
          navigate('/admin/plans')
        }}
      />
    </div>
  )
}
