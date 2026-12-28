import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import {
  activateWorkoutPlan,
  createWorkoutPlan,
  createWorkoutPlanVersion,
  difficultyLevels,
  emptyWorkoutDays,
  formatExerciseTarget,
  formatWorkoutLabel,
  getWorkoutPlan,
  listExercises,
  updateWorkoutPlan,
  weekdays,
  workoutObjectives,
  type DifficultyLevel,
  type Exercise,
  type ExerciseTargetType,
  type WorkoutDay,
  type WorkoutDayExercise,
  type WorkoutObjective,
  type WorkoutPlanDetails,
  type WorkoutPlanUpsertRequest,
} from '@/api/workouts'
import { ApiError } from '@/api/client'
import { Button } from '@/components/ui/button'
import { EmptyState, ErrorState, LoadingState, SuccessState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { PageHeader } from '@/components/ui/page-header'
import { Textarea } from '@/components/ui/textarea'
import { StatusBadge } from '@/components/ui/status-badge'
import { collectApiFieldErrors, FieldError, ValidationSummary } from '@/lib/form-errors'

const safetyReminder = 'Use appropriate technique and seek qualified guidance where necessary. Rest days are a normal part of training. Stop if you feel pain.'

export function WorkoutPlanBuilderPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const isNew = !id
  const [plan, setPlan] = useState<WorkoutPlanDetails | null>(null)
  const [form, setForm] = useState<WorkoutPlanUpsertRequest>({
    name: '',
    description: '',
    objective: 'GeneralFitness',
    difficulty: 'Beginner',
    durationWeeks: 4,
    weeklyFrequency: 3,
    days: emptyWorkoutDays(),
  })
  const [selectedDay, setSelectedDay] = useState(1)
  const [exerciseSearch, setExerciseSearch] = useState('')
  const [library, setLibrary] = useState<Exercise[]>([])
  const [error, setError] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({})
  const [success, setSuccess] = useState<string | null>(null)
  const [loading, setLoading] = useState(!isNew)
  const [saving, setSaving] = useState(false)
  const [needsVersion, setNeedsVersion] = useState(false)

  useEffect(() => {
    listExercises({ isActive: 'true', page: 1, pageSize: 50, search: exerciseSearch || undefined })
      .then((result) => setLibrary(result.items))
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Exercises could not be loaded.'))
  }, [exerciseSearch])

  useEffect(() => {
    if (!id) return
    getWorkoutPlan(id)
      .then(async (details) => {
        applyPlan(details)
        setNeedsVersion(!details.draftVersionId && details.status !== 'Draft')
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The workout plan could not be loaded.'))
      .finally(() => setLoading(false))
  }, [id])

  function applyPlan(details: WorkoutPlanDetails) {
    setPlan(details)
    setForm({
      name: details.version.name,
      description: details.version.description ?? '',
      objective: details.version.objective,
      difficulty: details.version.difficulty,
      durationWeeks: details.version.durationWeeks,
      weeklyFrequency: details.version.weeklyFrequency,
      days: weekdays.map((weekday, index) => {
        const existing = details.version.days.find((day) => day.dayNumber === index + 1)
        return existing
          ? { ...existing, weekday, exercises: existing.exercises.map((exercise, order) => ({ ...exercise, displayOrder: order + 1 })) }
          : { dayNumber: index + 1, weekday, title: 'Rest', dayType: 'Rest', exercises: [] }
      }),
    })
  }

  const currentDay = form.days.find((day) => day.dayNumber === selectedDay) ?? form.days[0]

  function updateDay(dayNumber: number, updater: (day: WorkoutDay) => WorkoutDay) {
    setForm((current) => ({
      ...current,
      days: current.days.map((day) => (day.dayNumber === dayNumber ? updater(day) : day)),
    }))
  }

  function addExercise(exercise: Exercise) {
    if (!currentDay || currentDay.dayType !== 'Training') return
    updateDay(currentDay.dayNumber, (day) => ({
      ...day,
      exercises: [
        ...day.exercises,
        {
          exerciseId: exercise.id,
          exerciseName: exercise.name,
          displayOrder: day.exercises.length + 1,
          sets: 3,
          targetType: 'Repetitions',
          targetRepetitions: 12,
          restSeconds: 60,
        },
      ],
    }))
  }

  function moveExercise(index: number, direction: -1 | 1) {
    if (!currentDay) return
    const nextIndex = index + direction
    if (nextIndex < 0 || nextIndex >= currentDay.exercises.length) return
    updateDay(currentDay.dayNumber, (day) => {
      const exercises = [...day.exercises]
      const [moved] = exercises.splice(index, 1)
      exercises.splice(nextIndex, 0, moved)
      return { ...day, exercises: exercises.map((exercise, order) => ({ ...exercise, displayOrder: order + 1 })) }
    })
  }

  function applyClientErrors(requireComplete: boolean) {
    const nextErrors = collectPlanErrors(form, requireComplete)
    setFieldErrors(nextErrors)
    setError(null)
    setSuccess(null)
    return Object.keys(nextErrors).length === 0
  }

  function applyServerFailure(cause: unknown, fallback: string) {
    const apiErrors = collectApiFieldErrors(cause)
    setFieldErrors(apiErrors)
    setError(cause instanceof ApiError || cause instanceof Error ? cause.message : fallback)
  }

  async function saveDraft() {
    if (!applyClientErrors(false)) return
    setSaving(true)
    try {
      const saved = isNew ? await createWorkoutPlan(form) : await updateWorkoutPlan(id!, form)
      applyPlan(saved)
      setFieldErrors({})
      setSuccess('Draft saved.')
      if (isNew) navigate(`/admin/workout-plans/${saved.id}/edit`, { replace: true })
    } catch (cause) {
      applyServerFailure(cause, 'The draft could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  async function saveAndActivate() {
    if (!applyClientErrors(true)) return
    setSaving(true)
    try {
      const saved = isNew ? await createWorkoutPlan(form) : await updateWorkoutPlan(id!, form)
      const activated = await activateWorkoutPlan(saved.id)
      applyPlan(activated)
      setFieldErrors({})
      setSuccess(`Plan activated as version ${activated.currentVersionNumber}.`)
      navigate(`/admin/workout-plans/${activated.id}`)
    } catch (cause) {
      applyServerFailure(cause, 'The plan could not be activated.')
    } finally {
      setSaving(false)
    }
  }

  if (loading) return <LoadingState message="Loading workout plan..." />

  if (needsVersion && plan) {
    return (
      <div className="space-y-4">
        <PageHeader
          title={`Edit ${plan.name}`}
          description="This plan already has a published version. Create a new draft before changing it so existing member assignments stay unchanged."
        />
        {error && <ErrorState message={error} />}
        <Button
          type="button"
          onClick={() => {
            void createWorkoutPlanVersion(plan.id)
              .then((details) => {
                applyPlan(details)
                setNeedsVersion(false)
                setSuccess('A new draft version was created. Existing member assignments keep their original plan.')
              })
              .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'A new version could not be created.'))
          }}
        >
          Create new version
        </Button>
      </div>
    )
  }

  return (
    <div className="space-y-5">
      <PageHeader
        title={isNew ? 'Create workout plan' : `Edit ${plan?.name ?? 'workout plan'}`}
        description="Set the weekly schedule, add exercises from the library, then save a draft or activate the plan."
        actions={
          plan && (
            <Button asChild variant="outline" className="w-full sm:w-auto">
              <Link to={`/admin/workout-plans/${plan.id}`}>Preview</Link>
            </Button>
          )
        }
      />
      {plan && (
        <div className="flex flex-wrap gap-2">
          <StatusBadge status={plan.status} />
          <StatusBadge status={`Version ${plan.currentVersionNumber}`} />
          {plan.draftVersionId && <StatusBadge status="Draft revision" />}
        </div>
      )}
      <p className="rounded-xl border border-border bg-card px-3 py-3 text-sm text-muted-foreground">{safetyReminder}</p>

      <section className="grid gap-4 rounded-2xl border border-border bg-card p-4 lg:grid-cols-2">
        <div className="space-y-2 lg:col-span-2">
          <Label htmlFor="planName">Plan name</Label>
          <Input id="planName" value={form.name} aria-invalid={Boolean(fieldErrors.name)} onChange={(event) => setForm((current) => ({ ...current, name: event.target.value }))} />
          <FieldError message={fieldErrors.name} />
        </div>
        <div className="space-y-2 lg:col-span-2">
          <Label htmlFor="planDescription">Description</Label>
          <Textarea id="planDescription" value={form.description} aria-invalid={Boolean(fieldErrors.description)} onChange={(event) => setForm((current) => ({ ...current, description: event.target.value }))} />
          <FieldError message={fieldErrors.description} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="objective">Objective</Label>
          <select id="objective" className="native-select" value={form.objective} onChange={(event) => setForm((current) => ({ ...current, objective: event.target.value as WorkoutObjective }))}>
            {workoutObjectives.map((item) => (
              <option key={item} value={item}>{formatWorkoutLabel(item)}</option>
            ))}
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="difficulty">Difficulty</Label>
          <select id="difficulty" className="native-select" value={form.difficulty} onChange={(event) => setForm((current) => ({ ...current, difficulty: event.target.value as DifficultyLevel }))}>
            {difficultyLevels.map((item) => (
              <option key={item} value={item}>{item}</option>
            ))}
          </select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="durationWeeks">Recommended duration (weeks)</Label>
          <Input id="durationWeeks" type="number" min={1} max={52} value={form.durationWeeks} aria-invalid={Boolean(fieldErrors.durationWeeks)} onChange={(event) => setForm((current) => ({ ...current, durationWeeks: Number(event.target.value) }))} />
          <FieldError message={fieldErrors.durationWeeks} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="weeklyFrequency">Recommended weekly frequency</Label>
          <Input id="weeklyFrequency" type="number" min={1} max={7} value={form.weeklyFrequency} aria-invalid={Boolean(fieldErrors.weeklyFrequency)} onChange={(event) => setForm((current) => ({ ...current, weeklyFrequency: Number(event.target.value) }))} />
          <FieldError message={fieldErrors.weeklyFrequency} />
        </div>
      </section>

      <section className="space-y-3">
        <h3 className="text-lg font-semibold">Weekly schedule</h3>
        <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-7">
          {form.days.map((day) => (
            <button
              key={day.dayNumber}
              type="button"
              className={`min-h-12 rounded-xl border px-3 py-3 text-left text-sm ${selectedDay === day.dayNumber ? 'border-primary bg-primary text-primary-foreground' : 'border-border bg-card'}`}
              onClick={() => setSelectedDay(day.dayNumber)}
            >
              <span className="block font-semibold">{day.weekday ?? weekdays[day.dayNumber - 1]}</span>
              <span className="block text-xs opacity-80">{day.dayType === 'Rest' ? 'Rest' : day.title}</span>
              {dayHasErrors(fieldErrors, day.dayNumber) && <span className="mt-1 block text-xs text-destructive">Needs attention</span>}
            </button>
          ))}
        </div>
      </section>

      {currentDay && (
        <section className="space-y-4 rounded-2xl border border-border bg-card p-4">
          <div className="grid gap-4 md:grid-cols-2">
            <div className="space-y-2">
              <Label htmlFor="dayType">Workout type</Label>
              <select
                id="dayType"
                className="native-select"
                value={currentDay.dayType}
                onChange={(event) =>
                  updateDay(currentDay.dayNumber, (day) => ({
                    ...day,
                    dayType: event.target.value as WorkoutDay['dayType'],
                    title: event.target.value === 'Rest' ? 'Rest' : day.title === 'Rest' ? day.weekday ?? 'Training' : day.title,
                    exercises: event.target.value === 'Rest' ? [] : day.exercises,
                  }))
                }
              >
                <option value="Training">Training</option>
                <option value="Rest">Rest</option>
              </select>
            </div>
            <div className="space-y-2">
              <Label htmlFor="dayTitle">Workout title</Label>
              <Input id="dayTitle" value={currentDay.title} aria-invalid={Boolean(fieldErrors[`days.${currentDay.dayNumber}.title`])} onChange={(event) => updateDay(currentDay.dayNumber, (day) => ({ ...day, title: event.target.value }))} />
              <FieldError message={fieldErrors[`days.${currentDay.dayNumber}.title`]} />
            </div>
            <div className="space-y-2 md:col-span-2">
              <Label htmlFor="dayDescription">Day description</Label>
              <Textarea id="dayDescription" value={currentDay.description ?? ''} aria-invalid={Boolean(fieldErrors[`days.${currentDay.dayNumber}.description`])} onChange={(event) => updateDay(currentDay.dayNumber, (day) => ({ ...day, description: event.target.value }))} />
              <FieldError message={fieldErrors[`days.${currentDay.dayNumber}.description`]} />
            </div>
          </div>
          <FieldError message={fieldErrors.days ?? fieldErrors[`days.${currentDay.dayNumber}.exercises`]} />

          {currentDay.dayType === 'Rest' ? (
            <EmptyState message="This is a rest day. Rest days cannot contain exercises." />
          ) : (
            <>
              <div className="space-y-3">
                {currentDay.exercises.length === 0 && <EmptyState message="Add at least one exercise from the library for this training day." />}
                {currentDay.exercises.map((exercise, index) => (
                  <article key={`${exercise.exerciseId}-${exercise.displayOrder}`} className="space-y-3 rounded-xl border border-border p-3">
                    <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
                      <p className="font-semibold">{index + 1}. {exercise.exerciseName ?? 'Exercise'}</p>
                      <div className="flex flex-wrap gap-2">
                        <Button type="button" variant="outline" onClick={() => moveExercise(index, -1)}>Up</Button>
                        <Button type="button" variant="outline" onClick={() => moveExercise(index, 1)}>Down</Button>
                        <Button
                          type="button"
                          variant="outline"
                          onClick={() =>
                            updateDay(currentDay.dayNumber, (day) => ({
                              ...day,
                              exercises: day.exercises.filter((_, itemIndex) => itemIndex !== index).map((item, order) => ({ ...item, displayOrder: order + 1 })),
                            }))
                          }
                        >
                          Remove
                        </Button>
                      </div>
                    </div>
                    <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
                      <NumberField label="Sets" value={exercise.sets} error={fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.sets`]} onChange={(value) => updateExercise(currentDay.dayNumber, index, { sets: value })} />
                      <div className="space-y-2">
                        <Label>Target</Label>
                        <select
                          className="native-select"
                          value={exercise.targetType}
                          onChange={(event) =>
                            updateExercise(currentDay.dayNumber, index, {
                              targetType: event.target.value as ExerciseTargetType,
                              targetRepetitions: event.target.value === 'Repetitions' ? exercise.targetRepetitions ?? 12 : null,
                              targetDurationSeconds: event.target.value === 'Duration' ? exercise.targetDurationSeconds ?? 30 : null,
                            })
                          }
                        >
                          <option value="Repetitions">Repetitions</option>
                          <option value="Duration">Duration</option>
                        </select>
                      </div>
                      {exercise.targetType === 'Repetitions' ? (
                        <NumberField label="Repetitions" value={exercise.targetRepetitions ?? 12} error={fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.targetRepetitions`]} onChange={(value) => updateExercise(currentDay.dayNumber, index, { targetRepetitions: value })} />
                      ) : (
                        <NumberField label="Duration (seconds)" value={exercise.targetDurationSeconds ?? 30} error={fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.targetDurationSeconds`]} onChange={(value) => updateExercise(currentDay.dayNumber, index, { targetDurationSeconds: value })} />
                      )}
                      <NumberField label="Rest (seconds)" value={exercise.restSeconds} error={fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.restSeconds`]} onChange={(value) => updateExercise(currentDay.dayNumber, index, { restSeconds: value })} />
                    </div>
                    <div className="grid gap-3 md:grid-cols-2">
                      <div className="space-y-2">
                        <Label>Weight guidance</Label>
                        <Input value={exercise.weightGuidance ?? ''} aria-invalid={Boolean(fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.weightGuidance`])} onChange={(event) => updateExercise(currentDay.dayNumber, index, { weightGuidance: event.target.value })} />
                        <FieldError message={fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.weightGuidance`]} />
                      </div>
                      <div className="space-y-2">
                        <Label>Exercise instructions</Label>
                        <Input value={exercise.exerciseInstructions ?? ''} aria-invalid={Boolean(fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.instructions`])} onChange={(event) => updateExercise(currentDay.dayNumber, index, { exerciseInstructions: event.target.value })} />
                        <FieldError message={fieldErrors[`days.${currentDay.dayNumber}.exercises.${index}.instructions`]} />
                      </div>
                    </div>
                  </article>
                ))}
              </div>
              <div className="space-y-3">
                <Label htmlFor="exerciseSearch">Add exercise from library</Label>
                <Input id="exerciseSearch" placeholder="Search active exercises" value={exerciseSearch} onChange={(event) => setExerciseSearch(event.target.value)} />
                <div className="grid gap-2 md:grid-cols-2">
                  {library.map((exercise) => (
                    <button
                      key={exercise.id}
                      type="button"
                      className="min-h-12 rounded-xl border border-border px-3 py-3 text-left text-sm hover:border-primary"
                      onClick={() => addExercise(exercise)}
                    >
                      <span className="block font-medium">{exercise.name}</span>
                      <span className="text-xs text-muted-foreground">{formatWorkoutLabel(exercise.primaryMuscleGroup)} · {exercise.difficulty}</span>
                    </button>
                  ))}
                </div>
              </div>
            </>
          )}
        </section>
      )}

      <section className="space-y-3 rounded-2xl border border-border bg-card p-4">
        <h3 className="text-lg font-semibold">Review and preview</h3>
        {form.days.map((day) => (
          <div key={day.dayNumber} className="rounded-xl border border-border p-3">
            <p className="font-medium">{day.weekday ?? weekdays[day.dayNumber - 1]} · {day.dayType === 'Rest' ? 'Rest' : day.title}</p>
            {day.dayType === 'Training' &&
              day.exercises.map((exercise) => (
                <p key={`${day.dayNumber}-${exercise.displayOrder}`} className="text-sm text-muted-foreground">
                  {exercise.displayOrder}. {exercise.exerciseName} · {formatExerciseTarget(exercise)} · rest {exercise.restSeconds}s
                </p>
              ))}
          </div>
        ))}
      </section>

      <ValidationSummary errors={fieldErrors} />
      {error && <ErrorState message={error} />}
      {success && <SuccessState message={success} />}

      <FormActions>
        <Button type="button" size="lg" className="w-full sm:w-auto" disabled={saving} onClick={() => void saveDraft()}>
          {saving ? 'Saving...' : 'Save draft'}
        </Button>
        <Button type="button" size="lg" variant="outline" className="w-full sm:w-auto" disabled={saving} onClick={() => void saveAndActivate()}>
          Activate plan
        </Button>
      </FormActions>
    </div>
  )

  function updateExercise(dayNumber: number, index: number, patch: Partial<WorkoutDayExercise>) {
    updateDay(dayNumber, (day) => ({
      ...day,
      exercises: day.exercises.map((exercise, itemIndex) => (itemIndex === index ? { ...exercise, ...patch } : exercise)),
    }))
  }
}

function NumberField({
  label,
  value,
  error,
  onChange,
}: {
  label: string
  value: number
  error?: string
  onChange: (value: number) => void
}) {
  return (
    <div className="space-y-2">
      <Label>{label}</Label>
      <Input type="number" value={value} aria-invalid={Boolean(error)} onChange={(event) => onChange(Number(event.target.value))} />
      <FieldError message={error} />
    </div>
  )
}

function dayHasErrors(errors: Record<string, string>, dayNumber: number) {
  return Object.keys(errors).some((key) => key === 'days' || key.startsWith(`days.${dayNumber}.`))
}

function collectPlanErrors(form: WorkoutPlanUpsertRequest, requireComplete: boolean) {
  const errors: Record<string, string> = {}
  const name = form.name.trim()
  if (name.length < 2 || name.length > 120) errors.name = 'Plan name must be between 2 and 120 characters.'
  if ((form.description ?? '').trim().length > 500) errors.description = 'Description cannot exceed 500 characters.'
  if (form.durationWeeks < 1 || form.durationWeeks > 52) errors.durationWeeks = 'Duration must be between 1 and 52 weeks.'
  if (form.weeklyFrequency < 1 || form.weeklyFrequency > 7) errors.weeklyFrequency = 'Weekly frequency must be between 1 and 7.'
  if (requireComplete && form.days.every((day) => day.dayType !== 'Training')) {
    errors.days = 'A complete plan must include at least one training day.'
  }

  for (const day of form.days) {
    const weekday = day.weekday ?? weekdays[day.dayNumber - 1]
    if (!day.title.trim() || day.title.trim().length > 80) {
      errors[`days.${day.dayNumber}.title`] = `${weekday} needs a workout title of up to 80 characters.`
    }
    if ((day.description ?? '').trim().length > 400) {
      errors[`days.${day.dayNumber}.description`] = `${weekday} description cannot exceed 400 characters.`
    }
    if (day.dayType === 'Rest' && day.exercises.length > 0) {
      errors[`days.${day.dayNumber}.exercises`] = `${weekday} is a rest day and cannot contain exercises.`
    }
    if (requireComplete && day.dayType === 'Training' && day.exercises.length === 0) {
      errors[`days.${day.dayNumber}.exercises`] = `${weekday} is a training day and needs at least one exercise.`
    }
    day.exercises.forEach((exercise, index) => {
      const prefix = `days.${day.dayNumber}.exercises.${index}`
      if (exercise.sets < 1 || exercise.sets > 20) errors[`${prefix}.sets`] = 'Sets must be between 1 and 20.'
      if (exercise.targetType === 'Repetitions' && ((exercise.targetRepetitions ?? 0) < 1 || (exercise.targetRepetitions ?? 0) > 200)) {
        errors[`${prefix}.targetRepetitions`] = 'Repetitions must be between 1 and 200.'
      }
      if (exercise.targetType === 'Duration' && ((exercise.targetDurationSeconds ?? 0) < 5 || (exercise.targetDurationSeconds ?? 0) > 7200)) {
        errors[`${prefix}.targetDurationSeconds`] = 'Duration must be between 5 and 7200 seconds.'
      }
      if (exercise.restSeconds < 0 || exercise.restSeconds > 600) errors[`${prefix}.restSeconds`] = 'Rest must be between 0 and 600 seconds.'
      if ((exercise.weightGuidance ?? '').trim().length > 120) errors[`${prefix}.weightGuidance`] = 'Weight guidance cannot exceed 120 characters.'
      if ((exercise.exerciseInstructions ?? '').trim().length > 500) errors[`${prefix}.instructions`] = 'Exercise instructions cannot exceed 500 characters.'
    })
  }

  return errors
}
