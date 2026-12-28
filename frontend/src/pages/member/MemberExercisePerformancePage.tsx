import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { ApiError } from '@/api/client'
import {
  formatGymDate,
  formatHighlight,
  getPerformanceExercises,
  targetTypeLabel,
  type WorkoutPerformanceExerciseListItem,
} from '@/api/performance'
import type { PagedResult } from '@/api/members'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'

export function MemberExercisePerformancePage() {
  const [page, setPage] = useState(1)
  const [data, setData] = useState<PagedResult<WorkoutPerformanceExerciseListItem> | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [expired, setExpired] = useState(false)
  const [loading, setLoading] = useState(true)

  async function load(nextPage = page) {
    setLoading(true)
    setError(null)
    setExpired(false)
    try {
      setData(await getPerformanceExercises(nextPage, 20))
      setPage(nextPage)
    } catch (cause) {
      setData(null)
      if (cause instanceof ApiError && cause.status === 401) {
        setExpired(true)
        setError('This device session has expired. Activate this phone again to view exercise history.')
        return
      }
      setError(cause instanceof Error ? cause.message : 'Exercise history could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load(1)
    // Initial load only.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  if (loading && !data) return <LoadingState message="Loading exercise history..." />

  return (
    <div className="space-y-4">
      <div>
        <p className="text-xs font-medium tracking-[0.18em] text-primary uppercase">Progress</p>
        <h2 className="text-2xl font-semibold">Exercise history</h2>
        <p className="text-sm text-muted-foreground">Choose an exercise to review recorded sets from completed workouts.</p>
      </div>
      {error && (
        <div className="space-y-3">
          <ErrorState message={error} />
          {expired ? (
            <Button asChild className="w-full">
              <Link to="/member/attendance">Activate this phone</Link>
            </Button>
          ) : (
            <Button type="button" onClick={() => void load(page)}>
              Retry
            </Button>
          )}
        </div>
      )}
      {data && data.items.length === 0 && (
        <EmptyState message="No qualifying exercise performance yet. Finish a complete workout to see history here." />
      )}
      {data?.items.map((exercise) => (
        <Card key={exercise.exerciseId}>
          <CardHeader>
            <CardTitle>{exercise.displayName}</CardTitle>
            <CardDescription>Last performed {formatGymDate(exercise.lastPerformedDate)}</CardDescription>
          </CardHeader>
          <CardContent className="space-y-3">
            <div className="flex flex-wrap gap-2">
              {exercise.availableTargetTypes.map((targetType) => (
                <span key={targetType} className="rounded-full border border-primary/40 px-3 py-1 text-xs text-primary">
                  {targetTypeLabel(targetType)}
                </span>
              ))}
            </div>
            {exercise.lastHighlight && <p className="text-sm">{formatHighlight(exercise.lastHighlight)}</p>}
            <Button asChild className="w-full">
              <Link to={`/member/progress/exercises/${exercise.exerciseId}`}>Open history</Link>
            </Button>
          </CardContent>
        </Card>
      ))}
      {data && data.totalPages > 1 && (
        <div className="grid grid-cols-2 gap-2">
          <Button type="button" variant="outline" disabled={page <= 1 || loading} onClick={() => void load(page - 1)}>
            Previous
          </Button>
          <Button type="button" variant="outline" disabled={page >= data.totalPages || loading} onClick={() => void load(page + 1)}>
            Next
          </Button>
        </div>
      )}
      <Button asChild variant="outline" className="w-full">
        <Link to="/member/progress">Back to Progress</Link>
      </Button>
    </div>
  )
}
