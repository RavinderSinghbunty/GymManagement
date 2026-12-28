import { apiGet, apiPost, apiPut } from '@/api/client'
import type { PagedResult } from '@/api/members'

export type MuscleGroup =
  | 'Chest'
  | 'Back'
  | 'Shoulders'
  | 'Biceps'
  | 'Triceps'
  | 'Forearms'
  | 'Quadriceps'
  | 'Hamstrings'
  | 'Glutes'
  | 'Calves'
  | 'Core'
  | 'FullBody'

export type ExerciseCategory = 'Strength' | 'Cardio' | 'Mobility' | 'Stretching' | 'Bodyweight' | 'FunctionalTraining'
export type EquipmentType =
  | 'Barbell'
  | 'Dumbbell'
  | 'CableMachine'
  | 'ResistanceBand'
  | 'Machine'
  | 'Kettlebell'
  | 'Bodyweight'
  | 'Treadmill'
  | 'ExerciseBike'
  | 'Other'
export type DifficultyLevel = 'Beginner' | 'Intermediate' | 'Advanced'
export type WorkoutObjective =
  | 'GeneralFitness'
  | 'MuscleBuilding'
  | 'Strength'
  | 'WeightManagement'
  | 'Endurance'
  | 'Mobility'
  | 'GeneralConditioning'
export type WorkoutPlanStatus = 'Draft' | 'Active' | 'Inactive'
export type WorkoutPlanVersionStatus = 'Draft' | 'Active' | 'Superseded' | 'Inactive'
export type WorkoutDayType = 'Training' | 'Rest'
export type ExerciseTargetType = 'Repetitions' | 'Duration'
export type WorkoutAssignmentStatus = 'Active' | 'Ended'

export const muscleGroups: MuscleGroup[] = [
  'Chest',
  'Back',
  'Shoulders',
  'Biceps',
  'Triceps',
  'Forearms',
  'Quadriceps',
  'Hamstrings',
  'Glutes',
  'Calves',
  'Core',
  'FullBody',
]
export const exerciseCategories: ExerciseCategory[] = ['Strength', 'Cardio', 'Mobility', 'Stretching', 'Bodyweight', 'FunctionalTraining']
export const equipmentTypes: EquipmentType[] = [
  'Barbell',
  'Dumbbell',
  'CableMachine',
  'ResistanceBand',
  'Machine',
  'Kettlebell',
  'Bodyweight',
  'Treadmill',
  'ExerciseBike',
  'Other',
]
export const difficultyLevels: DifficultyLevel[] = ['Beginner', 'Intermediate', 'Advanced']
export const workoutObjectives: WorkoutObjective[] = [
  'GeneralFitness',
  'MuscleBuilding',
  'Strength',
  'WeightManagement',
  'Endurance',
  'Mobility',
  'GeneralConditioning',
]
export const weekdays = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

export type Exercise = {
  id: string
  name: string
  description: string
  primaryMuscleGroup: MuscleGroup
  secondaryMuscleGroups: MuscleGroup[]
  category: ExerciseCategory
  equipment: EquipmentType
  difficulty: DifficultyLevel
  instructions: string
  breathingGuidance?: string | null
  safetyNotes?: string | null
  imageUrl?: string | null
  videoUrl?: string | null
  isActive: boolean
  isReferenced: boolean
  createdAtUtc: string
  updatedAtUtc: string
}

export type ExerciseUpsertRequest = {
  name: string
  description: string
  primaryMuscleGroup: MuscleGroup
  secondaryMuscleGroups: MuscleGroup[]
  category: ExerciseCategory
  equipment: EquipmentType
  difficulty: DifficultyLevel
  instructions: string
  breathingGuidance?: string
  safetyNotes?: string
  imageUrl?: string
  videoUrl?: string
}

export type WorkoutDayExercise = {
  id?: string
  exerciseId: string
  exerciseName?: string
  exerciseIsActive?: boolean
  instructions?: string
  safetyNotes?: string | null
  displayOrder: number
  sets: number
  targetType: ExerciseTargetType
  targetRepetitions?: number | null
  targetDurationSeconds?: number | null
  restSeconds: number
  weightGuidance?: string | null
  exerciseInstructions?: string | null
  imageUrl?: string | null
  videoUrl?: string | null
}

export type WorkoutDay = {
  id?: string
  dayNumber: number
  weekday?: string
  title: string
  description?: string | null
  dayType: WorkoutDayType
  exercises: WorkoutDayExercise[]
}

export type WorkoutPlanListItem = {
  id: string
  name: string
  status: WorkoutPlanStatus
  currentVersionNumber: number
  currentVersionStatus?: WorkoutPlanVersionStatus | null
  difficulty?: DifficultyLevel | null
  objective?: WorkoutObjective | null
  activeAssignmentCount: number
  updatedAtUtc: string
}

export type WorkoutPlanVersion = {
  id: string
  workoutPlanId: string
  versionNumber: number
  name: string
  description?: string | null
  objective: WorkoutObjective
  difficulty: DifficultyLevel
  durationWeeks: number
  weeklyFrequency: number
  status: WorkoutPlanVersionStatus
  createdAtUtc: string
  updatedAtUtc: string
  activatedAtUtc?: string | null
  days: WorkoutDay[]
}

export type WorkoutPlanDetails = {
  id: string
  name: string
  status: WorkoutPlanStatus
  currentVersionNumber: number
  draftVersionId?: string | null
  activeVersionId?: string | null
  createdAtUtc: string
  updatedAtUtc: string
  version: WorkoutPlanVersion
  versions: { id: string; versionNumber: number; status: WorkoutPlanVersionStatus; createdAtUtc: string; activatedAtUtc?: string | null }[]
}

