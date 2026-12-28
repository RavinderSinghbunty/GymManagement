import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { ApiError } from '@/api/client'
import {
  formatGymDate,
  formatHighlight,
  formatRecordValue,
  getPerformanceSummary,
  recordTitle,
  targetTypeLabel,
  type WorkoutPerformanceSummary,
} from '@/api/performance'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'

export function PerformanceSummaryCard() {
  const [summary, setSummary] = useState<WorkoutPerformanceSummary | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [expired, setExpired] = useState(false)

  async function load() {
    setError(null)
    setExpired(false)
    try {
      setSummary(await getPerformanceSummary())
    } catch (cause) {
      setSummary(null)
      if (cause instanceof ApiError && cause.status === 401) {
        setExpired(true)
        setError('This device session has expired. Activate this phone again to view performance history.')
        return
      }
      setError(cause instanceof Error ? cause.message : 'Performance history could not be loaded.')
    }
  }

  useEffect(() => {
    void load()
  }, [])

  const recentExercises = summary?.recentlyPerformedExercises.slice(0, 2) ?? []
  const featuredRecord = summary?.personalRecords[0]

  return (
    <Card>
      <CardHeader>
        <CardTitle>Performance</CardTitle>
        <CardDescription>A short snapshot of recorded exercise history.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        {!summary && !error && <LoadingState message="Loading recent performance..." />}
        {error && (
          <div className="space-y-3">
            <ErrorState message={error} />
            {expired ? (
              <Button asChild className="w-full">
                <Link to="/member/attendance">Activate this phone</Link>
              </Button>
            ) : (
              <Button type="button" variant="outline" className="w-full" onClick={() => void load()}>
                Retry
              </Button>
            )}
          </div>
        )}
        {summary && recentExercises.length === 0 && (
          <EmptyState message="Complete a workout to start building exercise performance history." />
        )}
        {summary && recentExercises.length > 0 && (
          <div className="space-y-3">
            {recentExercises.map((exercise) => (
              <Link
                key={exercise.exerciseId}
                to={`/member/progress/exercises/${exercise.exerciseId}`}
                className="block rounded-xl border border-border px-3 py-3"
              >
                <p className="font-medium">{exercise.displayName}</p>
                <p className="text-sm text-muted-foreground">
                  Last performed {formatGymDate(exercise.lastPerformedDate)}
                  {exercise.availableTargetTypes.length > 0
                    ? ` · ${exercise.availableTargetTypes.map(targetTypeLabel).join(' · ')}`
                    : ''}
                </p>
                {exercise.lastHighlight && <p className="mt-1 text-sm">{formatHighlight(exercise.lastHighlight)}</p>}
              </Link>
            ))}
            {featuredRecord && (
              <div className="rounded-xl border border-border px-3 py-3">
                <p className="text-sm text-muted-foreground">{recordTitle(featuredRecord.measurementType)}</p>
                <p className="font-medium">
                  {featuredRecord.exerciseName} · {formatRecordValue(featuredRecord)}
                </p>
                <p className="text-xs text-muted-foreground">
                  {targetTypeLabel(featuredRecord.targetType)} · {formatGymDate(featuredRecord.workoutDate)}
                </p>
              </div>
            )}
          </div>
        )}
        <Button asChild className="w-full">
          <Link to="/member/progress/exercises">Explore exercise history</Link>
        </Button>
      </CardContent>
    </Card>
  )
}
