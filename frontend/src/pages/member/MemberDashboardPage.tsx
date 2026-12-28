import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatInr, gymToday } from '@/api/memberships'
import { getMemberDashboard, type MemberPortalDashboard } from '@/api/memberPortal'
import { getMemberEngagement, type MemberEngagementSummary } from '@/api/engagement'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ErrorState, LoadingState } from '@/components/ui/feedback'
import { StatusBadge } from '@/components/ui/status-badge'

export function MemberDashboardPage() {
  const [dashboard, setDashboard] = useState<MemberPortalDashboard | null>(null)
  const [engagement, setEngagement] = useState<MemberEngagementSummary | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function load() {
    setError(null)
    try {
      const [nextDashboard, nextEngagement] = await Promise.all([getMemberDashboard(), getMemberEngagement()])
      setDashboard(nextDashboard)
      setEngagement(nextEngagement)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Your dashboard could not be loaded.')
    }
  }

  useEffect(() => {
    void load()
  }, [])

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
  if (!dashboard || !engagement) return <LoadingState message="Loading your dashboard..." />

  const checkedInToday = dashboard.latestAttendanceDate === gymToday()
  const goal = engagement.monthlyGoal

  return (
    <div className="space-y-4">
      <Card>
        <CardHeader>
          <CardTitle>{dashboard.fullName}</CardTitle>
          <CardDescription>{dashboard.memberCode}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          <div className="flex flex-wrap gap-2">
            <StatusBadge status={dashboard.accountStatus} />
            <StatusBadge status={dashboard.membershipStatus} />
          </div>
          {dashboard.membershipMessage && <p className="text-sm text-muted-foreground">{dashboard.membershipMessage}</p>}
          <p className="text-sm">{engagement.motivationalMessage}</p>
        </CardContent>
      </Card>
      <Button asChild size="lg" className="w-full">
        <Link to="/member/qr">Show my entry QR</Link>
      </Button>
      <section aria-labelledby="fitness-journey-heading" className="space-y-3">
        <h2 id="fitness-journey-heading" className="text-lg font-semibold">Gym visits</h2>
        <div className="grid grid-cols-2 gap-3">
          <Card size="sm">
            <CardHeader>
              <CardTitle className="text-xs text-muted-foreground">Current streak</CardTitle>
            </CardHeader>
            <CardContent className="text-base font-semibold">
              {engagement.currentStreak} {engagement.currentStreak === 1 ? 'day' : 'days'}
            </CardContent>
          </Card>
          <Card size="sm">
            <CardHeader>
              <CardTitle className="text-xs text-muted-foreground">Longest streak</CardTitle>
            </CardHeader>
            <CardContent className="text-base font-semibold">
              {engagement.longestStreak} {engagement.longestStreak === 1 ? 'day' : 'days'}
            </CardContent>
          </Card>
          <Card size="sm">
            <CardHeader>
              <CardTitle className="text-xs text-muted-foreground">This month</CardTitle>
            </CardHeader>
            <CardContent className="text-base font-semibold">{engagement.currentMonthAttendanceCount}</CardContent>
          </Card>
          <Card size="sm">
            <CardHeader>
              <CardTitle className="text-xs text-muted-foreground">Monthly goal</CardTitle>
            </CardHeader>
            <CardContent className="text-base font-semibold">
              {goal.attendanceDays} / {goal.targetDays}
            </CardContent>
          </Card>
        </div>
        <Card>
          <CardHeader>
            <CardTitle>Monthly progress</CardTitle>
            <CardDescription>
              {goal.isComplete
                ? 'Monthly goal complete.'
                : `${goal.remainingDays} more ${goal.remainingDays === 1 ? 'visit' : 'visits'} to reach this month's goal.`}
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-2">
            <div
              className="h-3 overflow-hidden rounded-full bg-muted"
              role="progressbar"
              aria-valuemin={0}
              aria-valuemax={100}
              aria-valuenow={goal.progressPercent}
              aria-label="Monthly attendance goal progress"
            >
              <div className="h-full rounded-full bg-primary" style={{ width: `${goal.progressPercent}%` }} />
            </div>
            <p className="text-sm text-muted-foreground">{goal.progressPercent}% of this month's goal</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle>Achievements</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3 text-sm">
            {engagement.recentAchievements.length === 0 && (
              <p className="text-muted-foreground">Your first visit will unlock the first achievement.</p>
            )}
            {engagement.recentAchievements.map((achievement) => (
              <div key={achievement.code} className="rounded-lg border border-primary/40 px-3 py-2">
                <p className="font-medium">{achievement.name}</p>
                <p className="text-muted-foreground">Awarded {achievement.awardedOnDate}</p>
              </div>
            ))}
            {engagement.nextMilestone && (
              <p>
                Next milestone: <span className="font-medium">{engagement.nextMilestone.name}</span>
              </p>
            )}
            <Button asChild variant="outline" className="w-full">
              <Link to="/member/achievements">View achievements</Link>
            </Button>
          </CardContent>
        </Card>
      </section>
      <div className="grid grid-cols-2 gap-3">
        <Card size="sm">
          <CardHeader>
            <CardTitle className="text-xs text-muted-foreground">Expires</CardTitle>
          </CardHeader>
          <CardContent className="text-base font-semibold">{dashboard.membershipEndDate || '—'}</CardContent>
        </Card>
        <Card size="sm">
          <CardHeader>
            <CardTitle className="text-xs text-muted-foreground">Outstanding</CardTitle>
          </CardHeader>
          <CardContent className={`text-base font-semibold ${dashboard.outstandingAmount > 0 ? 'text-destructive' : 'text-primary'}`}>
            {formatInr(dashboard.outstandingAmount)}
          </CardContent>
        </Card>
        <Card size="sm">
          <CardHeader>
            <CardTitle className="text-xs text-muted-foreground">Total received</CardTitle>
          </CardHeader>
          <CardContent className="text-base font-semibold">{formatInr(dashboard.totalReceived)}</CardContent>
        </Card>
        <Card size="sm" className="col-span-2">
          <CardHeader>
            <CardTitle className="text-xs text-muted-foreground">Latest attendance</CardTitle>
          </CardHeader>
          <CardContent className="space-y-1">
            <p className="text-base font-semibold">{dashboard.latestAttendanceDate || 'No attendance recorded yet.'}</p>
            <p className="text-sm text-muted-foreground">{checkedInToday ? 'Checked in today' : 'Not checked in today'}</p>
          </CardContent>
        </Card>
      </div>
      <Card>
        <CardHeader>
          <CardTitle>Membership</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2 text-sm">
          <p>Plan: {dashboard.currentPlanName || 'None'}</p>
          <p>
            Dates: {dashboard.membershipStartDate || '—'} to {dashboard.membershipEndDate || '—'}
          </p>
        </CardContent>
      </Card>
      <div className="grid gap-3">
        <Button asChild size="lg" className="w-full">
          <Link to="/member/workout">Today's workout</Link>
        </Button>
        <Button asChild size="lg" className="w-full">
          <Link to="/member/progress">My Fitness Journey</Link>
        </Button>
        <Button asChild size="lg" className="w-full">
          <Link to="/member/attendance">Check in</Link>
        </Button>
        <Button asChild variant="outline" className="w-full">
          <Link to="/member/attendance/history">Attendance calendar</Link>
        </Button>
        <Button asChild variant="outline" className="w-full">
          <Link to="/member/payments">Payment history</Link>
        </Button>
      </div>
    </div>
  )
}
