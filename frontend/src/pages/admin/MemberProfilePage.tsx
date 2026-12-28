import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import {
  deactivateMember,
  getMember,
  getMemberPhoto,
  reactivateMember,
  resetMemberPin,
  revokeMemberDevice,
  type MemberDetails,
} from '@/api/members'
import {
  formatDuration,
  formatInr,
  listMemberSubscriptions,
  type MemberSubscriptionHistory,
} from '@/api/memberships'
import { formatPaymentMethod, formatPaymentStatus, getMemberPayments, type MemberFeeSummary } from '@/api/payments'
import { formatAttendanceMethod, listMemberAttendance, type AttendanceRecord } from '@/api/attendance'
import { getMemberWorkoutHistory, type MemberWorkoutAssignmentHistory } from '@/api/workouts'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { LoadingState } from '@/components/ui/feedback'

const tabs = ['Profile', 'Membership', 'Payments', 'Attendance', 'Workouts'] as const

export function MemberProfilePage() {
  const { id } = useParams()
  const [member, setMember] = useState<MemberDetails | null>(null)
  const [photoUrl, setPhotoUrl] = useState<string | null>(null)
  const [tab, setTab] = useState<(typeof tabs)[number]>('Profile')
  const [pin, setPin] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [membership, setMembership] = useState<MemberSubscriptionHistory | null>(null)
  const [fees, setFees] = useState<MemberFeeSummary | null>(null)
  const [attendance, setAttendance] = useState<AttendanceRecord[]>([])
  const [workouts, setWorkouts] = useState<MemberWorkoutAssignmentHistory | null>(null)

  async function load(memberId: string) {
    const details = await getMember(memberId)
    setMember(details)
    setMembership(await listMemberSubscriptions(memberId))
    setFees(await getMemberPayments(memberId))
    setAttendance(await listMemberAttendance(memberId))
    setWorkouts(await getMemberWorkoutHistory(memberId))
    if (details.hasPhoto) {
      const blob = await getMemberPhoto(memberId)
      setPhotoUrl(URL.createObjectURL(blob))
    } else {
      setPhotoUrl(null)
    }
  }

  useEffect(() => {
    if (!id) return
    load(id).catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Member could not be loaded.'))
  }, [id])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!member || !id) return <LoadingState message="Loading member..." />

  return (
    <div className="space-y-4">
      <div className="flex flex-col gap-3 md:flex-row md:items-start md:justify-between">
        <div>
          <p className="text-sm text-muted-foreground">{member.memberCode}</p>
          <h2 className="text-2xl font-semibold">{member.fullName}</h2>
          <Badge className="mt-2" variant={member.accountStatus === 'Active' ? 'default' : 'secondary'}>
            {member.accountStatus}
          </Badge>
        </div>
        <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap">
          <Button asChild variant="outline" className="w-full sm:w-auto">
            <Link to={`/admin/members/${member.id}/edit`}>Edit</Link>
          </Button>
          {member.accountStatus === 'Active' ? (
            <Button
              type="button"
              variant="outline"
              className="w-full sm:w-auto"
              onClick={() => {
                if (!window.confirm(`Deactivate ${member.fullName}?`)) return
                void deactivateMember(member.id).then(() => load(member.id))
              }}
            >
              Deactivate
            </Button>
          ) : (
            <Button type="button" variant="outline" className="w-full sm:w-auto" onClick={() => void reactivateMember(member.id).then(() => load(member.id))}>
              Reactivate
            </Button>
          )}
          <Button
            type="button"
            className="col-span-2 w-full sm:col-span-1 sm:w-auto"
            onClick={() => {
              if (!window.confirm('Reset this member PIN? Existing devices will be revoked.')) return
              void resetMemberPin(member.id).then((result) => {
                setPin(result.initialPin)
                return load(member.id)
              })
            }}
          >
            Reset PIN
          </Button>
        </div>
      </div>

      {pin && (
        <Card>
          <CardHeader>
            <CardTitle>New initial PIN</CardTitle>
            <CardDescription>Share this PIN with the member. Existing devices were revoked.</CardDescription>
          </CardHeader>
          <CardContent className="text-2xl font-semibold tracking-widest">{pin}</CardContent>
        </Card>
      )}

      <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
        {tabs.map((item) => (
          <Button key={item} type="button" className="w-full" variant={tab === item ? 'default' : 'outline'} onClick={() => setTab(item)}>
            {item}
          </Button>
        ))}
      </div>

      {tab === 'Membership' ? (
        <MembershipSection member={member} membership={membership} />
      ) : tab === 'Payments' ? (
        <PaymentsSection fees={fees} />
      ) : tab === 'Attendance' ? (
        <AttendanceSection attendance={attendance} />
      ) : tab === 'Workouts' ? (
        <WorkoutSection memberId={member.id} history={workouts} />
      ) : tab !== 'Profile' ? (
        <Card>
          <CardHeader>
            <CardTitle>{tab}</CardTitle>
            <CardDescription>This module will be added in a later stage.</CardDescription>
          </CardHeader>
        </Card>
      ) : (
        <div className="grid gap-4 lg:grid-cols-[220px_1fr]">
          <Card>
            <CardHeader>
              <CardTitle>Photo</CardTitle>
            </CardHeader>
            <CardContent>
              {photoUrl ? (
                <img src={photoUrl} alt={member.fullName} className="h-40 w-40 rounded-lg object-cover" />
              ) : (
                <p className="text-sm text-muted-foreground">No photo uploaded.</p>
              )}
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Personal information</CardTitle>
            </CardHeader>
            <CardContent className="grid gap-3 md:grid-cols-2">
              <Info label="Member ID" value={member.memberCode} />
              <Info label="Mobile" value={member.mobileNumber} />
              <Info label="Email" value={member.email} />
              <Info label="Date of birth" value={member.dateOfBirth} />
              <Info label="Gender" value={member.gender} />
              <Info label="Joining date" value={member.joiningDate} />
              <Info label="Account status" value={member.accountStatus} />
              <Info label="Account" value={member.hasAccount ? 'Created' : 'Missing'} />
              <Info label="Address" value={member.address} />
              <Info label="Emergency contact" value={[member.emergencyContactName, member.emergencyContactPhone].filter(Boolean).join(' · ')} />
            </CardContent>
          </Card>
          <Card className="lg:col-span-2">
            <CardHeader>
              <CardTitle>Remembered devices</CardTitle>
              <CardDescription>Remembered phones used for QR attendance. Revoking a device requires the member to activate again.</CardDescription>
            </CardHeader>
            <CardContent className="space-y-2">
              {member.devices.length === 0 && <p className="text-sm text-muted-foreground">No remembered devices.</p>}
              {member.devices.map((device) => (
                <div key={device.id} className="flex items-center justify-between rounded-lg border px-3 py-2">
                  <div>
                    <p className="text-sm font-medium">{device.deviceName}</p>
                    <p className="text-xs text-muted-foreground">{device.isRevoked ? 'Revoked' : 'Active'}</p>
                  </div>
                  {!device.isRevoked && (
                    <Button
                      type="button"
                      variant="outline"
                      onClick={() => {
                        if (!window.confirm(`Revoke ${device.deviceName}?`)) return
                        void revokeMemberDevice(member.id, device.id).then(() => load(member.id))
                      }}
                    >
                      Revoke
                    </Button>
                  )}
                </div>
              ))}
            </CardContent>
          </Card>
        </div>
      )}
    </div>
  )
}