export type WorkoutPlanUpsertRequest = {
  name: string
  description?: string
  objective: WorkoutObjective
  difficulty: DifficultyLevel
  durationWeeks: number
  weeklyFrequency: number
  days: WorkoutDay[]
}

export type WorkoutAssignment = {
  id: string
  memberId: string
  memberCode: string
  memberName: string
  workoutPlanId: string
  workoutPlanVersionId: string
  planName: string
  versionNumber: number
  startDate: string
  plannedEndDate?: string | null
  status: WorkoutAssignmentStatus
  notes?: string | null
  createdAtUtc: string
  endedAtUtc?: string | null
}

export type MemberWorkoutAssignmentHistory = {
  current?: WorkoutAssignment | null
  history: WorkoutAssignment[]
}

export function formatWorkoutLabel(value: string) {
  return value.replace(/([a-z])([A-Z])/g, '$1 $2')
}

export function emptyWorkoutDays(): WorkoutDay[] {
  return weekdays.map((weekday, index) => ({
    dayNumber: index + 1,
    weekday,
    title: 'Rest',
    dayType: 'Rest',
    exercises: [],
  }))
}

export function listExercises(params: {
  search?: string
  muscleGroup?: string
  category?: string
  difficulty?: string
  isActive?: string
  page: number
  pageSize: number
}) {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
  })
  if (params.search) query.set('search', params.search)
  if (params.muscleGroup) query.set('muscleGroup', params.muscleGroup)
  if (params.category) query.set('category', params.category)
  if (params.difficulty) query.set('difficulty', params.difficulty)
  if (params.isActive) query.set('isActive', params.isActive)
  return apiGet<PagedResult<Exercise>>(`/api/v1/admin/exercises?${query.toString()}`)
}

export function getExercise(id: string) {
  return apiGet<Exercise>(`/api/v1/admin/exercises/${id}`)
}

export function createExercise(payload: ExerciseUpsertRequest) {
  return apiPost<Exercise>('/api/v1/admin/exercises', payload)
}

export function updateExercise(id: string, payload: ExerciseUpsertRequest) {
  return apiPut<Exercise>(`/api/v1/admin/exercises/${id}`, payload)
}

export function activateExercise(id: string) {
  return apiPost<Exercise>(`/api/v1/admin/exercises/${id}/activate`)
}

export function deactivateExercise(id: string) {
  return apiPost<Exercise>(`/api/v1/admin/exercises/${id}/deactivate`)
}

export function listWorkoutPlans(params: { search?: string; status?: string; difficulty?: string; page: number; pageSize: number }) {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
  })
  if (params.search) query.set('search', params.search)
  if (params.status) query.set('status', params.status)
  if (params.difficulty) query.set('difficulty', params.difficulty)
  return apiGet<PagedResult<WorkoutPlanListItem>>(`/api/v1/admin/workout-plans?${query.toString()}`)
}

export function getWorkoutPlan(id: string) {
  return apiGet<WorkoutPlanDetails>(`/api/v1/admin/workout-plans/${id}`)
}

export function getWorkoutPlanVersion(planId: string, versionId: string) {
  return apiGet<WorkoutPlanVersion>(`/api/v1/admin/workout-plans/${planId}/versions/${versionId}`)
}

export function createWorkoutPlan(payload: WorkoutPlanUpsertRequest) {
  return apiPost<WorkoutPlanDetails>('/api/v1/admin/workout-plans', payload)
}

export function updateWorkoutPlan(id: string, payload: WorkoutPlanUpsertRequest) {
  return apiPut<WorkoutPlanDetails>(`/api/v1/admin/workout-plans/${id}`, payload)
}

export function createWorkoutPlanVersion(id: string) {
  return apiPost<WorkoutPlanDetails>(`/api/v1/admin/workout-plans/${id}/versions`)
}

export function activateWorkoutPlan(id: string) {
  return apiPost<WorkoutPlanDetails>(`/api/v1/admin/workout-plans/${id}/activate`)
}

export function deactivateWorkoutPlan(id: string) {
  return apiPost<WorkoutPlanDetails>(`/api/v1/admin/workout-plans/${id}/deactivate`)
}

export function listWorkoutAssignments(params: { search?: string; memberId?: string; status?: string; page: number; pageSize: number }) {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
  })
  if (params.search) query.set('search', params.search)
  if (params.memberId) query.set('memberId', params.memberId)
  if (params.status) query.set('status', params.status)
  return apiGet<PagedResult<WorkoutAssignment>>(`/api/v1/admin/workout-assignments?${query.toString()}`)
}

export function getMemberWorkoutHistory(memberId: string) {
  return apiGet<MemberWorkoutAssignmentHistory>(`/api/v1/admin/workout-assignments/members/${memberId}`)
}

export function assignWorkoutPlan(payload: {
  memberId: string
  workoutPlanId: string
  startDate: string
  plannedEndDate?: string
  notes?: string
  replaceExisting?: boolean
}) {
  return apiPost<WorkoutAssignment>('/api/v1/admin/workout-assignments', payload)
}

export function endWorkoutAssignment(id: string, notes?: string) {
  return apiPost<WorkoutAssignment>(`/api/v1/admin/workout-assignments/${id}/end`, { notes })
}

export function formatExerciseTarget(exercise: WorkoutDayExercise) {
  if (exercise.targetType === 'Duration') {
    const seconds = exercise.targetDurationSeconds ?? 0
    if (seconds % 60 === 0) return `${exercise.sets} × ${seconds / 60} min`
    return `${exercise.sets} × ${seconds} sec`
  }
  return `${exercise.sets} × ${exercise.targetRepetitions ?? 0} reps`
}
