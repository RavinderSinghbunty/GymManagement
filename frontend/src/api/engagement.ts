import { apiGet } from '@/api/client'
import type { AttendanceMethod } from '@/api/attendance'
import type { PagedResult } from '@/api/members'

export type MemberCalendarDay = {
  date: string
  isToday: boolean
  isFuture: boolean
  attended: boolean
  checkInAtUtc?: string | null
  method?: AttendanceMethod | null
}

export type MemberCalendar = {
  year: number
  month: number
  today: string
  canGoToNextMonth: boolean
  attendanceCount: number
  days: MemberCalendarDay[]
}

export type MemberGoalProgress = {
  year: number
  month: number
  attendanceDays: number
  targetDays: number
  remainingDays: number
  progressPercent: number
  isComplete: boolean
}

export type MemberAchievement = {
  code: string
  name: string
  description: string
  earned: boolean
  awardedOnDate?: string | null
  awardedAtUtc?: string | null
}

export type MemberAchievements = {
  earned: MemberAchievement[]
  upcoming: MemberAchievement[]
}

export type MemberEngagementSummary = {
  currentStreak: number
  longestStreak: number
  currentMonthAttendanceCount: number
  monthlyGoal: MemberGoalProgress
  recentAchievements: MemberAchievement[]
  nextMilestone?: MemberAchievement | null
  motivationalMessage: string
}

export type AdminEngagementMember = {
  memberId: string
  memberCode: string
  fullName: string
  attendanceDays: number
  currentStreak: number
  longestStreak: number
  goalAchieved: boolean
}

export type AdminEngagementOverview = {
  year: number
  month: number
  targetDays: number
  membersWithAttendance: number
  averageAttendanceDaysPerActiveMember: number
  membersWhoAchievedGoal: number
  membersMaintainingStreak: number
  topAttendanceMembers: PagedResult<AdminEngagementMember>
  highestStreakMembers: PagedResult<AdminEngagementMember>
}

export function getMemberCalendar(year?: number, month?: number) {
  const query = new URLSearchParams()
  if (year) query.set('year', String(year))
  if (month) query.set('month', String(month))
  const suffix = query.size > 0 ? `?${query.toString()}` : ''
  return apiGet<MemberCalendar>(`/api/v1/member-portal/attendance/calendar${suffix}`)
}

export function getMemberEngagement() {
  return apiGet<MemberEngagementSummary>('/api/v1/member-portal/engagement')
}

export function getMemberAchievements() {
  return apiGet<MemberAchievements>('/api/v1/member-portal/engagement/achievements')
}

export function getAdminEngagement(params: { year: number; month: number; page?: number; pageSize?: number }) {
  const query = new URLSearchParams({
    year: String(params.year),
    month: String(params.month),
    page: String(params.page ?? 1),
    pageSize: String(params.pageSize ?? 10),
  })
  return apiGet<AdminEngagementOverview>(`/api/v1/admin/engagement?${query.toString()}`)
}

export function parseUtcTimestamp(value: string) {
  if (/[zZ]|[+-]\d{2}:\d{2}$/.test(value)) {
    return new Date(value)
  }

  return new Date(`${value}Z`)
}

export function formatGymTime(value: string) {
  return parseUtcTimestamp(value).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })
}

export function monthLabel(year: number, month: number) {
  return new Date(year, month - 1, 1).toLocaleString('en-IN', { month: 'long', year: 'numeric' })
}