function MembershipSection({
  member,
  membership,
}: {
  member: MemberDetails
  membership: MemberSubscriptionHistory | null
}) {
  const current = membership?.current
  const history = membership?.subscriptions ?? []
  const latestRenewable = history.find(
    (item) => !item.nextSubscriptionId && (item.status === 'Active' || item.status === 'Expired' || item.status === 'Scheduled'),
  )

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap gap-2">
        {member.accountStatus === 'Active' && (
          <Button asChild>
            <Link to={`/admin/members/${member.id}/subscriptions/new`}>Assign membership</Link>
          </Button>
        )}
        {latestRenewable && (
          <Button asChild variant="outline">
            <Link to={`/admin/subscriptions/${latestRenewable.id}/renew`}>Renew membership</Link>
          </Button>
        )}
      </div>
      {member.accountStatus !== 'Active' && (
        <p className="text-sm text-muted-foreground">Reactivate this member before assigning a new subscription.</p>
      )}
      <Card>
        <CardHeader>
          <CardTitle>Current subscription</CardTitle>
          <CardDescription>Subscription status is independent of the member account status.</CardDescription>
        </CardHeader>
        <CardContent>
          {current ? (
            <div className="grid gap-3 md:grid-cols-2">
              <Info label="Plan" value={current.planName} />
              <Info label="Status" value={current.status} />
              <Info label="Start date" value={current.startDate} />
              <Info label="End date" value={current.endDate} />
              <Info label="Agreed price" value={formatInr(current.agreedPrice)} />
              <Info label="Duration" value={formatDuration(current.durationValue, current.durationUnit)} />
              <div className="md:col-span-2">
                <Link className="text-sm underline" to={`/admin/subscriptions/${current.id}`}>
                  View subscription details
                </Link>
              </div>
            </div>
          ) : (
            <p className="text-sm text-muted-foreground">No current subscription.</p>
          )}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Subscription history</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {history.length === 0 && <p className="text-sm text-muted-foreground">No subscriptions yet.</p>}
          {history.map((item) => (
            <div key={item.id} className="flex flex-col gap-2 rounded-lg border px-3 py-2 md:flex-row md:items-center md:justify-between">
              <div>
                <p className="text-sm font-medium">
                  {item.planName} · {item.status}
                </p>
                <p className="text-xs text-muted-foreground">
                  {item.startDate} to {item.endDate} · {formatInr(item.agreedPrice)}
                  {item.previousSubscriptionId ? ' · Renewal' : ''}
                </p>
              </div>
              <Button asChild size="sm" variant="outline">
                <Link to={`/admin/subscriptions/${item.id}`}>View details</Link>
              </Button>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}

function PaymentsSection({ fees }: { fees: MemberFeeSummary | null }) {
  const payable = fees?.subscriptions.find((item) => item.canRecordPayment)

  return (
    <div className="space-y-4">
      {payable && (
        <Button asChild>
          <Link to={`/admin/payments/new?subscriptionId=${payable.subscriptionId}`}>Record payment</Link>
        </Button>
      )}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <SummaryCard label="Total charges" value={fees ? formatInr(fees.totalCharges) : '—'} />
        <SummaryCard label="Payments received" value={fees ? formatInr(fees.totalReceived) : '—'} />
        <SummaryCard label="Refunds" value={fees ? formatInr(fees.totalRefunded) : '—'} />
        <SummaryCard label="Outstanding" value={fees ? formatInr(fees.outstandingAmount) : '—'} />
      </div>
      <Card>
        <CardHeader>
          <CardTitle>Subscription fee status</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {(fees?.subscriptions ?? []).map((item) => (
            <div key={item.subscriptionId} className="flex flex-col gap-2 rounded-lg border px-3 py-2 md:flex-row md:items-center md:justify-between">
              <div>
                <p className="text-sm font-medium">{item.planName} · {formatPaymentStatus(item.paymentStatus)}</p>
                <p className="text-xs text-muted-foreground">
                  Fee {formatInr(item.agreedPrice)} · Outstanding {formatInr(item.outstandingAmount)}
                </p>
              </div>
              {item.canRecordPayment && (
                <Button asChild size="sm" variant="outline">
                  <Link to={`/admin/payments/new?subscriptionId=${item.subscriptionId}`}>Record payment</Link>
                </Button>
              )}
            </div>
          ))}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Payment history</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {(fees?.payments ?? []).length === 0 && <p className="text-sm text-muted-foreground">No payments recorded.</p>}
          {(fees?.payments ?? []).map((payment) => (
            <div key={payment.id} className="flex flex-col gap-2 rounded-lg border px-3 py-2 md:flex-row md:items-center md:justify-between">
              <div>
                <p className="text-sm font-medium">{payment.receiptNumber} · {formatInr(payment.amount)}</p>
                <p className="text-xs text-muted-foreground">
                  {formatPaymentMethod(payment.method)} · {payment.planName} · {new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}
                  {payment.transactionReference ? ` · ${payment.transactionReference}` : ''}
                  {payment.isReversed ? ' · Reversed' : ''}
                </p>
              </div>
              <div className="flex gap-2">
                <Button asChild size="sm" variant="outline">
                  <Link to={`/admin/payments/${payment.id}`}>Details</Link>
                </Button>
                <Button asChild size="sm" variant="outline">
                  <Link to={`/admin/payments/${payment.id}/receipt`}>Receipt</Link>
                </Button>
              </div>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}

function WorkoutSection({ memberId, history }: { memberId: string; history: MemberWorkoutAssignmentHistory | null }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>Workout assignments</CardTitle>
        <CardDescription>Current and previous self-guided workout plans.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <Button asChild variant="outline">
          <Link to={`/admin/workout-assignments?memberId=${memberId}`}>Manage assignment</Link>
        </Button>
        {history?.current ? (
          <div className="rounded-lg border px-3 py-2">
            <p className="text-sm font-medium">{history.current.planName}</p>
            <p className="text-xs text-muted-foreground">Version {history.current.versionNumber} · starts {history.current.startDate}</p>
          </div>
        ) : (
          <p className="text-sm text-muted-foreground">No current workout plan is assigned.</p>
        )}
        {history?.history.map((item) => (
          <div key={item.id} className="rounded-lg border px-3 py-2">
            <p className="text-sm font-medium">{item.planName}</p>
            <p className="text-xs text-muted-foreground">
              Version {item.versionNumber} · {item.status} · {item.startDate}
            </p>
          </div>
        ))}
      </CardContent>
    </Card>
  )
}

function AttendanceSection({ attendance }: { attendance: AttendanceRecord[] }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>Attendance history</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {attendance.length === 0 && <p className="text-sm text-muted-foreground">No attendance recorded.</p>}
        {attendance.map((record) => (
          <div key={record.id} className="rounded-lg border px-3 py-2">
            <p className="text-sm font-medium">{record.attendanceDate}</p>
            <p className="text-xs text-muted-foreground">
              {formatAttendanceMethod(record.method)} · {new Date(record.checkInAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}
              {record.isCorrected ? ' · Corrected' : ''}
            </p>
          </div>
        ))}
      </CardContent>
    </Card>
  )
}

function SummaryCard({ label, value }: { label: string; value: string }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>{label}</CardTitle>
      </CardHeader>
      <CardContent className="text-2xl font-semibold">{value}</CardContent>
    </Card>
  )
}

function Info({ label, value }: { label: string; value?: string | null }) {
  return (
    <div>
      <p className="text-sm text-muted-foreground">{label}</p>
      <p className="text-sm font-medium">{value || '—'}</p>
    </div>
  )
}
