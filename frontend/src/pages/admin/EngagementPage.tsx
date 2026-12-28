import { useEffect, useState } from 'react'
import { getAdminEngagement, monthLabel, type AdminEngagementOverview } from '@/api/engagement'
import { gymToday } from '@/api/memberships'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { PageHeader } from '@/components/ui/page-header'

export function EngagementPage() {
  const today = gymToday()
  const [year, setYear] = useState(Number(today.slice(0, 4)))
  const [month, setMonth] = useState(Number(today.slice(5, 7)))
  const [page, setPage] = useState(1)
  const [data, setData] = useState<AdminEngagementOverview | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  async function load(nextPage = page, nextYear = year, nextMonth = month) {
    setLoading(true)
    setError(null)
    try {
      setData(await getAdminEngagement({ year: nextYear, month: nextMonth, page: nextPage, pageSize: 10 }))
      setPage(nextPage)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Member activity could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load(1, year, month)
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
    void load(1, nextYear, nextMonth)
  }

  return (
    <div className="space-y-4">
      <PageHeader title="Member Activity" description="Attendance consistency for the selected gym month." />
      <div className="flex flex-wrap items-end gap-2">
        <Button type="button" variant="outline" onClick={() => shiftMonth(-1)}>
          Previous month
        </Button>
        <div className="space-y-2">
          <Label htmlFor="engagementMonth">Month</Label>
          <Input
            id="engagementMonth"
            type="month"
            value={`${year}-${String(month).padStart(2, '0')}`}
            onChange={(event) => {
              const [nextYear, nextMonth] = event.target.value.split('-').map(Number)
              if (!nextYear || !nextMonth) return
              setYear(nextYear)
              setMonth(nextMonth)
              void load(1, nextYear, nextMonth)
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
      </div>
      {error && <ErrorState message={error} />}
      {loading && !data && <LoadingState message="Loading member activity..." />}
      {data && (
        <>
          <p className="text-sm text-muted-foreground">
            {monthLabel(data.year, data.month)} · Goal {data.targetDays} days
          </p>
          <div className="grid grid-cols-2 gap-3 xl:grid-cols-4">
            <StatCard label="Members with attendance" value={String(data.membersWithAttendance)} />
            <StatCard label="Average days per active member" value={String(data.averageAttendanceDaysPerActiveMember)} />
            <StatCard label="Monthly goal achieved" value={String(data.membersWhoAchievedGoal)} />
            <StatCard label="Members maintaining a streak" value={String(data.membersMaintainingStreak)} />
          </div>
          <MemberTable
            title="Top attendance"
            empty="No attendance recorded for this month."
            rows={data.topAttendanceMembers.items}
            value={(row) => `${row.attendanceDays} ${row.attendanceDays === 1 ? 'day' : 'days'}`}
          />
          <MemberTable
            title="Highest streaks"
            empty="No attendance streaks to show yet."
            rows={data.highestStreakMembers.items}
            value={(row) => `${row.currentStreak} current · ${row.longestStreak} longest`}
          />
          {(data.topAttendanceMembers.totalCount > data.topAttendanceMembers.pageSize ||
            data.highestStreakMembers.totalCount > data.highestStreakMembers.pageSize) && (
            <div className="flex gap-2">
              <Button type="button" variant="outline" disabled={page <= 1} onClick={() => void load(page - 1)}>
                Previous
              </Button>
              <Button
                type="button"
                variant="outline"
                disabled={
                  page * data.topAttendanceMembers.pageSize >= data.topAttendanceMembers.totalCount &&
                  page * data.highestStreakMembers.pageSize >= data.highestStreakMembers.totalCount
                }
                onClick={() => void load(page + 1)}
              >
                Next
              </Button>
            </div>
          )}
        </>
      )}
    </div>
  )
}

function StatCard({ label, value }: { label: string; value: string }) {
  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle className="text-sm font-medium text-muted-foreground">{label}</CardTitle>
      </CardHeader>
      <CardContent className="text-2xl font-semibold">{value}</CardContent>
    </Card>
  )
}

function MemberTable({
  title,
  empty,
  rows,
  value,
}: {
  title: string
  empty: string
  rows: AdminEngagementOverview['topAttendanceMembers']['items']
  value: (row: AdminEngagementOverview['topAttendanceMembers']['items'][number]) => string
}) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>{title}</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {rows.length === 0 && <EmptyState message={empty} />}
        {rows.map((row) => (
          <div key={row.memberId} className="flex items-center justify-between gap-3 rounded-lg border px-3 py-2 text-sm">
            <div>
              <p className="font-medium">{row.fullName}</p>
              <p className="text-muted-foreground">{row.memberCode}</p>
            </div>
            <p>{value(row)}</p>
          </div>
        ))}
      </CardContent>
    </Card>
  )
}
