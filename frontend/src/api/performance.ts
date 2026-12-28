import { apiGet } from '@/api/client'
import { formatDuration } from '@/api/memberWorkouts'
import type { PagedResult } from '@/api/members'
import type { ExerciseTargetType } from '@/api/workouts'

export type WorkoutPerformanceMetric = 'Weight' | 'Repetitions' | 'Duration'
export type WorkoutPerformanceRange = '30d' | '90d' | '365d' | 'all'

export type WorkoutPerformanceHighlight = {
  targetType: ExerciseTargetType
  actualRepetitions?: number | null
  actualDurationSeconds?: number | null
  weightKg?: number | null
  workoutDate: string
  sessionId: string
}

export type WorkoutPerformanceExerciseListItem = {
  exerciseId: string
  displayName: string
  availableTargetTypes: ExerciseTargetType[]
  lastPerformedDate: string
  lastHighlight?: WorkoutPerformanceHighlight | null
}

export type WorkoutPersonalRecord = {
  measurementType: WorkoutPerformanceMetric
  value: number
  unit: string
  workoutDate: string
  exerciseName: string
  sessionId: string
  setNumber: number
  targetType: ExerciseTargetType
}

export type WorkoutPerformanceSet = {
  setNumber: number
  actualRepetitions?: number | null
  actualDurationSeconds?: number | null
  weightKg?: number | null
}

export type WorkoutPerformanceSessionHistoryItem = {
  sessionId: string
  workoutDate: string
  exerciseName: string
  planName: string
  versionNumber: number
  workoutTitle: string
  targetType: ExerciseTargetType
  targetSets: number
  targetRepetitions?: number | null
  targetDurationSeconds?: number | null
  sets: WorkoutPerformanceSet[]
}

export type WorkoutPerformanceChartPoint = {
  workoutDate: string
  sessionId: string
  value: number
  unit: string
  targetType: ExerciseTargetType
  metric: WorkoutPerformanceMetric
}

export type WorkoutPerformanceSeries = {
  targetType: ExerciseTargetType
  metric: WorkoutPerformanceMetric
  records: WorkoutPersonalRecord[]
  chartPoints: WorkoutPerformanceChartPoint[]
}

export type WorkoutPerformanceDetail = {
  exerciseId: string
  displayName: string
  availableTargetTypes: ExerciseTargetType[]
  from: string
  to: string
  range: string
  series: WorkoutPerformanceSeries[]
  history: PagedResult<WorkoutPerformanceSessionHistoryItem>
}

export type WorkoutPerformanceSummary = {
  recentlyPerformedExercises: WorkoutPerformanceExerciseListItem[]
  recentHighlights: WorkoutPerformanceHighlight[]
  personalRecords: WorkoutPersonalRecord[]
}

export const performanceRanges: { value: WorkoutPerformanceRange; label: string }[] = [
  { value: '30d', label: '30 days' },
  { value: '90d', label: '90 days' },
  { value: '365d', label: '365 days' },
  { value: 'all', label: 'All history' },
]

export function getPerformanceSummary() {
  return apiGet<WorkoutPerformanceSummary>('/api/v1/member-portal/performance/summary')
}

export function getPerformanceExercises(page = 1, pageSize = 20) {
  const query = new URLSearchParams({ page: String(page), pageSize: String(pageSize) })
  return apiGet<PagedResult<WorkoutPerformanceExerciseListItem>>(
    `/api/v1/member-portal/performance/exercises?${query.toString()}`,
  )
}

export function getPerformanceExercise(
  exerciseId: string,
  params: {
    range: WorkoutPerformanceRange
    page: number
    pageSize?: number
    targetType?: ExerciseTargetType
    metric?: WorkoutPerformanceMetric
  },
) {
  const query = new URLSearchParams({
    range: params.range,
    page: String(params.page),
    pageSize: String(params.pageSize ?? 10),
  })
  if (params.targetType) query.set('targetType', params.targetType)
  if (params.metric) query.set('metric', params.metric)
  return apiGet<WorkoutPerformanceDetail>(
    `/api/v1/member-portal/performance/exercises/${exerciseId}?${query.toString()}`,
  )
}

export function targetTypeLabel(targetType: ExerciseTargetType) {
  return targetType === 'Duration' ? 'Duration' : 'Repetitions'
}

export function formatGymDate(value: string) {
  const [year, month, day] = value.split('-').map(Number)
  if (!year || !month || !day) return value
  return new Date(year, month - 1, day).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  })
}

export function formatWeightKg(weightKg?: number | null) {
  if (weightKg == null) return null
  return `${weightKg} kg`
}

export function formatHighlight(highlight: WorkoutPerformanceHighlight) {
  const parts: string[] = [targetTypeLabel(highlight.targetType)]
  if (highlight.targetType === 'Duration') {
    if (highlight.actualDurationSeconds != null) parts.push(formatDuration(highlight.actualDurationSeconds))
  } else if (highlight.actualRepetitions != null) {
    parts.push(`${highlight.actualRepetitions} reps`)
  }
  const weight = formatWeightKg(highlight.weightKg)
  if (weight) parts.push(weight)
  return parts.join(' · ')
}

export function formatRecordValue(record: WorkoutPersonalRecord) {
  if (record.measurementType === 'Duration') return formatDuration(record.value)
  if (record.measurementType === 'Weight') return `${record.value} ${record.unit}`
  return `${record.value} ${record.unit}`
}

export function recordTitle(measurementType: WorkoutPerformanceMetric) {
  if (measurementType === 'Weight') return 'Heaviest recorded weight'
  if (measurementType === 'Duration') return 'Longest recorded duration'
  return 'Most repetitions'
}

export function metricLabel(metric: WorkoutPerformanceMetric) {
  if (metric === 'Weight') return 'Weight (kg)'
  if (metric === 'Duration') return 'Duration (seconds)'
  return 'Repetitions'
}

export function formatChartValue(value: number, metric: WorkoutPerformanceMetric, unit: string) {
  if (metric === 'Duration') return formatDuration(value)
  if (metric === 'Weight') return `${value} ${unit || 'kg'}`
  return `${value} ${unit || 'reps'}`
}

export function availableMetrics(
  targetType: ExerciseTargetType,
  records: WorkoutPersonalRecord[],
): WorkoutPerformanceMetric[] {
  const metrics: WorkoutPerformanceMetric[] = []
  if (records.some((record) => record.measurementType === 'Weight')) metrics.push('Weight')
  metrics.push(targetType === 'Duration' ? 'Duration' : 'Repetitions')
  return metrics
}

export function formatPerformanceSet(set: WorkoutPerformanceSet, targetType: ExerciseTargetType) {
  const parts: string[] = []
  if (targetType === 'Duration') {
    if (set.actualDurationSeconds != null) parts.push(formatDuration(set.actualDurationSeconds))
  } else if (set.actualRepetitions != null) {
    parts.push(`${set.actualRepetitions} reps`)
  }
  const weight = formatWeightKg(set.weightKg)
  if (weight) parts.push(weight)
  return parts.length > 0 ? parts.join(' · ') : 'Recorded set'
}
