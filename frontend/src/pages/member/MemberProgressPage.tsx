import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  getConsistencyDashboard,
  getWorkoutAchievements,
  getWorkoutConsistencyCalendar,
  updateWeeklyWorkoutGoal,
  weeklyGoalOptions,
  type MemberWorkoutConsistencyDashboard,
  type WorkoutAchievement,
  type WorkoutAchievements,
  type WorkoutConsistencyCalendar as CalendarData,
} from '@/api/consistency'
import { PerformanceSummaryCard } from '@/components/member/PerformanceSummaryCard'
import { WorkoutConsistencyCalendar } from '@/components/member/WorkoutConsistencyCalendar'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState, SuccessState } from '@/components/ui/feedback'
import { Label } from '@/components/ui/label'

export function MemberProgressPage() {
  const [dashboard, setDashboard] = useState<MemberWorkoutConsistencyDashboard | null>(null)
  const [calendar, setCalendar] = useState<CalendarData | null>(null)
  const [achievements, setAchievements] = useState<WorkoutAchievements | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [goalError, setGoalError] = useState<string | null>(null)
  const [goalMessage, setGoalMessage] = useState<string | null>(null)
  const [savingGoal, setSavingGoal] = useState(false)
  const [showExplanation, setShowExplanation] = useState(false)

  async function load() {
    setError(null)
    try {
      const nextDashboard = await getConsistencyDashboard()
      const [nextCalendar, nextAchievements] = await Promise.all([
        getWorkoutConsistencyCalendar(),
        getWorkoutAchievements(),
      ])
      setDashboard(nextDashboard)
      setCalendar(nextCalendar)
      setAchievements(nextAchievements)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Your progress could not be loaded.')
    }
  }

  useEffect(() => {
    void load()
  }, [])

  async function shiftMonth(delta: number) {
    if (!calendar) return
    const next = new Date(calendar.year, calendar.month - 1 + delta, 1)
    try {
      setCalendar(await getWorkoutConsistencyCalendar(next.getFullYear(), next.getMonth() + 1))
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The workout calendar could not be loaded.')
    }
  }

  async function onGoalChange(target: number) {
    setSavingGoal(true)
    setGoalError(null)
    setGoalMessage(null)
    try {
      const goal = await updateWeeklyWorkoutGoal(target)
      setDashboard((current) => (current ? { ...current, weeklyGoal: goal } : current))
      setGoalMessage(`Your new target of ${target} workouts starts on ${goal.pendingEffectiveFrom ?? 'next Monday'}. This week stays at ${goal.targetWorkouts}.`)
    } catch (cause) {
      setGoalError(cause instanceof Error ? cause.message : 'The weekly goal could not be updated.')
    } finally {
      setSavingGoal(false)
    }
  }

  if (error && !dashboard) {
    return (
      <div className="space-y-3">
        <ErrorState message={error} />
        <Button type="button" onClick={() => void load()}>
          Retry
        </Button>
      </div>
    )
  }

  if (!dashboard || !calendar || !achievements) return <LoadingState message="Loading your fitness journey..." />

  const newlyAwarded = dashboard.newlyAwardedCodes
    .map((code) => achievements.earned.find((item) => item.code === code) ?? dashboard.recentAchievements.find((item) => item.code === code))
    .filter((item): item is WorkoutAchievement => Boolean(item))

  return (
    <div className="space-y-4">
      <div>
        <p className="text-xs font-medium tracking-[0.18em] text-primary uppercase">Progress</p>
        <h2 className="text-2xl font-semibold">My Fitness Journey</h2>
        <p className="text-sm text-muted-foreground">Workout consistency from completed sessions, not gym check-ins.</p>
      </div>
      {error && <ErrorState message={error} />}
      {newlyAwarded.length > 0 && (
        <SuccessState message={`New achievement${newlyAwarded.length === 1 ? '' : 's'}: ${newlyAwarded.map((item) => item.name).join(', ')}. Well done.`} />
      )}

      <PerformanceSummaryCard />

      <Card>
        <CardHeader>
          <CardTitle>Today's focus</CardTitle>
          <CardDescription>{dashboard.todayFocus}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          <p className="text-sm">{dashboard.motivationalMessage}</p>
          <p className="text-sm text-muted-foreground">{dashboard.nextAction}</p>
          {dashboard.todayState !== 'RestDay' && dashboard.todayState !== 'NoAssignment' && (
            <Button asChild size="lg" className="w-full">
              <Link to="/member/workout">Open today's workout</Link>
            </Button>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Weekly progress</CardTitle>
          <CardDescription>
            Target {dashboard.weeklyGoal.targetWorkouts} · Completed {dashboard.weeklyGoal.completedWorkouts} · Remaining {dashboard.weeklyGoal.remainingWorkouts}
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          <div
            className="h-3 overflow-hidden rounded-full bg-muted"
            role="progressbar"
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={dashboard.weeklyGoal.progressPercent}
            aria-label="Weekly workout goal progress"
          >
            <div className="h-full rounded-full bg-primary" style={{ width: `${dashboard.weeklyGoal.progressPercent}%` }} />
          </div>
          <p className="text-sm text-muted-foreground">{dashboard.weeklyGoal.progressPercent}% of this week's goal</p>
          {dashboard.weeklyGoal.goalMet && <p className="text-sm">Weekly goal complete. Keep the habit going at a comfortable pace.</p>}
          {!dashboard.weeklyGoal.goalMet && dashboard.weeklyGoal.remainingWorkouts > 0 && (
            <p className="text-sm">
              {dashboard.weeklyGoal.remainingWorkouts === 1
                ? 'One more workout to reach your weekly goal.'
                : `${dashboard.weeklyGoal.remainingWorkouts} workouts left to reach this week's goal.`}
            </p>
          )}
          <div className="space-y-2">
            <Label htmlFor="weeklyGoal">Weekly target</Label>
            <select
              id="weeklyGoal"
              className="native-select"
              value={dashboard.weeklyGoal.pendingTargetWorkouts ?? dashboard.weeklyGoal.targetWorkouts}
              disabled={savingGoal}
              onChange={(event) => void onGoalChange(Number(event.target.value))}
            >
              {weeklyGoalOptions.map((option) => (
                <option key={option} value={option}>
                  {option} workouts per week
                </option>
              ))}
            </select>
            <p className="text-xs text-muted-foreground">Changes apply from next Monday. This week and previous weeks stay the same.</p>
            {dashboard.weeklyGoal.pendingTargetWorkouts && (
              <p className="text-xs text-muted-foreground">
                Next week: {dashboard.weeklyGoal.pendingTargetWorkouts} workouts from {dashboard.weeklyGoal.pendingEffectiveFrom}.
              </p>
            )}
            {goalMessage && <SuccessState message={goalMessage} />}
            {goalError && <ErrorState message={goalError} />}
          </div>
        </CardContent>
      </Card>

      <section className="grid grid-cols-2 gap-3">
        <Stat label="Current streak" value={`${dashboard.streaks.currentStreak}`} hint="Scheduled training days" />
        <Stat label="Longest streak" value={`${dashboard.streaks.longestStreak}`} hint="Scheduled training days" />
        <Stat label="Total workouts" value={`${dashboard.insights.totalCompletedWorkouts}`} hint="Fully completed" />
        <Stat label="This month" value={`${dashboard.insights.completedThisMonth}`} hint="Fully completed" />
      </section>

      <Card>
        <CardHeader>
          <CardTitle>Monthly overview</CardTitle>
          <CardDescription>
            {dashboard.insights.monthlyCompletedDays} of {dashboard.insights.monthlyEligibleDays} scheduled training days completed
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          <p className="text-2xl font-semibold">{dashboard.insights.monthlyConsistencyPercent}%</p>
          <button
            type="button"
            className="min-h-11 text-left text-sm text-primary"
            onClick={() => setShowExplanation((current) => !current)}
          >
            How consistency is calculated
          </button>
          {showExplanation && <p className="text-sm text-muted-foreground">{dashboard.insights.consistencyExplanation}</p>}
          <p className="text-sm text-muted-foreground">Weeks meeting the goal: {dashboard.insights.weeksMeetingGoal}</p>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Workout calendar</CardTitle>
          <CardDescription>This calendar shows workouts, not gym attendance.</CardDescription>
        </CardHeader>
        <CardContent className="px-2 sm:px-4">
          <WorkoutConsistencyCalendar
            calendar={calendar}
            onPrevious={() => void shiftMonth(-1)}
            onNext={() => void shiftMonth(1)}
          />
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Achievements</CardTitle>
          <CardDescription>Personal milestones from completed workouts and scheduled training days.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          {dashboard.recentAchievements.length === 0 && (
            <EmptyState message="Your first completed workout will unlock the first achievement." />
          )}
          {dashboard.recentAchievements.map((achievement) => (
            <AchievementCard key={achievement.code} achievement={achievement} />
          ))}
          {dashboard.nextMilestone && (
            <div className="rounded-xl border border-border px-3 py-3">
              <p className="text-sm text-muted-foreground">Next milestone</p>
              <p className="font-medium">{dashboard.nextMilestone.name}</p>
              <p className="text-sm text-muted-foreground">
                {dashboard.nextMilestone.progressCurrent} / {dashboard.nextMilestone.progressTarget}
              </p>
            </div>
          )}
          <div className="grid gap-3">
            {achievements.earned.concat(achievements.upcoming).map((achievement) => (
              <AchievementCard key={achievement.code} achievement={achievement} />
            ))}
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Weekly goal history</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {dashboard.recentWeeks.length === 0 && <EmptyState message="Weekly goals will appear as each week is recorded." />}
          {dashboard.recentWeeks.map((week) => (
            <div key={week.weekStartDate} className="flex items-center justify-between rounded-lg border px-3 py-2 text-sm">
              <p>Week of {week.weekStartDate}</p>
              <p>
                {week.completedWorkouts} / {week.targetWorkouts}
                {week.goalMet ? ' · Goal met' : ''}
              </p>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}

function Stat({ label, value, hint }: { label: string; value: string; hint: string }) {
  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle className="text-xs text-muted-foreground">{label}</CardTitle>
      </CardHeader>
      <CardContent>
        <p className="text-base font-semibold">{value}</p>
        <p className="text-xs text-muted-foreground">{hint}</p>
      </CardContent>
    </Card>
  )
}

function AchievementCard({ achievement }: { achievement: WorkoutAchievement }) {
  return (
    <div className={`rounded-xl border px-3 py-3 ${achievement.earned ? 'border-primary/50 bg-primary/10' : 'border-border'}`}>
      <div className="flex items-center justify-between gap-2">
        <p className="font-medium">{achievement.name}</p>
        <span className={`text-xs ${achievement.earned ? 'text-primary' : 'text-muted-foreground'}`}>
          {achievement.earned ? 'Earned' : 'Upcoming'}
        </span>
      </div>
      <p className="mt-1 text-sm text-muted-foreground">{achievement.description}</p>
      <p className="mt-2 text-xs text-muted-foreground">
        {achievement.progressCurrent} / {achievement.progressTarget}
        {achievement.earned && achievement.awardedOnDate ? ` · Awarded ${achievement.awardedOnDate}` : ''}
      </p>
    </div>
  )
}
