import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError } from '@/api/client'
import type { ExerciseTargetType } from '@/api/workouts'
import {
  availableMetrics,
  formatGymDate,
  formatPerformanceSet,
  formatRecordValue,
  getPerformanceExercise,
  metricLabel,
  performanceRanges,
  recordTitle,
  targetTypeLabel,
  type WorkoutPerformanceDetail,
  type WorkoutPerformanceMetric,
  type WorkoutPerformanceRange,
} from '@/api/performance'
import { ExercisePerformanceChart } from '@/components/member/ExercisePerformanceChart'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'

export function MemberExercisePerformanceDetailPage() {
  const { exerciseId } = useParams()
  const [range, setRange] = useState<WorkoutPerformanceRange>('90d')
  const [targetType, setTargetType] = useState<ExerciseTargetType | undefined>()
  const [metric, setMetric] = useState<WorkoutPerformanceMetric | undefined>()
  const [page, setPage] = useState(1)
  const [data, setData] = useState<WorkoutPerformanceDetail | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [expired, setExpired] = useState(false)
  const [missing, setMissing] = useState(false)
  const [loading, setLoading] = useState(true)

  async function load(
    nextRange = range,
    nextPage = page,
    nextTargetType = targetType,
    nextMetric: WorkoutPerformanceMetric | null | undefined = metric,
    options?: { historyOnly?: boolean },
  ) {
    if (!exerciseId) return
    const requestedMetric = nextMetric === undefined ? metric : nextMetric
    setLoading(true)
    setError(null)
    setExpired(false)
    setMissing(false)
    try {
      if (options?.historyOnly && data && nextTargetType && requestedMetric) {
        const historyPage = await getPerformanceExercise(exerciseId, {
          range: nextRange,
          page: nextPage,
          pageSize: 10,
          targetType: nextTargetType,
          metric: requestedMetric,
        })
        setData({
          ...data,
          from: historyPage.from,
          to: historyPage.to,
          range: historyPage.range,
          history: historyPage.history,
        })
        setPage(nextPage)
        return
      }

      const overview = await getPerformanceExercise(exerciseId, {
        range: nextRange,
        page: 1,
        pageSize: 10,
      })
      const selectedType =
        nextTargetType && overview.availableTargetTypes.includes(nextTargetType)
          ? nextTargetType
          : overview.availableTargetTypes[0]
      const overviewSeries = overview.series.find((item) => item.targetType === selectedType) ?? overview.series[0]
      const metrics = selectedType ? availableMetrics(selectedType, overviewSeries?.records ?? []) : []
      const selectedMetric =
        requestedMetric && metrics.includes(requestedMetric) ? requestedMetric : (overviewSeries?.metric ?? metrics[0])
      const needsTypedFetch =
        Boolean(selectedType) &&
        (overview.availableTargetTypes.length > 1 ||
          nextPage > 1 ||
          selectedMetric !== overviewSeries?.metric)
      const typed =
        needsTypedFetch && selectedType
          ? await getPerformanceExercise(exerciseId, {
              range: nextRange,
              page: nextPage,
              pageSize: 10,
              targetType: selectedType,
              metric: selectedMetric,
            })
          : overview
      const typedSeries = typed.series.find((item) => item.targetType === selectedType) ?? typed.series[0]
      setData({
        ...typed,
        displayName: overview.displayName,
        availableTargetTypes: overview.availableTargetTypes,
        series: overview.series.map((item) =>
          item.targetType === selectedType && typedSeries
            ? { ...item, metric: typedSeries.metric, chartPoints: typedSeries.chartPoints }
            : item,
        ),
      })
      setRange(nextRange)
      setPage(nextPage)
      setTargetType(selectedType)
      setMetric(selectedMetric)
    } catch (cause) {
      setData(null)
      if (cause instanceof ApiError && cause.status === 401) {
        setExpired(true)
        setError('This device session has expired. Activate this phone again to view this exercise.')
        return
      }
      if (cause instanceof ApiError && cause.status === 404) {
        setMissing(true)
        setError('This exercise performance history was not found.')
        return
      }
      setError(cause instanceof Error ? cause.message : 'Exercise performance could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load('90d', 1, undefined, undefined)
    // Load the requested exercise once.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [exerciseId])

  if (loading && !data) return <LoadingState message="Loading exercise performance..." />

  const series = data?.series.find((item) => item.targetType === targetType) ?? data?.series[0]
  const historyItems = data?.history.items.filter((item) => !targetType || item.targetType === targetType) ?? []
  const metrics = targetType && series ? availableMetrics(targetType, series.records) : []

  return (
    <div className="space-y-4">
      <div>
        <p className="text-xs font-medium tracking-[0.18em] text-primary uppercase">Exercise history</p>
        <h2 className="text-2xl font-semibold">{data?.displayName ?? 'Exercise performance'}</h2>
        {targetType && <p className="text-sm text-muted-foreground">{targetTypeLabel(targetType)} history</p>}
      </div>
      <Button asChild variant="outline" className="w-full">
        <Link to="/member/progress/exercises">Back to exercise list</Link>
      </Button>
      {error && (
        <div className="space-y-3">
          <ErrorState message={error} />
          {expired ? (
            <Button asChild className="w-full">
              <Link to="/member/attendance">Activate this phone</Link>
            </Button>
          ) : missing ? (
            <Button asChild variant="outline" className="w-full">
              <Link to="/member/progress/exercises">Choose another exercise</Link>
            </Button>
          ) : (
            <Button type="button" onClick={() => void load(range, page, targetType, metric)}>
              Retry
            </Button>
          )}
        </div>
      )}
      {data && series && metric && (
        <>
          {data.availableTargetTypes.length > 1 && (
            <Card>
              <CardHeader>
                <CardTitle>Measurement type</CardTitle>
                <CardDescription>Repetition and duration history stay separate.</CardDescription>
              </CardHeader>
              <CardContent className="grid grid-cols-2 gap-2">
                {data.availableTargetTypes.map((type) => (
                  <Button
                    key={type}
                    type="button"
                    variant={type === targetType ? 'default' : 'outline'}
                    disabled={loading}
                    onClick={() => void load(range, 1, type, null)}
                  >
                    {targetTypeLabel(type)}
                  </Button>
                ))}
              </CardContent>
            </Card>
          )}

          <Card>
            <CardHeader>
              <CardTitle>Personal records</CardTitle>
              <CardDescription>All-time recorded bests. Changing the history range does not change these records.</CardDescription>
            </CardHeader>
            <CardContent className="space-y-3">
              {series.records.length === 0 && <EmptyState message="No recorded personal records yet for this measurement." />}
              {series.records.map((record) => (
                <div key={`${record.measurementType}-${record.sessionId}-${record.setNumber}`} className="rounded-xl border border-border px-3 py-3">
                  <p className="text-sm text-muted-foreground">{recordTitle(record.measurementType)}</p>
                  <p className="text-xl font-semibold">{formatRecordValue(record)}</p>
                  <p className="text-sm text-muted-foreground">{formatGymDate(record.workoutDate)}</p>
                </div>
              ))}
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>History range</CardTitle>
              <CardDescription>
                Showing {formatGymDate(data.from)} to {formatGymDate(data.to)}. Personal records remain all-time.
              </CardDescription>
            </CardHeader>
            <CardContent className="grid grid-cols-2 gap-2">
              {performanceRanges.map((option) => (
                <Button
                  key={option.value}
                  type="button"
                  variant={range === option.value ? 'default' : 'outline'}
                  disabled={loading}
                  onClick={() => void load(option.value, 1, targetType, metric)}
                >
                  {option.label}
                </Button>
              ))}
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Performance over time</CardTitle>
              <CardDescription>Chart points use recorded values only. The session list below remains the source of truth.</CardDescription>
            </CardHeader>
            <CardContent className="space-y-3">
              {metrics.length > 1 && (
                <div className="grid grid-cols-2 gap-2">
                  {metrics.map((option) => (
                    <Button
                      key={option}
                      type="button"
                      variant={option === metric ? 'default' : 'outline'}
                      disabled={loading}
                      onClick={() => void load(range, 1, targetType, option)}
                    >
                      {metricLabel(option)}
                    </Button>
                  ))}
                </div>
              )}
              {loading && <p className="text-sm text-muted-foreground">Updating chart...</p>}
              <ExercisePerformanceChart points={series.chartPoints} metric={series.metric} />
            </CardContent>
          </Card>

          <section className="space-y-3">
            <h3 className="text-lg font-semibold">Recorded sessions</h3>
            {loading && <p className="text-sm text-muted-foreground">Updating history...</p>}
            {historyItems.length === 0 && <EmptyState message="No recorded sessions in this date range." />}
            {historyItems.map((item) => (
              <Card key={`${item.sessionId}-${item.targetType}`}>
                <CardHeader>
                  <CardTitle>{formatGymDate(item.workoutDate)}</CardTitle>
                  <CardDescription>
                    {item.workoutTitle} · {item.planName} v{item.versionNumber}
                  </CardDescription>
                </CardHeader>
                <CardContent className="space-y-2 text-sm">
                  <p className="text-muted-foreground">
                    {item.exerciseName} · {targetTypeLabel(item.targetType)}
                    {item.targetType === 'Duration'
                      ? item.targetDurationSeconds != null
                        ? ` · target ${item.targetDurationSeconds}s`
                        : ''
                      : item.targetRepetitions != null
                        ? ` · target ${item.targetRepetitions} reps`
                        : ''}
                  </p>
                  {item.sets.map((set) => (
                    <p key={set.setNumber}>
                      Set {set.setNumber}: {formatPerformanceSet(set, item.targetType)}
                    </p>
                  ))}
                  <Button asChild variant="outline" className="w-full">
                    <Link to={`/member/workout/history/${item.sessionId}`}>Open workout</Link>
                  </Button>
                </CardContent>
              </Card>
            ))}
            {data.history.totalPages > 1 && (
              <div className="grid grid-cols-2 gap-2">
                <Button
                  type="button"
                  variant="outline"
                  disabled={page <= 1 || loading}
                  onClick={() => void load(range, page - 1, targetType, metric, { historyOnly: true })}
                >
                  Previous
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  disabled={page >= data.history.totalPages || loading}
                  onClick={() => void load(range, page + 1, targetType, metric, { historyOnly: true })}
                >
                  Next
                </Button>
              </div>
            )}
          </section>
        </>
      )}
    </div>
  )
}
