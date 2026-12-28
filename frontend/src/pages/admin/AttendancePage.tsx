import { useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import {
  correctAttendance,
  formatAttendanceMethod,
  getAttendanceSummary,
  listAttendance,
  recordManualAttendance,
  type AttendanceRecord,
} from '@/api/attendance'
import { formatGymTime, parseUtcTimestamp } from '@/api/engagement'
import { listMembers, type MemberListItem } from '@/api/members'
import { gymToday } from '@/api/memberships'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { BottomSheet } from '@/components/ui/bottom-sheet'
import { PageHeader } from '@/components/ui/page-header'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { DataCard, DesktopOnly, MobileOnly, PaginationBar } from '@/components/ui/mobile-list'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Textarea } from '@/components/ui/textarea'

export function AttendancePage() {
  const today = gymToday()
  const [date, setDate] = useState(today)
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [items, setItems] = useState<AttendanceRecord[]>([])
  const [totalPages, setTotalPages] = useState(1)
  const [count, setCount] = useState(0)
  const [members, setMembers] = useState<MemberListItem[]>([])
  const [memberId, setMemberId] = useState('')
  const [correcting, setCorrecting] = useState<AttendanceRecord | null>(null)
  const [correctedAt, setCorrectedAt] = useState('')
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [savingManual, setSavingManual] = useState(false)
  const [savingCorrection, setSavingCorrection] = useState(false)
  const debouncedSearch = useDebouncedValue(search)

  async function load() {
    const [list, summary] = await Promise.all([
      listAttendance({ search: debouncedSearch, date, page, pageSize: 10 }),
      getAttendanceSummary(date),
    ])
    setItems(list.items)
    setTotalPages(Math.max(list.totalPages, 1))
    setCount(summary.checkInCount)
    setError(null)
  }

  useEffect(() => {
    load().catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Attendance could not be loaded.'))
  }, [debouncedSearch, date, page])

  useEffect(() => {
    listMembers({ page: 1, pageSize: 100, sortBy: 'fullName' })
      .then((result) => setMembers(result.items))
      .catch(() => undefined)
  }, [])

  async function onManual(event: FormEvent) {
    event.preventDefault()
    if (!memberId || savingManual) return
    setSavingManual(true)
    try {
      await recordManualAttendance({ memberId })
      await load()
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Manual attendance could not be recorded.')
    } finally {
      setSavingManual(false)
    }
  }

  async function onCorrect(event: FormEvent) {
    event.preventDefault()
    if (!correcting || savingCorrection) return
    setSavingCorrection(true)
    try {
      await correctAttendance(correcting.id, { checkInAtUtc: new Date(correctedAt).toISOString(), reason })
      setCorrecting(null)
      setReason('')
      await load()
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Attendance could not be corrected.')
    } finally {
      setSavingCorrection(false)
    }
  }

  function startCorrection(record: AttendanceRecord) {
    setCorrecting(record)
    setCorrectedAt(toLocalInput(record.checkInAtUtc))
    setReason(record.correctionReason ?? '')
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title="Attendance"
        description="Today and historical gym check-ins."
        actions={
          <>
            <Button asChild variant="outline" className="w-full sm:w-auto">
              <Link to="/admin/kiosks">Attendance kiosks</Link>
            </Button>
            <Button asChild variant="outline" className="w-full sm:w-auto">
              <Link to="/admin/attendance/qr">Gym QR code</Link>
            </Button>
          </>
        }
      />
      <div className="grid grid-cols-2 gap-3">
        <Card size="sm">
          <CardHeader>
            <CardTitle>Check-ins</CardTitle>
          </CardHeader>
          <CardContent className="text-3xl font-semibold">{count}</CardContent>
        </Card>
        <Card size="sm">
          <CardHeader>
            <CardTitle>Selected date</CardTitle>
          </CardHeader>
          <CardContent className="text-lg font-medium">{date}</CardContent>
        </Card>
      </div>
      <div className="grid gap-3 md:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor="attendanceSearch">Search</Label>
          <Input id="attendanceSearch" placeholder="Name or member code" value={search} onChange={(event) => { setPage(1); setSearch(event.target.value) }} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="attendanceDate">Attendance date</Label>
          <Input id="attendanceDate" type="date" value={date} onChange={(event) => { setPage(1); setDate(event.target.value) }} />
        </div>
      </div>
      {error && <ErrorState message={error} />}
      <Card>
        <CardHeader>
          <CardTitle>Manual attendance</CardTitle>
        </CardHeader>
        <CardContent>
          <form className="grid gap-3" onSubmit={(event) => void onManual(event)}>
            <Label htmlFor="manualMember">Member</Label>
            <select id="manualMember" className="native-select" value={memberId} onChange={(event) => setMemberId(event.target.value)}>
              <option value="">Select member</option>
              {members.map((member) => (
                <option key={member.id} value={member.id}>
                  {member.fullName} · {member.memberCode}
                </option>
              ))}
            </select>
            <Button type="submit" className="w-full sm:w-auto" disabled={!memberId || savingManual}>
              {savingManual ? 'Recording...' : 'Record attendance'}
            </Button>
          </form>
        </CardContent>
      </Card>
      {items.length === 0 && !error && <EmptyState message="No attendance recorded for this date." />}
      <MobileOnly>
        {items.map((record) => (
          <DataCard
            key={record.id}
            actions={
              <Button type="button" variant="outline" className="w-full" onClick={() => startCorrection(record)}>
                Correct
              </Button>
            }
          >
            <Link className="text-base font-semibold" to={`/admin/members/${record.memberId}`}>
              {record.memberName}
            </Link>
            <p className="text-sm text-muted-foreground">{record.memberCode}</p>
            <p className="text-sm">
              {formatAttendanceMethod(record.method)}
              {record.isCorrected ? ' · Corrected' : ''}
            </p>
            <p className="text-sm text-muted-foreground">
              {record.attendanceDate} · {formatGymTime(record.checkInAtUtc)}
            </p>
          </DataCard>
        ))}
      </MobileOnly>
      <DesktopOnly>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Member</TableHead>
              <TableHead>Date</TableHead>
              <TableHead>Time</TableHead>
              <TableHead>Method</TableHead>
              <TableHead></TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((record) => (
              <TableRow key={record.id}>
                <TableCell>
                  <Link className="hover:underline" to={`/admin/members/${record.memberId}`}>
                    {record.memberName}
                  </Link>
                  <p className="text-xs text-muted-foreground">{record.memberCode}</p>
                </TableCell>
                <TableCell>{record.attendanceDate}</TableCell>
                <TableCell>{formatGymTime(record.checkInAtUtc)}</TableCell>
                <TableCell>
                  {formatAttendanceMethod(record.method)}
                  {record.isCorrected && <Badge className="ml-2" variant="secondary">Corrected</Badge>}
                </TableCell>
                <TableCell>
                  <Button type="button" size="sm" variant="outline" onClick={() => startCorrection(record)}>
                    Correct
                  </Button>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </DesktopOnly>
      <PaginationBar
        page={page}
        totalPages={totalPages}
        onPrevious={() => setPage((current) => current - 1)}
        onNext={() => setPage((current) => current + 1)}
      />
      <BottomSheet title="Correct attendance" open={Boolean(correcting)} onClose={() => setCorrecting(null)}>
        {correcting && (
          <form className="grid gap-3" onSubmit={(event) => void onCorrect(event)}>
            <p className="text-sm text-muted-foreground">
              Original: {correcting.originalAttendanceDate} · {formatAttendanceMethod(correcting.originalMethod)}
            </p>
            <div className="space-y-2">
              <Label htmlFor="correctedAt">Corrected check-in</Label>
              <Input id="correctedAt" type="datetime-local" value={correctedAt} onChange={(event) => setCorrectedAt(event.target.value)} required />
            </div>
            <div className="space-y-2">
              <Label htmlFor="reason">Reason</Label>
              <Textarea id="reason" value={reason} onChange={(event) => setReason(event.target.value)} required />
            </div>
            <FormActions inset="sheet">
              <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={savingCorrection}>
                {savingCorrection ? 'Saving...' : 'Save correction'}
              </Button>
              <Button type="button" variant="outline" onClick={() => setCorrecting(null)}>
                Cancel
              </Button>
            </FormActions>
          </form>
        )}
      </BottomSheet>
    </div>
  )
}

function toLocalInput(value: string) {
  const date = parseUtcTimestamp(value)
  const local = new Date(date.getTime() - date.getTimezoneOffset() * 60000)
  return local.toISOString().slice(0, 16)
}
