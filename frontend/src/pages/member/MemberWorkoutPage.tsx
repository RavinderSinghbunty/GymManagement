import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { formatDuration, getTodayWorkout, startWorkoutSession, type MemberTodayWorkout } from '@/api/memberWorkouts'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'

export function MemberWorkoutPage() {
  const navigate = useNavigate()
  const [workout, setWorkout] = useState<MemberTodayWorkout | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [starting, setStarting] = useState(false)

  async function load() {
    setLoading(true)
    setError(null)
    try {
      setWorkout(await getTodayWorkout())
    } catch (cause) {
      setWorkout(null)
      setError(cause instanceof Error ? cause.message : 'Today\'s workout could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load()
  }, [])

  async function start() {
    setStarting(true)
    setError(null)
    try {
      const session = await startWorkoutSession(crypto.randomUUID())
      navigate(`/member/workout/session/${session.id}`)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The workout could not be started.')
    } finally {
      setStarting(false)
    }
  }

  if (loading) return <LoadingState message="Loading today's workout..." />
  if (error && !workout) {
    return (
      <div className="space-y-3">
        <ErrorState message={error} />
        <p className="text-sm text-muted-foreground">Check your connection, then retry. Progress already saved on the server is not lost.</p>
        <Button type="button" onClick={() => void load()}>
          Retry
        </Button>
      </div>
    )
  }
  if (!workout) return <EmptyState message="You don't have an active workout plan yet." />

  return (
    <div className="space-y-4">
      <div className="flex items-start justify-between gap-3">
        <div>
          <p className="text-xs font-medium tracking-[0.18em] text-primary uppercase">{workout.weekday}</p>
          <h2 className="text-2xl font-semibold">My Workout</h2>
        </div>
        <Button asChild variant="outline">
          <Link to="/member/workout/history">History</Link>
        </Button>
      </div>

      {error && <ErrorState message={error} />}

      {(workout.state === 'NoAssignment' || workout.state === 'AssignmentEnded' || workout.state === 'Expired' || workout.state === 'NotStarted') && (
        <Card>
          <CardHeader>
            <CardTitle>{workout.state === 'NoAssignment' ? 'No workout plan' : 'Workout unavailable'}</CardTitle>
            <CardDescription>{workout.message}</CardDescription>
          </CardHeader>
          <CardContent>
            <Button asChild variant="outline" className="w-full">
              <Link to="/member/workout/history">View previous workouts</Link>
            </Button>
          </CardContent>
        </Card>
      )}

      {workout.state === 'RestDay' && (
        <Card>
          <CardHeader>
            <CardTitle>Recovery day</CardTitle>
            <CardDescription>{workout.message}</CardDescription>
          </CardHeader>
          <CardContent className="space-y-2 text-sm text-muted-foreground">
            <p>{workout.planName} · Version {workout.versionNumber}</p>
            <p>Use today to recover, hydrate and prepare for the next training session.</p>
          </CardContent>
        </Card>
      )}

      {workout.state === 'InProgress' && workout.activeSession && (
        <Card>
          <CardHeader>
            <CardTitle>Workout in progress</CardTitle>
            <CardDescription>{workout.message}</CardDescription>
          </CardHeader>
          <CardContent className="space-y-3">
            <p className="font-medium">{workout.activeSession.workoutTitle}</p>
            <p className="text-sm text-muted-foreground">
              {workout.activeSession.completedExerciseCount} completed · {workout.activeSession.incompleteExerciseCount} remaining
            </p>
            <Button asChild className="w-full" size="lg">
              <Link to={`/member/workout/session/${workout.activeSession.id}`}>Resume workout</Link>
            </Button>
          </CardContent>
        </Card>
      )}

      {workout.state === 'CompletedToday' && workout.completedSession && (
        <Card>
          <CardHeader>
            <CardTitle>Workout completed</CardTitle>
            <CardDescription>{workout.message}</CardDescription>
          </CardHeader>
          <CardContent className="space-y-3">
            <p className="font-medium">{workout.completedSession.workoutTitle}</p>
            <p className="text-sm text-muted-foreground">
              {workout.completedSession.completedExerciseCount} exercises · {workout.completedSession.completedSetCount} sets ·{' '}
              {formatDuration(workout.completedSession.durationSeconds)}
            </p>
            <Button asChild variant="outline" className="w-full">
              <Link to={`/member/workout/history/${workout.completedSession.id}`}>View summary</Link>
            </Button>
          </CardContent>
        </Card>
      )}

      {workout.state === 'TrainingDay' && workout.today && (
        <>
          <Card>
            <CardHeader>
              <CardTitle>{workout.today.title}</CardTitle>
              <CardDescription>
                {workout.planName} · Version {workout.versionNumber} · {workout.exerciseCount} exercises
                {workout.estimatedDurationSeconds ? ` · about ${formatDuration(workout.estimatedDurationSeconds)}` : ''}
              </CardDescription>
            </CardHeader>
            <CardContent className="space-y-3">
              <p className="text-sm text-muted-foreground">{workout.safetyReminder}</p>
              <Button className="w-full" size="lg" type="button" disabled={starting || !workout.canStart} onClick={() => void start()}>
                {starting ? 'Starting...' : 'Start Workout'}
              </Button>
            </CardContent>
          </Card>
          <div className="space-y-3">
            {workout.today.exercises.map((exercise) => (
              <Card key={exercise.id ?? `${exercise.exerciseId}-${exercise.displayOrder}`}>
                <CardHeader>
                  <CardTitle>{exercise.exerciseName}</CardTitle>
                  <CardDescription>
                    {exercise.sets} sets ·{' '}
                    {exercise.targetType === 'Duration'
                      ? `${exercise.targetDurationSeconds}s`
                      : `${exercise.targetRepetitions} reps`}{' '}
                    · {exercise.restSeconds}s rest
                  </CardDescription>
                </CardHeader>
                <CardContent className="space-y-2 text-sm">
                  <p>{exercise.exerciseInstructions || exercise.instructions}</p>
                  {exercise.safetyNotes && <p className="text-muted-foreground">{exercise.safetyNotes}</p>}
                  {(exercise.imageUrl || exercise.videoUrl) && (
                    <div className="flex flex-wrap gap-2">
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
                </CardContent>
              </Card>
            ))}
          </div>
        </>
      )}
    </div>
  )
}
