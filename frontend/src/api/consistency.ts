import { apiGet, apiPut } from '@/api/client'
import type { PagedResult } from '@/api/members'

export type WeeklyWorkoutGoal = {
  weekStartDate: string
  weekEndDate: string
  targetWorkouts: number
  completedWorkouts: number
  remainingWorkouts: number
  progressPercent: number
  goalMet: boolean
  pendingTargetWorkouts?: number | null
  pendingEffectiveFrom?: string | null
}

export type WorkoutAchievement = {
  code: string
  name: string
  description: string
  earned: boolean
  awardedOnDate?: string | null
  awardedAtUtc?: string | null
  progressCurrent: number
  progressTarget: number
}

export type WorkoutConsistencyDay = {
  date: string
  state: string
  isToday: boolean
  isFuture: boolean
  workoutTitle?: string | null
  sessionStatus?: string | null
  completedAtUtc?: string | null
  completedExerciseCount: number
  completedSetCount: number
  sessionId?: string | null
}

export type WorkoutConsistencyCalendar = {
  year: number
  month: number
  today: string
  canGoToNextMonth: boolean
  completedCount: number
  days: WorkoutConsistencyDay[]
}

export type MemberWorkoutConsistencyDashboard = {
  todayFocus: string
  todayState: string
  nextAction: string
  motivationalMessage: string
  weeklyGoal: WeeklyWorkoutGoal
  streaks: { currentStreak: number; longestStreak: number }
  insights: {
    completedThisWeek: number
    completedThisMonth: number
    totalCompletedWorkouts: number
    weeksMeetingGoal: number
    monthlyEligibleDays: number
    monthlyCompletedDays: number
    monthlyConsistencyPercent: number
    consistencyExplanation: string
  }
  recentWeeks: { weekStartDate: string; targetWorkouts: number; completedWorkouts: number; goalMet: boolean }[]
  recentAchievements: WorkoutAchievement[]
  nextMilestone?: WorkoutAchievement | null
  newlyAwardedCodes: string[]
}

export type WorkoutAchievements = {
  earned: WorkoutAchievement[]
  upcoming: WorkoutAchievement[]
  nextMilestone?: WorkoutAchievement | null
  newlyAwardedCodes: string[]
}

export type AdminWorkoutConsistencyOverview = {
  year: number
  month: number
  completedWorkoutsThisMonth: number
  membersMeetingWeeklyGoal: number
  weeklyGoalWeekStartDate: string
  weeklyGoalWeekEndDate: string
  weeklyGoalPeriodDescription: string
  averageCompletedWorkoutsPerActiveMember: number
  membersMaintainingStreak: number
  totalAchievementsAwarded: number
  trends: { date: string; completedWorkouts: number }[]
  members: PagedResult<{
    memberId: string
    memberCode: string
    fullName: string
    completedThisMonth: number
    weeklyTarget: number
    completedThisWeek: number
    weeklyGoalMet: boolean
    currentStreak: number
    achievementCount: number
  }>
}

export function getConsistencyDashboard() {
  return apiGet<MemberWorkoutConsistencyDashboard>('/api/v1/member-portal/consistency')
}

export function updateWeeklyWorkoutGoal(targetWorkouts: number) {
  return apiPut<WeeklyWorkoutGoal>('/api/v1/member-portal/consistency/goal', { targetWorkouts })
}

export function getWorkoutConsistencyCalendar(year?: number, month?: number) {
  const query = new URLSearchParams()
  if (year) query.set('year', String(year))
  if (month) query.set('month', String(month))
  const suffix = query.toString() ? `?${query.toString()}` : ''
  return apiGet<WorkoutConsistencyCalendar>(`/api/v1/member-portal/consistency/calendar${suffix}`)
}

export function getWorkoutAchievements() {
  return apiGet<WorkoutAchievements>('/api/v1/member-portal/consistency/achievements')
}

export function getAdminMemberWorkoutConsistency(memberId: string) {
  return apiGet<MemberWorkoutConsistencyDashboard>(`/api/v1/admin/workout-consistency/members/${memberId}`)
}

export function getAdminWorkoutConsistency(params: {
  year: number
  month: number
  page: number
  pageSize: number
  search?: string
}) {
  const query = new URLSearchParams({
    year: String(params.year),
    month: String(params.month),
    page: String(params.page),
    pageSize: String(params.pageSize),
  })
  if (params.search) query.set('search', params.search)
  return apiGet<AdminWorkoutConsistencyOverview>(`/api/v1/admin/workout-consistency?${query.toString()}`)
}

export const weeklyGoalOptions = [2, 3, 4, 5, 6]
