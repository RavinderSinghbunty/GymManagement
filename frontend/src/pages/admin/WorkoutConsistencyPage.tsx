import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  getAdminMemberWorkoutConsistency,
  getAdminWorkoutConsistency,
  type AdminWorkoutConsistencyOverview,
  type MemberWorkoutConsistencyDashboard,
} from '@/api/consistency'
import { monthLabel } from '@/api/engagement'
import { gymToday } from '@/api/memberships'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { PageHeader } from '@/components/ui/page-header'

export function WorkoutConsistencyPage() {
  const today = gymToday()
  const [year, setYear] = useState(Number(today.slice(0, 4)))
  const [month, setMonth] = useState(Number(today.slice(5, 7)))
  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [data, setData] = useState<AdminWorkoutConsistencyOverview | null>(null)
  const [selected, setSelected] = useState<MemberWorkoutConsistencyDashboard | null>(null)
  const [selectedName, setSelectedName] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  async function load(nextPage = page, nextYear = year, nextMonth = month, nextSearch = search) {
    setLoading(true)
    setError(null)
    try {
      setData(
        await getAdminWorkoutConsistency({
          year: nextYear,
          month: nextMonth,
          page: nextPage,
          pageSize: 10,
          search: nextSearch.trim() || undefined,
        }),
      )
      setPage(nextPage)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Workout consistency could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load(1, year, month, search)
    // Initial load only.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  function shiftMonth(delta: number) {
    const next = new Date(year, month - 1 + delta, 1)
    const nextYear = next.getFullYear()
    const nextMonth = next.getMonth() + 1
    const current = new Date(Number(today.slice(0, 4)), Number(today.slice(5, 7)) - 1, 1)
    if (next > current) return
    setYear(nextYear)
    setMonth(nextMonth)
    void load(1, nextYear, nextMonth, search)
  }

  async function inspect(memberId: string, name: string) {
    setError(null)
    try {
      setSelected(await getAdminMemberWorkoutConsistency(memberId))
      setSelectedName(name)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The member summary could not be loaded.')
    }
  }

  return (
    <div className="space-y-4">
      <PageHeader title="Workout Consistency" description="Completed workout sessions for the selected gym month." />
      <div className="flex flex-wrap items-end gap-2">
        <Button type="button" variant="outline" onClick={() => shiftMonth(-1)}>
          Previous month
        </Button>
        <div className="space-y-2">
          <Label htmlFor="consistencyMonth">Month</Label>
          <Input
            id="consistencyMonth"
            type="month"
            value={`${year}-${String(month).padStart(2, '0')}`}
            onChange={(event) => {
              const [nextYear, nextMonth] = event.target.value.split('-').map(Number)
              if (!nextYear || !nextMonth) return
              setYear(nextYear)
              setMonth(nextMonth)
              void load(1, nextYear, nextMonth, search)
            }}
          />
        </div>
        <Button
          type="button"
          variant="outline"
          onClick={() => shiftMonth(1)}
          disabled={year === Number(today.slice(0, 4)) && month === Number(today.slice(5, 7))}
        >
          Next month
        </Button>
        <div className="space-y-2">
          <Label htmlFor="consistencySearch">Member</Label>
          <Input id="consistencySearch" value={search} onChange={(event) => setSearch(event.target.value)} />
        </div>
        <Button type="button" variant="outline" onClick={() => void load(1, year, month, search)}>
          Search
        </Button>
      </div>
      {error && <ErrorState message={error} />}
      {loading && !data && <LoadingState message="Loading workout consistency..." />}
      {data && (
        <>
          <p className="text-sm text-muted-foreground">
            Monthly workout totals for {monthLabel(data.year, data.month)}. Weekly goals, streaks and achievements are not limited to this month.
          </p>
          <div className="grid grid-cols-2 gap-3 xl:grid-cols-3">
            <StatCard label={`Completed workouts · ${monthLabel(data.year, data.month)}`} value={String(data.completedWorkoutsThisMonth)} />
            <StatCard
              label="Members meeting weekly goals · current week"
              hint={data.weeklyGoalPeriodDescription}
              value={String(data.membersMeetingWeeklyGoal)}
            />
            <StatCard
              label={`Average workouts per active member · ${monthLabel(data.year, data.month)}`}
              value={String(data.averageCompletedWorkoutsPerActiveMember)}
            />
            <StatCard
              label="Members maintaining a streak · current"
              hint="Current streak status. Independent of the selected month."
              value={String(data.membersMaintainingStreak)}
            />
            <StatCard
              label="Achievements awarded · all time"
              hint="Lifetime achievement count. Independent of the selected month."
              value={String(data.totalAchievementsAwarded)}
            />
          </div>
          <Card>
            <CardHeader>
              <CardTitle>Monthly completion trend</CardTitle>
            </CardHeader>
            <CardContent className="space-y-1">
              {data.trends.every((item) => item.completedWorkouts === 0) && <EmptyState message="No completed workouts in this month." />}
              {data.trends
                .filter((item) => item.completedWorkouts > 0)
                .map((item) => (
                  <div key={item.date} className="flex justify-between text-sm">
                    <span>{item.date}</span>
                    <span>{item.completedWorkouts}</span>
                  </div>
                ))}
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Members</CardTitle>
            </CardHeader>
            <CardContent className="space-y-2">
              {data.members.items.length === 0 && <EmptyState message="No members match this view." />}
              {data.members.items.map((row) => (
                <div key={row.memberId} className="flex flex-col gap-2 rounded-lg border px-3 py-3 text-sm sm:flex-row sm:items-center sm:justify-between">
                  <div>
                    <p className="font-medium">{row.fullName}</p>
                    <p className="text-muted-foreground">
                      {row.memberCode} · {row.completedThisMonth} in {monthLabel(data.year, data.month)} · current week {row.completedThisWeek}/{row.weeklyTarget} · current streak {row.currentStreak}
                    </p>
                  </div>
                  <Button type="button" variant="outline" onClick={() => void inspect(row.memberId, row.fullName)}>
                    View summary
                  </Button>
                </div>
              ))}
              {data.members.totalCount > data.members.pageSize && (
                <div className="flex gap-2">
                  <Button type="button" variant="outline" disabled={page <= 1} onClick={() => void load(page - 1)}>
                    Previous
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    disabled={page * data.members.pageSize >= data.members.totalCount}
                    onClick={() => void load(page + 1)}
                  >
                    Next
                  </Button>
                </div>
              )}
            </CardContent>
          </Card>
        </>
      )}
      {selected && (
        <Card>
          <CardHeader>
            <CardTitle>{selectedName}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2 text-sm">
            <p>{selected.todayFocus}</p>
            <p>
              Weekly goal {selected.weeklyGoal.completedWorkouts} / {selected.weeklyGoal.targetWorkouts}
            </p>
            <p>
              Streak {selected.streaks.currentStreak} current · {selected.streaks.longestStreak} longest
            </p>
            <p>
              Month consistency {selected.insights.monthlyConsistencyPercent}% · {selected.insights.completedThisMonth} workouts
            </p>
            <p>Achievements earned: {selected.recentAchievements.length > 0 ? selected.recentAchievements.map((item) => item.name).join(', ') : 'None yet'}</p>
            <Button asChild variant="outline">
              <Link to="/admin/members">Back to members</Link>
            </Button>
          </CardContent>
        </Card>
      )}
    </div>
  )
}

function StatCard({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle className="text-sm font-medium text-muted-foreground">{label}</CardTitle>
      </CardHeader>
      <CardContent className="space-y-1">
        <p className="text-2xl font-semibold">{value}</p>
        {hint && <p className="text-xs text-muted-foreground">{hint}</p>}
      </CardContent>
    </Card>
  )
}
