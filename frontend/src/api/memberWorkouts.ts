import { apiGet, apiPost, apiPut } from '@/api/client'
import type { PagedResult } from '@/api/members'
import type { ExerciseTargetType, WorkoutAssignment, WorkoutDay } from '@/api/workouts'

export type WorkoutSessionStatus = 'InProgress' | 'Completed' | 'Abandoned'
export type WorkoutSessionExerciseStatus = 'Pending' | 'Completed' | 'Skipped'

export type WorkoutSetLog = {
  id: string
  setNumber: number
  targetType: ExerciseTargetType
  actualRepetitions?: number | null
  actualDurationSeconds?: number | null
  weightKg?: number | null
  isCompleted: boolean
  notes?: string | null
  recordedAtUtc: string
  updatedAtUtc: string
}

export type WorkoutSessionExercise = {
  id: string
  workoutDayExerciseId: string
  exerciseId: string
  displayOrder: number
  exerciseName: string
  instructions: string
  exerciseInstructions?: string | null
  safetyNotes?: string | null
  imageUrl?: string | null
  videoUrl?: string | null
  targetSets: number
  targetType: ExerciseTargetType
  targetRepetitions?: number | null
  targetDurationSeconds?: number | null
  restSeconds: number
  weightGuidance?: string | null
  status: WorkoutSessionExerciseStatus
  skipReason?: string | null
  completedAtUtc?: string | null
  sets: WorkoutSetLog[]
}

export type WorkoutSession = {
  id: string
  memberId: string
  assignmentId: string
  workoutPlanVersionId: string
  planName: string
  versionNumber: number
  dayNumber: number
  weekday: string
  workoutTitle: string
  workoutDate: string
  status: WorkoutSessionStatus
  displayStatus: string
  startedAtUtc: string
  completedAtUtc?: string | null
  abandonedAtUtc?: string | null
  durationSeconds?: number | null
  notes?: string | null
  completedExerciseCount: number
  skippedExerciseCount: number
  incompleteExerciseCount: number
  completedSetCount: number
  exercises: WorkoutSessionExercise[]
  safetyReminder: string
}

export type MemberTodayWorkout = {
  state: string
  message: string
  workoutDate: string
  weekday: string
  assignment?: WorkoutAssignment | null
  planName?: string | null
  versionNumber?: number | null
  today?: WorkoutDay | null
  exerciseCount: number
  estimatedDurationSeconds?: number | null
  canStart: boolean
  activeSession?: WorkoutSession | null
  completedSession?: WorkoutSession | null
  safetyReminder: string
}

export type WorkoutHistoryItem = {
  id: string
  workoutDate: string
  planName: string
  versionNumber: number
  workoutTitle: string
  status: WorkoutSessionStatus
  displayStatus: string
  durationSeconds?: number | null
  completedExerciseCount: number
  completedSetCount: number
}

export type RecordWorkoutSetRequest = {
  actualRepetitions?: number
  actualDurationSeconds?: number
  weightKg?: number
  isCompleted: boolean
  notes?: string
  expectedUpdatedAtUtc?: string
}

export function getTodayWorkout() {
  return apiGet<MemberTodayWorkout>('/api/v1/member-portal/workouts/today')
}

export function getActiveWorkoutSession() {
  return apiGet<WorkoutSession | null>('/api/v1/member-portal/workouts/sessions/active')
}

export function startWorkoutSession(requestId: string) {
  return apiPost<WorkoutSession>('/api/v1/member-portal/workouts/sessions', { requestId })
}

export function getWorkoutSession(sessionId: string) {
  return apiGet<WorkoutSession>(`/api/v1/member-portal/workouts/sessions/${sessionId}`)
}

export function recordWorkoutSet(
  sessionId: string,
  sessionExerciseId: string,
  setNumber: number,
  payload: RecordWorkoutSetRequest,
) {
  return apiPut<WorkoutSession>(
    `/api/v1/member-portal/workouts/sessions/${sessionId}/exercises/${sessionExerciseId}/sets/${setNumber}`,
    payload,
  )
}

export function completeWorkoutExercise(sessionId: string, sessionExerciseId: string) {
  return apiPost<WorkoutSession>(
    `/api/v1/member-portal/workouts/sessions/${sessionId}/exercises/${sessionExerciseId}/complete`,
  )
}

export function skipWorkoutExercise(sessionId: string, sessionExerciseId: string, reason?: string) {
  return apiPost<WorkoutSession>(
    `/api/v1/member-portal/workouts/sessions/${sessionId}/exercises/${sessionExerciseId}/skip`,
    { reason },
  )
}

export function abandonWorkoutSession(sessionId: string) {
  return apiPost<WorkoutSession>(`/api/v1/member-portal/workouts/sessions/${sessionId}/abandon`)
}

export function finishWorkoutSession(sessionId: string, notes?: string) {
  return apiPost<WorkoutSession>(`/api/v1/member-portal/workouts/sessions/${sessionId}/finish`, { notes })
}

export function getWorkoutHistory(params: { from?: string; to?: string; page: number; pageSize: number }) {
  const query = new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize) })
  if (params.from) query.set('from', params.from)
  if (params.to) query.set('to', params.to)
  return apiGet<PagedResult<WorkoutHistoryItem>>(`/api/v1/member-portal/workouts/history?${query.toString()}`)
}

export function formatDuration(seconds?: number | null) {
  if (seconds == null) return '—'
  const minutes = Math.floor(seconds / 60)
  const remainder = seconds % 60
  if (minutes === 0) return `${remainder}s`
  return `${minutes}m ${remainder.toString().padStart(2, '0')}s`
}
