import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import {
  abandonWorkoutSession,
  completeWorkoutExercise,
  finishWorkoutSession,
  formatDuration,
  getWorkoutSession,
  recordWorkoutSet,
  skipWorkoutExercise,
  type WorkoutSession,
  type WorkoutSessionExercise,
} from '@/api/memberWorkouts'
import { RestTimer } from '@/components/member/RestTimer'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ErrorState, LoadingState, SuccessState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

type DraftSet = {
  actualRepetitions: number
  actualDurationSeconds: number
  weightKg: string
}

export function MemberWorkoutSessionPage({ readOnly = false }: { readOnly?: boolean }) {
  const { sessionId } = useParams()
  const navigate = useNavigate()
  const [session, setSession] = useState<WorkoutSession | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [saveStatus, setSaveStatus] = useState('Saved')
  const [loading, setLoading] = useState(true)
  const [exerciseIndex, setExerciseIndex] = useState(0)
  const [drafts, setDrafts] = useState<Record<string, DraftSet>>({})
  const [notes, setNotes] = useState('')
  const [busy, setBusy] = useState(false)

  async function load() {
    if (!sessionId) return
    setLoading(true)
    setError(null)
    try {
      const next = await getWorkoutSession(sessionId)
      setSession(next)
      const pending = next.exercises.findIndex((exercise) => exercise.status === 'Pending')
      setExerciseIndex(pending >= 0 ? pending : 0)
      setSaveStatus('Saved on the server')
    } catch (cause) {
      setSession(null)
      setError(cause instanceof Error ? cause.message : 'This workout could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load()
    // Load the requested session once.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sessionId])

  const exercise = session?.exercises[exerciseIndex]
  const completed = session?.status === 'Completed'
  const abandoned = session?.status === 'Abandoned'
  const mutable = Boolean(session && session.status === 'InProgress' && !readOnly)

  const progress = useMemo(() => {
    if (!session || session.exercises.length === 0) return 0
    const done = session.exercises.filter((item) => item.status !== 'Pending').length
    return Math.round((done / session.exercises.length) * 100)
  }, [session])

  function draftFor(current: WorkoutSessionExercise, setNumber: number): DraftSet {
    const key = `${current.id}:${setNumber}`
    if (drafts[key]) return drafts[key]
    const saved = current.sets.find((set) => set.setNumber === setNumber)
    return {
      actualRepetitions: saved?.actualRepetitions ?? current.targetRepetitions ?? 0,
      actualDurationSeconds: saved?.actualDurationSeconds ?? current.targetDurationSeconds ?? 0,
      weightKg: saved?.weightKg?.toString() ?? '',
    }
  }

  function updateDraft(current: WorkoutSessionExercise, setNumber: number, patch: Partial<DraftSet>) {
    const key = `${current.id}:${setNumber}`
    setDrafts((existing) => ({ ...existing, [key]: { ...draftFor(current, setNumber), ...patch } }))
    setSaveStatus('Unsaved changes')
  }

  async function saveSet(current: WorkoutSessionExercise, setNumber: number) {
    if (!session || !mutable) return
    const draft = draftFor(current, setNumber)
    const existing = current.sets.find((set) => set.setNumber === setNumber)
    const weight = draft.weightKg.trim() === '' ? undefined : Number(draft.weightKg)
    setBusy(true)
    setError(null)
    setSaveStatus('Saving...')
    try {
      const next = await recordWorkoutSet(session.id, current.id, setNumber, {
        actualRepetitions: current.targetType === 'Repetitions' ? draft.actualRepetitions : undefined,
        actualDurationSeconds: current.targetType === 'Duration' ? draft.actualDurationSeconds : undefined,
        weightKg: weight,
        isCompleted: true,
        expectedUpdatedAtUtc: existing?.updatedAtUtc,
      })
      setSession(next)
      setSaveStatus('Saved on the server')
    } catch (cause) {
      setSaveStatus('Could not save')
      setError(
        cause instanceof Error
          ? `${cause.message} Your entered values are still on this screen. Retry when the connection returns.`
          : 'This set could not be saved. Retry when the connection returns.',
      )
    } finally {
      setBusy(false)
    }
  }

  async function completeExercise(current: WorkoutSessionExercise) {
    if (!session || !mutable) return
    setBusy(true)
    setError(null)
    try {
      const next = await completeWorkoutExercise(session.id, current.id)
      setSession(next)
      const pending = next.exercises.findIndex((item) => item.status === 'Pending')
      if (pending >= 0) setExerciseIndex(pending)
      setSaveStatus('Saved on the server')
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The exercise could not be completed.')
    } finally {
      setBusy(false)
    }
  }

  async function skipExercise(current: WorkoutSessionExercise) {
    if (!session || !mutable) return
    if (!window.confirm('Skip this exercise? It will be recorded as skipped, not completed.')) return
    setBusy(true)
    setError(null)
    try {
      const next = await skipWorkoutExercise(session.id, current.id)
      setSession(next)
      const pending = next.exercises.findIndex((item) => item.status === 'Pending')
      if (pending >= 0) setExerciseIndex(pending)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The exercise could not be skipped.')
    } finally {
      setBusy(false)
    }
  }

  async function finish() {
    if (!session || !mutable) return
    if (session.incompleteExerciseCount > 0 || session.skippedExerciseCount > 0) {
      const confirmed = window.confirm(
        `${session.completedExerciseCount} completed, ${session.skippedExerciseCount} skipped, ${session.incompleteExerciseCount} incomplete. Finish anyway? Incomplete exercises will stay incomplete.`,
      )
      if (!confirmed) return
    }
    setBusy(true)
    setError(null)
    try {
      const next = await finishWorkoutSession(session.id, notes)
      setSession(next)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The workout could not be finished.')
    } finally {
      setBusy(false)
    }
  }

  async function abandon() {
    if (!session || !mutable) return
    if (!window.confirm('Abandon this workout? Your recorded sets will be kept in history.')) return
    setBusy(true)
    try {
      await abandonWorkoutSession(session.id)
      navigate('/member/workout')
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The workout could not be abandoned.')
      setBusy(false)
    }
  }

  if (loading) return <LoadingState message="Loading your workout..." />
  if (error && !session) {
    return (
      <div className="space-y-3">
        <ErrorState message={error} />
        <Button type="button" onClick={() => void load()}>
          Retry
        </Button>
      </div>
    )
  }
  if (!session) return <ErrorState message="This workout could not be found." />

  if (completed || (readOnly && session.status !== 'InProgress')) {
    return <WorkoutSummary session={session} readOnly={readOnly} />
  }

  return (
    <div className="space-y-4">
      <div className="flex items-start justify-between gap-3">
        <div>
          <p className="text-xs font-medium tracking-[0.18em] text-primary uppercase">
            {session.status === 'InProgress' ? 'In progress' : session.displayStatus}
          </p>
          <h2 className="text-2xl font-semibold">{session.workoutTitle}</h2>
          <p className="text-sm text-muted-foreground">
            {session.planName} · Version {session.versionNumber}
          </p>
        </div>
        <p className="text-xs text-muted-foreground" aria-live="polite">
          {saveStatus}
        </p>
      </div>

      {error && <ErrorState message={error} />}

      <div
        className="h-3 overflow-hidden rounded-full bg-muted"
        role="progressbar"
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={progress}
        aria-label="Workout progress"
      >
        <div className="h-full rounded-full bg-primary" style={{ width: `${progress}%` }} />
      </div>

      <div className="flex gap-2 overflow-x-auto pb-1">
        {session.exercises.map((item, index) => (
          <button
            key={item.id}
            type="button"
            className={`min-h-11 shrink-0 rounded-full px-3 text-sm ${
              index === exerciseIndex
                ? 'bg-primary text-primary-foreground'
                : item.status === 'Completed'
                  ? 'border border-primary/40 text-primary'
                  : item.status === 'Skipped'
                    ? 'border border-border text-muted-foreground'
                    : 'border border-border'
            }`}
            onClick={() => setExerciseIndex(index)}
          >
            {index + 1}. {item.exerciseName}
          </button>
        ))}
      </div>

      {exercise && (
        <Card>
          <CardHeader>
            <CardTitle>{exercise.exerciseName}</CardTitle>
            <CardDescription>
              {exercise.targetSets} sets ·{' '}
              {exercise.targetType === 'Duration' ? `${exercise.targetDurationSeconds}s` : `${exercise.targetRepetitions} reps`} ·{' '}
              {exercise.restSeconds}s rest
              {exercise.status !== 'Pending' ? ` · ${exercise.status}` : ''}
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-4">
            <p className="text-sm">{exercise.exerciseInstructions || exercise.instructions}</p>
            {exercise.safetyNotes && <p className="text-sm text-muted-foreground">{exercise.safetyNotes}</p>}
            <p className="text-sm text-muted-foreground">{session.safetyReminder}</p>
            {(exercise.imageUrl || exercise.videoUrl) && (
              <div className="flex flex-wrap gap-3 text-sm">
                {exercise.imageUrl && (
                  <a className="text-primary underline" href={exercise.imageUrl} target="_blank" rel="noreferrer">
                    Demonstration image
                  </a>
                )}
                {exercise.videoUrl && (
                  <a className="text-primary underline" href={exercise.videoUrl} target="_blank" rel="noreferrer">
                    Demonstration video
                  </a>
                )}
              </div>
            )}

            {Array.from({ length: exercise.targetSets }, (_, index) => index + 1).map((setNumber) => {
              const draft = draftFor(exercise, setNumber)
              const saved = exercise.sets.find((set) => set.setNumber === setNumber)
              return (
                <div key={setNumber} className="space-y-3 rounded-xl border border-border p-3">
                  <div className="flex items-center justify-between">
                    <p className="font-medium">Set {setNumber}</p>
                    {saved?.isCompleted && <p className="text-xs text-primary">Saved</p>}
                  </div>
                  {exercise.targetType === 'Repetitions' ? (
                    <Stepper
                      label="Repetitions"
                      value={draft.actualRepetitions}
                      disabled={!mutable || exercise.status !== 'Pending'}
                      onChange={(value) => updateDraft(exercise, setNumber, { actualRepetitions: value })}
                    />
                  ) : (
                    <Stepper
                      label="Duration (seconds)"
                      value={draft.actualDurationSeconds}
                      step={5}
                      disabled={!mutable || exercise.status !== 'Pending'}
                      onChange={(value) => updateDraft(exercise, setNumber, { actualDurationSeconds: value })}
                    />
                  )}
                  <div className="space-y-1">
                    <Label htmlFor={`weight-${exercise.id}-${setNumber}`}>Weight kg (optional)</Label>
                    <Input
                      id={`weight-${exercise.id}-${setNumber}`}
                      inputMode="decimal"
                      className="h-12"
                      value={draft.weightKg}
                      disabled={!mutable || exercise.status !== 'Pending'}
                      onChange={(event) => updateDraft(exercise, setNumber, { weightKg: event.target.value })}
                    />
                  </div>
                  {mutable && exercise.status === 'Pending' && (
                    <Button type="button" className="w-full" disabled={busy} onClick={() => void saveSet(exercise, setNumber)}>
                      Save set {setNumber}
                    </Button>
                  )}
                </div>
              )
            })}

            {mutable && exercise.status === 'Pending' && <RestTimer defaultSeconds={exercise.restSeconds} />}

            {mutable && exercise.status === 'Pending' && (
              <div className="grid gap-2">
                <Button type="button" size="lg" disabled={busy} onClick={() => void completeExercise(exercise)}>
                  Mark exercise complete
                </Button>
                <Button type="button" variant="outline" disabled={busy} onClick={() => void skipExercise(exercise)}>
                  Skip exercise
                </Button>
              </div>
            )}
          </CardContent>
        </Card>
      )}

      <div className="grid grid-cols-2 gap-2">
        <Button type="button" variant="outline" disabled={exerciseIndex === 0} onClick={() => setExerciseIndex((value) => value - 1)}>
          Previous
        </Button>
        <Button
          type="button"
          variant="outline"
          disabled={!session || exerciseIndex >= session.exercises.length - 1}
          onClick={() => setExerciseIndex((value) => value + 1)}
        >
          Next
        </Button>
      </div>

      {mutable && (
        <Card>
          <CardHeader>
            <CardTitle>Finish workout</CardTitle>
            <CardDescription>
              {session.completedExerciseCount} completed · {session.skippedExerciseCount} skipped · {session.incompleteExerciseCount}{' '}
              incomplete
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-3">
            <div className="space-y-1">
              <Label htmlFor="workout-notes">Notes (optional)</Label>
              <Input id="workout-notes" className="h-12" value={notes} onChange={(event) => setNotes(event.target.value)} />
            </div>
            <Button type="button" className="w-full" size="lg" disabled={busy} onClick={() => void finish()}>
              Finish workout
            </Button>
            <Button type="button" variant="ghost" className="w-full" disabled={busy} onClick={() => void abandon()}>
              Abandon workout
            </Button>
          </CardContent>
        </Card>
      )}

      {abandoned && (
        <p className="text-sm text-muted-foreground">This workout was abandoned. Recorded progress is kept in history.</p>
      )}

      <Button asChild variant="outline" className="w-full">
        <Link to="/member/workout">Back to My Workout</Link>
      </Button>
    </div>
  )
}

function Stepper({
  label,
  value,
  onChange,
  disabled,
  step = 1,
}: {
  label: string
  value: number
  onChange: (value: number) => void
  disabled?: boolean
  step?: number
}) {
  return (
    <div className="space-y-1">
      <Label>{label}</Label>
      <div className="grid grid-cols-[3.5rem_1fr_3.5rem] gap-2">
        <Button type="button" variant="outline" disabled={disabled} onClick={() => onChange(Math.max(0, value - step))} aria-label={`Decrease ${label}`}>
          −
        </Button>
        <Input
          className="h-12 text-center text-lg"
          inputMode="numeric"
          value={value}
          disabled={disabled}
          onChange={(event) => onChange(Math.max(0, Number(event.target.value) || 0))}
          aria-label={label}
        />
        <Button type="button" variant="outline" disabled={disabled} onClick={() => onChange(value + step)} aria-label={`Increase ${label}`}>
          +
        </Button>
      </div>
    </div>
  )
}

function WorkoutSummary({ session, readOnly }: { session: WorkoutSession; readOnly: boolean }) {
  return (
    <div className="space-y-4">
      <SuccessState message={session.status === 'Completed' ? 'Workout completed. Great work!' : session.displayStatus} />
      <Card>
        <CardHeader>
          <CardTitle>{session.workoutTitle}</CardTitle>
          <CardDescription>
            {session.planName} · Version {session.versionNumber} · {session.workoutDate}
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-2 text-sm">
          <p>You showed up and put in the effort.</p>
          <p>Consistency is built one workout at a time.</p>
          <p>Status: {session.displayStatus}</p>
          <p>Duration: {formatDuration(session.durationSeconds)}</p>
          <p>
            {session.completedExerciseCount} completed · {session.skippedExerciseCount} skipped · {session.incompleteExerciseCount} incomplete
          </p>
          <p>{session.completedSetCount} sets recorded as complete</p>
          {session.notes && <p>Notes: {session.notes}</p>}
        </CardContent>
      </Card>
      {session.exercises.map((exercise) => (
        <Card key={exercise.id}>
          <CardHeader>
            <CardTitle>{exercise.exerciseName}</CardTitle>
            <CardDescription>
              Target {exercise.targetSets} ×{' '}
              {exercise.targetType === 'Duration' ? `${exercise.targetDurationSeconds}s` : `${exercise.targetRepetitions} reps`} · {exercise.status}
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-1 text-sm">
            {exercise.sets.length === 0 && <p className="text-muted-foreground">No sets recorded.</p>}
            {exercise.sets.map((set) => (
              <p key={set.id}>
                Set {set.setNumber}:{' '}
                {set.targetType === 'Duration' ? `${set.actualDurationSeconds}s` : `${set.actualRepetitions} reps`}
                {set.weightKg != null ? ` · ${set.weightKg} kg` : ''}
              </p>
            ))}
            {exercise.skipReason && <p className="text-muted-foreground">Skipped: {exercise.skipReason}</p>}
            {session.status === 'Completed' && exercise.status === 'Completed' && (
              <Button asChild variant="outline" className="mt-3 w-full">
                <Link to={`/member/progress/exercises/${exercise.exerciseId}`}>View exercise history</Link>
              </Button>
            )}
          </CardContent>
        </Card>
      ))}
      <Button asChild className="w-full">
        <Link to={readOnly ? '/member/workout/history' : '/member/workout'}>{readOnly ? 'Back to history' : 'Back to My Workout'}</Link>
      </Button>
    </div>
  )
}
