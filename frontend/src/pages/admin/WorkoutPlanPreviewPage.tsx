import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import {
  activateWorkoutPlan,
  createWorkoutPlanVersion,
  deactivateWorkoutPlan,
  formatExerciseTarget,
  formatWorkoutLabel,
  getWorkoutPlan,
  getWorkoutPlanVersion,
  type WorkoutPlanDetails,
  type WorkoutPlanVersion,
} from '@/api/workouts'
import { Button } from '@/components/ui/button'
import { ErrorState, LoadingState } from '@/components/ui/feedback'
import { PageHeader } from '@/components/ui/page-header'
import { StatusBadge } from '@/components/ui/status-badge'

export function WorkoutPlanPreviewPage() {
  const { id } = useParams()
  const [plan, setPlan] = useState<WorkoutPlanDetails | null>(null)
  const [version, setVersion] = useState<WorkoutPlanVersion | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function load(planId: string, versionId?: string) {
    const details = await getWorkoutPlan(planId)
    setPlan(details)
    if (versionId) {
      setVersion(await getWorkoutPlanVersion(planId, versionId))
    } else {
      setVersion(details.version)
    }
  }

  useEffect(() => {
    if (!id) return
    load(id).catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The workout plan could not be loaded.'))
  }, [id])

  if (error) return <ErrorState message={error} />
  if (!plan || !version || !id) return <LoadingState message="Loading workout plan..." />

  return (
    <div className="space-y-4">
      <PageHeader
        title={plan.name}
        description={version.description || 'Weekly self-guided workout plan.'}
        actions={
          <>
            <Button asChild variant="outline" className="w-full sm:w-auto">
              <Link to="/admin/workout-plans">Back to plans</Link>
            </Button>
            <Button asChild className="w-full sm:w-auto">
              <Link to={`/admin/workout-plans/${plan.id}/edit`}>Edit plan</Link>
            </Button>
          </>
        }
      />
      <div className="flex flex-wrap gap-2">
        <StatusBadge status={plan.status} />
        <StatusBadge status={`Version ${version.versionNumber}`} />
        <StatusBadge status={version.status} />
      </div>
      <p className="text-sm text-muted-foreground">
        {formatWorkoutLabel(version.objective)} · {version.difficulty} · {version.durationWeeks} weeks · {version.weeklyFrequency} days per week
      </p>
      <p className="rounded-xl border border-border bg-card px-3 py-3 text-sm text-muted-foreground">
        Use appropriate technique and seek qualified guidance where necessary. Rest days are a normal part of the programme.
      </p>
      <div className="flex flex-wrap gap-2">
        {plan.versions.map((item) => (
          <Button
            key={item.id}
            type="button"
            variant={item.id === version.id ? 'default' : 'outline'}
            onClick={() => void load(plan.id, item.id).catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Version could not be loaded.'))}
          >
            v{item.versionNumber} · {item.status}
          </Button>
        ))}
      </div>
      <div className="grid gap-3 lg:grid-cols-2">
        {version.days.map((day) => (
          <article key={day.dayNumber} className="rounded-2xl border border-border bg-card p-4">
            <p className="text-sm text-muted-foreground">{day.weekday}</p>
            <h3 className="text-lg font-semibold">{day.dayType === 'Rest' ? 'Rest day' : day.title}</h3>
            {day.description && <p className="text-sm text-muted-foreground">{day.description}</p>}
            {day.dayType === 'Rest' ? (
              <p className="mt-2 text-sm">Recovery day. No exercises scheduled.</p>
            ) : (
              <ol className="mt-3 space-y-2">
                {day.exercises.map((exercise) => (
                  <li key={exercise.id ?? exercise.displayOrder} className="rounded-xl border border-border p-3">
                    <p className="font-medium">{exercise.displayOrder}. {exercise.exerciseName}</p>
                    <p className="text-sm text-muted-foreground">{formatExerciseTarget(exercise)} · rest {exercise.restSeconds}s</p>
                    {exercise.weightGuidance && <p className="text-sm">Weight: {exercise.weightGuidance}</p>}
                    <p className="text-sm">{exercise.exerciseInstructions || exercise.instructions}</p>
                    {exercise.safetyNotes && <p className="text-sm text-muted-foreground">{exercise.safetyNotes}</p>}
                    {!exercise.exerciseIsActive && <p className="text-sm text-destructive">This exercise is now inactive, but the historical plan still shows it.</p>}
                  </li>
                ))}
              </ol>
            )}
          </article>
        ))}
      </div>
      <div className="flex flex-col gap-2 sm:flex-row">
        {plan.draftVersionId && (
          <Button
            type="button"
            onClick={() => {
              if (!window.confirm('Activate this draft version? New assignments will use it. Existing assignments keep their original version.')) return
              void activateWorkoutPlan(plan.id)
                .then(() => load(plan.id))
                .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The plan could not be activated.'))
            }}
          >
            Activate draft
          </Button>
        )}
        {plan.status === 'Active' && (
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              if (!window.confirm('Deactivate this plan? Existing member assignments will stay in place.')) return
              void deactivateWorkoutPlan(plan.id)
                .then(() => load(plan.id))
                .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The plan could not be deactivated.'))
            }}
          >
            Deactivate plan
          </Button>
        )}
        {!plan.draftVersionId && plan.status !== 'Draft' && (
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              void createWorkoutPlanVersion(plan.id)
                .then((details) => {
                  setPlan(details)
                  setVersion(details.version)
                })
                .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'A new version could not be created.'))
            }}
          >
            Create new version
          </Button>
        )}
      </div>
    </div>
  )
}
