import { useEffect, useState, type FormEvent } from 'react'
import { useSearchParams } from 'react-router'
import { gymToday } from '@/api/memberships'
import { listMembers, type MemberListItem } from '@/api/members'
import {
  assignWorkoutPlan,
  endWorkoutAssignment,
  getMemberWorkoutHistory,
  listWorkoutPlans,
  type MemberWorkoutAssignmentHistory,
  type WorkoutPlanListItem,
} from '@/api/workouts'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { ApiError } from '@/api/client'
import { Button } from '@/components/ui/button'
import { EmptyState, ErrorState, LoadingState, SuccessState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { PageHeader } from '@/components/ui/page-header'
import { StatusBadge } from '@/components/ui/status-badge'
import { Textarea } from '@/components/ui/textarea'
import { collectApiFieldErrors, FieldError, ValidationSummary } from '@/lib/form-errors'

export function WorkoutAssignmentPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [memberSearch, setMemberSearch] = useState('')
  const [members, setMembers] = useState<MemberListItem[]>([])
  const [plans, setPlans] = useState<WorkoutPlanListItem[]>([])
  const [selectedMember, setSelectedMember] = useState<MemberListItem | null>(null)
  const [history, setHistory] = useState<MemberWorkoutAssignmentHistory | null>(null)
  const [planId, setPlanId] = useState('')
  const [startDate, setStartDate] = useState(gymToday())
  const [plannedEndDate, setPlannedEndDate] = useState('')
  const [notes, setNotes] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({})
  const [success, setSuccess] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const debouncedSearch = useDebouncedValue(memberSearch)
  const memberId = searchParams.get('memberId')

  useEffect(() => {
    Promise.all([
      listMembers({ search: debouncedSearch, accountStatus: 'Active', page: 1, pageSize: 10 }),
      listWorkoutPlans({ status: 'Active', page: 1, pageSize: 50 }),
    ])
      .then(([memberResult, planResult]) => {
        setMembers(memberResult.items)
        setPlans(planResult.items)
        setPlanId((current) => current || planResult.items[0]?.id || '')
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Assignment details could not be loaded.'))
      .finally(() => setLoading(false))
  }, [debouncedSearch])

  useEffect(() => {
    if (!memberId) return
    const match = members.find((member) => member.id === memberId)
    if (match) setSelectedMember(match)
    getMemberWorkoutHistory(memberId)
      .then(setHistory)
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Assignment history could not be loaded.'))
  }, [memberId, members])

  async function selectMember(member: MemberListItem) {
    setSelectedMember(member)
    setSearchParams({ memberId: member.id })
    setHistory(await getMemberWorkoutHistory(member.id))
    setError(null)
    setFieldErrors({})
    setSuccess(null)
  }

  async function onAssign(event: FormEvent) {
    event.preventDefault()
    if (!selectedMember || saving) return
    const nextErrors: Record<string, string> = {}
    if (selectedMember.accountStatus !== 'Active') nextErrors.memberId = 'Only active members can receive a workout plan.'
    if (!planId) nextErrors.workoutPlanId = 'Select an active workout plan.'
    if (!startDate) nextErrors.startDate = 'Choose a start date.'
    if (plannedEndDate && startDate && plannedEndDate < startDate) {
      nextErrors.plannedEndDate = 'Planned end date cannot be before the start date.'
    }
    if (notes.trim().length > 400) nextErrors.notes = 'Notes cannot exceed 400 characters.'
    setFieldErrors(nextErrors)
    setError(null)
    setSuccess(null)
    if (Object.keys(nextErrors).length > 0) return
    if (history?.current && !window.confirm(`${selectedMember.fullName} already has an active plan. Replace it and keep the previous assignment in history?`)) {
      return
    }
    setSaving(true)
    try {
      await assignWorkoutPlan({
        memberId: selectedMember.id,
        workoutPlanId: planId,
        startDate,
        plannedEndDate: plannedEndDate || undefined,
        notes: notes || undefined,
        replaceExisting: Boolean(history?.current),
      })
      setHistory(await getMemberWorkoutHistory(selectedMember.id))
      setFieldErrors({})
      setSuccess('Workout plan assigned. The member will follow this version independently.')
    } catch (cause) {
      const apiErrors = collectApiFieldErrors(cause)
      setFieldErrors(apiErrors)
      setError(cause instanceof ApiError || cause instanceof Error ? cause.message : 'The workout plan could not be assigned.')
    } finally {
      setSaving(false)
    }
  }

  async function onEnd() {
    if (!history?.current || !selectedMember) return
    if (!window.confirm(`End the current workout assignment for ${selectedMember.fullName}? History will be kept.`)) return
    try {
      await endWorkoutAssignment(history.current.id)
      setHistory(await getMemberWorkoutHistory(selectedMember.id))
      setSuccess('The assignment was ended. Previous records were kept.')
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The assignment could not be ended.')
    }
  }

  if (loading) return <LoadingState message="Loading member assignments..." />

  return (
    <div className="space-y-4">
      <PageHeader
        title="Member assignments"
        description="Assign an active workout plan version to a member. Members cannot assign plans themselves."
      />
      <p className="rounded-xl border border-border bg-card px-3 py-3 text-sm text-muted-foreground">
        Use appropriate technique and seek qualified guidance where necessary. This is not a medical prescription.
      </p>
      <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.2fr)]">
        <section className="space-y-3 rounded-2xl border border-border bg-card p-4">
          <Label htmlFor="memberSearch">Search members</Label>
          <Input id="memberSearch" placeholder="Name or member code" value={memberSearch} onChange={(event) => setMemberSearch(event.target.value)} />
          {members.length === 0 && <EmptyState message="No active members match this search." />}
          <div className="space-y-2">
            {members.map((member) => (
              <button
                key={member.id}
                type="button"
                className={`flex min-h-12 w-full items-center justify-between rounded-xl border px-3 py-3 text-left ${selectedMember?.id === member.id ? 'border-primary bg-primary text-primary-foreground' : 'border-border'}`}
                onClick={() => void selectMember(member)}
              >
                <span>
                  <span className="block font-medium">{member.fullName}</span>
                  <span className="text-xs opacity-80">{member.memberCode}</span>
                </span>
              </button>
            ))}
          </div>
        </section>
        <section className="space-y-4">
          {!selectedMember && <EmptyState message="Select a member to view the current plan and assignment history." />}
          {selectedMember && (
            <>
              <div className="rounded-2xl border border-border bg-card p-4">
                <p className="text-sm text-muted-foreground">{selectedMember.memberCode}</p>
                <h3 className="text-xl font-semibold">{selectedMember.fullName}</h3>
                {history?.current ? (
                  <div className="mt-3 space-y-2">
                    <StatusBadge status="Active" />
                    <p className="font-medium">{history.current.planName}</p>
                    <p className="text-sm text-muted-foreground">Version {history.current.versionNumber} · starts {history.current.startDate}</p>
                    <Button type="button" variant="outline" onClick={() => void onEnd()}>End assignment</Button>
                  </div>
                ) : (
                  <p className="mt-3 text-sm text-muted-foreground">No current workout plan is assigned.</p>
                )}
              </div>
              <form className="grid gap-4 rounded-2xl border border-border bg-card p-4" onSubmit={(event) => void onAssign(event)}>
                <div className="space-y-2">
                  <Label htmlFor="planId">Active workout plan</Label>
                  <select id="planId" className="native-select" value={planId} aria-invalid={Boolean(fieldErrors.workoutPlanId)} onChange={(event) => setPlanId(event.target.value)}>
                    {plans.length === 0 && <option value="">No active workout plans</option>}
                    {plans.map((plan) => (
                      <option key={plan.id} value={plan.id}>
                        {plan.name} · v{plan.currentVersionNumber}
                      </option>
                    ))}
                  </select>
                  <FieldError message={fieldErrors.workoutPlanId} />
                </div>
                <div className="grid gap-4 md:grid-cols-2">
                  <div className="space-y-2">
                    <Label htmlFor="startDate">Start date</Label>
                    <Input id="startDate" type="date" value={startDate} aria-invalid={Boolean(fieldErrors.startDate)} onChange={(event) => setStartDate(event.target.value)} />
                    <FieldError message={fieldErrors.startDate} />
                  </div>
                  <div className="space-y-2">
                    <Label htmlFor="plannedEndDate">Planned end date</Label>
                    <Input id="plannedEndDate" type="date" value={plannedEndDate} aria-invalid={Boolean(fieldErrors.plannedEndDate)} onChange={(event) => setPlannedEndDate(event.target.value)} />
                    <FieldError message={fieldErrors.plannedEndDate} />
                  </div>
                </div>
                <div className="space-y-2">
                  <Label htmlFor="notes">Administrator notes</Label>
                  <Textarea id="notes" value={notes} aria-invalid={Boolean(fieldErrors.notes)} onChange={(event) => setNotes(event.target.value)} />
                  <FieldError message={fieldErrors.notes} />
                </div>
                <FieldError message={fieldErrors.memberId} />
                <ValidationSummary errors={fieldErrors} />
                {error && <ErrorState message={error} />}
                {success && <SuccessState message={success} />}
                <FormActions>
                  <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={saving}>
                    {saving ? 'Assigning...' : history?.current ? 'Replace assignment' : 'Assign plan'}
                  </Button>
                </FormActions>
              </form>
              <div className="space-y-2 rounded-2xl border border-border bg-card p-4">
                <h3 className="font-semibold">Assignment history</h3>
                {(history?.history.length ?? 0) === 0 && <p className="text-sm text-muted-foreground">No previous assignments.</p>}
                {history?.history.map((item) => (
                  <div key={item.id} className="rounded-xl border border-border p-3">
                    <div className="flex items-center justify-between gap-2">
                      <p className="font-medium">{item.planName}</p>
                      <StatusBadge status={item.status} />
                    </div>
                    <p className="text-sm text-muted-foreground">Version {item.versionNumber} · {item.startDate}{item.plannedEndDate ? ` to ${item.plannedEndDate}` : ''}</p>
                  </div>
                ))}
              </div>
            </>
          )}
        </section>
      </div>
    </div>
  )
}
