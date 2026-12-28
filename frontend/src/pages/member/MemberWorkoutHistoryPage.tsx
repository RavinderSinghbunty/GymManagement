import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatDuration, getWorkoutHistory, type WorkoutHistoryItem } from '@/api/memberWorkouts'
import type { PagedResult } from '@/api/members'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function MemberWorkoutHistoryPage() {
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [page, setPage] = useState(1)
  const [data, setData] = useState<PagedResult<WorkoutHistoryItem> | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  async function load(nextPage = page) {
    setLoading(true)
    setError(null)
    try {
      setData(
        await getWorkoutHistory({
          from: from || undefined,
          to: to || undefined,
          page: nextPage,
          pageSize: 10,
        }),
      )
      setPage(nextPage)
    } catch (cause) {
      setData(null)
      setError(cause instanceof Error ? cause.message : 'Workout history could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load(1)
    // Initial load only.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  if (loading && !data) return <LoadingState message="Loading workout history..." />

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Workout history</h2>
        <p className="text-sm text-muted-foreground">Review previous sessions without changing them.</p>
      </div>
      <Card>
        <CardHeader>
          <CardTitle>Filter by date</CardTitle>
        </CardHeader>
        <CardContent className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1">
            <Label htmlFor="history-from">From</Label>
            <Input id="history-from" type="date" className="h-12" value={from} onChange={(event) => setFrom(event.target.value)} />
          </div>
          <div className="space-y-1">
            <Label htmlFor="history-to">To</Label>
            <Input id="history-to" type="date" className="h-12" value={to} onChange={(event) => setTo(event.target.value)} />
          </div>
          <Button type="button" className="sm:col-span-2" onClick={() => void load(1)}>
            Apply filters
          </Button>
        </CardContent>
      </Card>
      {error && (
        <div className="space-y-3">
          <ErrorState message={error} />
          <Button type="button" onClick={() => void load(page)}>
            Retry
          </Button>
        </div>
      )}
      {data && data.items.length === 0 && <EmptyState message="No workouts recorded yet." />}
      {data?.items.map((item) => (
        <Card key={item.id}>
          <CardHeader>
            <CardTitle>{item.workoutTitle}</CardTitle>
            <CardDescription>
              {item.workoutDate} · {item.planName} v{item.versionNumber} · {item.displayStatus}
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-3 text-sm">
            <p>
              {item.completedExerciseCount} exercises · {item.completedSetCount} sets · {formatDuration(item.durationSeconds)}
            </p>
            <Button asChild variant="outline" className="w-full">
              <Link to={`/member/workout/history/${item.id}`}>Open session</Link>
            </Button>
          </CardContent>
        </Card>
      ))}
      {data && data.totalPages > 1 && (
        <div className="grid grid-cols-2 gap-2">
          <Button type="button" variant="outline" disabled={page <= 1} onClick={() => void load(page - 1)}>
            Previous
          </Button>
          <Button type="button" variant="outline" disabled={page >= data.totalPages} onClick={() => void load(page + 1)}>
            Next
          </Button>
        </div>
      )}
      <Button asChild variant="outline" className="w-full">
        <Link to="/member/workout">Back to My Workout</Link>
      </Button>
    </div>
  )
}
