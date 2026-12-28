import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatAttendanceMethod } from '@/api/attendance'
import { formatGymTime, getMemberCalendar, type MemberCalendar } from '@/api/engagement'
import { getMemberAttendancePortal, type MemberPortalAttendance } from '@/api/memberPortal'
import { AttendanceCalendar } from '@/components/member/AttendanceCalendar'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ErrorState, LoadingState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function MemberAttendanceHistoryPage() {
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [page, setPage] = useState(1)
  const [data, setData] = useState<MemberPortalAttendance | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [calendar, setCalendar] = useState<MemberCalendar | null>(null)
  const [calendarError, setCalendarError] = useState<string | null>(null)

  async function loadCalendar(year?: number, month?: number) {
    setCalendarError(null)
    try {
      setCalendar(await getMemberCalendar(year, month))
    } catch (cause) {
      setCalendarError(cause instanceof Error ? cause.message : 'The attendance calendar could not be loaded.')
    }
  }

  async function load(nextPage = page) {
    setLoading(true)
    setError(null)
    try {
      setData(
        await getMemberAttendancePortal({
          from: from || undefined,
          to: to || undefined,
          page: nextPage,
          pageSize: 10,
        }),
      )
      setPage(nextPage)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Attendance history could not be loaded.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void load(1)
    void loadCalendar()
    // Initial load only.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  function shiftMonth(delta: number) {
    if (!calendar) return
    const next = new Date(calendar.year, calendar.month - 1 + delta, 1)
    void loadCalendar(next.getFullYear(), next.getMonth() + 1)
  }

  return (
    <div className="space-y-4">
      <Card>
        <CardHeader>
          <CardTitle>My Attendance</CardTitle>
          <CardDescription>Attendance records cannot be changed from this screen.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-2 text-sm">
          {loading && !data && <p className="text-muted-foreground">Loading attendance...</p>}
          {data && (
            <>
              <p>
                Today:{' '}
                {data.checkedInToday
                  ? `Checked in${data.todayCheckInAtUtc ? ` at ${formatGymTime(data.todayCheckInAtUtc)}` : ''}`
                  : 'Not checked in'}
              </p>
              <p>This month: {data.currentMonthAttendanceCount}</p>
            </>
          )}
          <Button asChild>
            <Link to="/member/attendance">Open check-in</Link>
          </Button>
        </CardContent>
      </Card>
      <Card className="max-sm:-mx-2">
        <CardHeader>
          <CardTitle>My Fitness Journey</CardTitle>
          <CardDescription>Highlighted days show recorded visits. Other days simply have no attendance record.</CardDescription>
        </CardHeader>
        <CardContent className="max-sm:px-1">
          {calendarError && (
            <div className="space-y-3">
              <ErrorState message={calendarError} />
              <Button type="button" variant="outline" onClick={() => void loadCalendar(calendar?.year, calendar?.month)}>
                Retry
              </Button>
            </div>
          )}
          {!calendar && !calendarError && <LoadingState message="Loading calendar..." />}
          {calendar && <AttendanceCalendar calendar={calendar} onPrevious={() => shiftMonth(-1)} onNext={() => shiftMonth(1)} />}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>History</CardTitle>
        </CardHeader>
        <CardContent className="space-y-3">
          <div className="grid gap-3 sm:grid-cols-2">
            <div className="space-y-2">
              <Label htmlFor="from">From</Label>
              <Input id="from" type="date" value={from} onChange={(event) => setFrom(event.target.value)} />
            </div>
            <div className="space-y-2">
              <Label htmlFor="to">To</Label>
              <Input id="to" type="date" value={to} onChange={(event) => setTo(event.target.value)} />
            </div>
          </div>
          <Button type="button" variant="outline" onClick={() => void load(1)}>
            Filter
          </Button>
          {error && <p className="text-sm text-destructive">{error}</p>}
          {data?.history.items.length === 0 && <p className="text-sm text-muted-foreground">No attendance in this range.</p>}
          {data?.history.items.map((record) => (
            <div key={record.id} className="rounded-lg border px-3 py-2">
              <p className="text-sm font-medium">{record.attendanceDate}</p>
              <p className="text-xs text-muted-foreground">
                {formatAttendanceMethod(record.method)} · {formatGymTime(record.checkInAtUtc)}
              </p>
            </div>
          ))}
          {data && data.history.totalCount > data.history.pageSize && (
            <div className="flex gap-2">
              <Button type="button" variant="outline" disabled={page <= 1} onClick={() => void load(page - 1)}>
                Previous
              </Button>
              <Button
                type="button"
                variant="outline"
                disabled={page * data.history.pageSize >= data.history.totalCount}
                onClick={() => void load(page + 1)}
              >
                Next
              </Button>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
