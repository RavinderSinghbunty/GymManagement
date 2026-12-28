import { useNavigate } from 'react-router'
import { createMembershipPlan } from '@/api/memberships'
import { PlanForm } from '@/components/plans/PlanForm'

export function PlanCreatePage() {
  const navigate = useNavigate()

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Add membership plan</h2>
        <p className="text-sm text-muted-foreground">Only active plans can be assigned to new subscriptions.</p>
      </div>
      <PlanForm
        submitLabel="Create plan"
        onSubmit={async (payload) => {
          await createMembershipPlan(payload)
          navigate('/admin/plans')
        }}
      />
    </div>
  )
}
