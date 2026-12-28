import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { CalendarCheck, UserPlus, Wallet, CircleAlert } from 'lucide-react'
import { getAttendanceSummary } from '@/api/attendance'
import { formatInr, getMembershipSummary, gymToday, type MembershipSummary } from '@/api/memberships'
import { getFinancialSummary, type FinancialSummary } from '@/api/payments'
import { useAuth } from '@/auth/AuthContext'
import { PageHeader } from '@/components/ui/page-header'
import { ErrorState, LoadingState } from '@/components/ui/feedback'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'

const membershipCards: { key: keyof MembershipSummary; label: string }[] = [
  { key: 'totalActiveMembers', label: 'Active members' },
  { key: 'currentlyActiveSubscriptions', label: 'Active subscriptions' },
  { key: 'expiredSubscriptions', label: 'Expired subscriptions' },
  { key: 'subscriptionsExpiringWithin7Days', label: 'Expiring in 7 days' },
]

const quickActions = [
  { to: '/admin/members/new', label: 'Add member', icon: UserPlus },
  { to: '/admin/members', label: 'Collect payment', icon: Wallet },
  { to: '/admin/attendance', label: 'Record attendance', icon: CalendarCheck },
  { to: '/admin/engagement', label: 'Member Activity', icon: CalendarCheck },
  { to: '/admin/reports', label: 'Outstanding fees', icon: CircleAlert },
]

export function DashboardPage() {
  const { user } = useAuth()
  const [summary, setSummary] = useState<MembershipSummary | null>(null)
  const [financial, setFinancial] = useState<FinancialSummary | null>(null)
  const [attendanceCount, setAttendanceCount] = useState<number | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    Promise.all([getMembershipSummary(), getFinancialSummary(), getAttendanceSummary(gymToday())])
      .then(([membership, money, attendance]) => {
        setSummary(membership)
        setFinancial(money)
        setAttendanceCount(attendance.checkInCount)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Dashboard could not be loaded.'))
      .finally(() => setLoading(false))
  }, [])

  return (
    <div className="space-y-5">
      <PageHeader
        title={`Welcome${user?.userName ? `, ${user.userName}` : ''}`}
        description="Today’s club operations for ARYA FITNESS."
      />
      {error && <ErrorState message={error} />}
      {loading && !summary && <LoadingState message="Loading dashboard..." />}
      <section className="space-y-3">
        <h3 className="text-base font-semibold">Quick actions</h3>
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          {quickActions.map((action) => {
            const Icon = action.icon
            return (
              <Button key={action.to} asChild variant="outline" className="h-auto min-h-16 flex-col gap-2 py-3">
                <Link to={action.to}>
                  <Icon className="size-5" />
                  {action.label}
                </Link>
              </Button>
            )
          })}
        </div>
      </section>
      <div className="grid grid-cols-2 gap-3 xl:grid-cols-4">
        {membershipCards.map((card) => (
          <StatCard key={card.key} label={card.label} value={summary ? String(summary[card.key]) : '—'} />
        ))}
        <StatCard label="Today's collection" value={financial ? formatInr(financial.collectedToday) : '—'} />
        <StatCard label="Monthly collection" value={financial ? formatInr(financial.collectedThisMonth) : '—'} />
        <StatCard
          label="Outstanding fees"
          value={financial ? formatInr(financial.totalOutstanding) : '—'}
          highlight={Boolean(financial && financial.totalOutstanding > 0)}
        />
        <StatCard label="Today's attendance" value={attendanceCount === null ? '—' : String(attendanceCount)} />
      </div>
    </div>
  )
}

function StatCard({ label, value, highlight = false }: { label: string; value: string; highlight?: boolean }) {
  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle className="text-sm font-medium text-muted-foreground">{label}</CardTitle>
      </CardHeader>
      <CardContent className={`text-2xl font-semibold tracking-tight sm:text-3xl ${highlight ? 'text-primary' : 'text-foreground'}`}>
        {value}
      </CardContent>
    </Card>
  )
}
