import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import {
  deactivateMember,
  getMember,
  reactivateMember,
  resetMemberPin,
  revokeMemberDevice,
  type MemberDetails,
} from '@/api/members'
import { MemberPhoto } from '@/components/members/MemberPhoto'
import {
  formatDuration,
  formatInr,
  listMemberSubscriptions,
  type MemberSubscriptionHistory,
} from '@/api/memberships'
import { formatPaymentMethod, formatPaymentStatus, getMemberPayments, type MemberFeeSummary } from '@/api/payments'
import { formatAttendanceMethod, listMemberAttendance, type AttendanceRecord } from '@/api/attendance'
import { formatGymTime } from '@/api/engagement'
import { getMemberWorkoutHistory, type MemberWorkoutAssignmentHistory } from '@/api/workouts'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { FailureNotice } from '@/components/ui/failure-notice'
import { ErrorState, LoadingState } from '@/components/ui/feedback'
import { describeFailure, expectResponse } from '@/lib/api-failure'
import { useApiResource, type ApiResource } from '@/lib/use-api-resource'

const tabs = ['Profile', 'Membership', 'Payments', 'Attendance', 'Workouts'] as const

const loadMember = async (id: string) => {
  const member = await getMember(id)
  return expectResponse(member, typeof member?.id === 'string' && Array.isArray(member.devices))
}
const loadMembership = async (id: string) => {
  const membership = await listMemberSubscriptions(id)
  return expectResponse(membership, Array.isArray(membership?.subscriptions))
}
const loadFees = async (id: string) => {
  const fees = await getMemberPayments(id)
  return expectResponse(fees, Array.isArray(fees?.subscriptions) && Array.isArray(fees.payments))
}
const loadAttendance = async (id: string) => {
  const attendance = await listMemberAttendance(id)
  return expectResponse(attendance, Array.isArray(attendance))
}
const loadWorkouts = async (id: string) => {
  const workouts = await getMemberWorkoutHistory(id)
  return expectResponse(workouts, Array.isArray(workouts?.history))
}

export function MemberProfilePage() {
  const { id } = useParams()
  return <MemberProfile key={id} id={id} />
}

function MemberProfile({ id }: { id: string | undefined }) {
  const memberResource = useApiResource(loadMember, id)
  const member = memberResource.data
  // Each section loads and fails on its own, and only after the member is known to exist.
  const membership = useApiResource(loadMembership, member?.id)
  const fees = useApiResource(loadFees, member?.id)
  const attendance = useApiResource(loadAttendance, member?.id)
  const workouts = useApiResource(loadWorkouts, member?.id)
  const [tab, setTab] = useState<(typeof tabs)[number]>('Profile')
  const [pin, setPin] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  async function runAction(action: () => Promise<void>) {
    setActionError(null)
    try {
      await action()
      memberResource.reload()
    } catch (cause) {
      setActionError(describeFailure(cause).message)
    }
  }

  if (memberResource.failure?.kind === 'notFound') {
    return (
      <div className="space-y-3">
        <h2 className="text-2xl font-semibold">Member not found</h2>
        <p className="text-sm text-muted-foreground">This member does not exist. The link may be incorrect.</p>
        <Button asChild variant="outline">
          <Link to="/admin/members">Back to members</Link>
        </Button>
      </div>
    )
  }
  if (!member) {
    return memberResource.failure ? (
      <FailureNotice failure={memberResource.failure} onRetry={memberResource.reload} />
    ) : (
      <LoadingState message="Loading member..." />
    )
  }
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
                void runAction(async () => {
                  await deactivateMember(member.id)
                })
              }}
            >
              Deactivate
            </Button>
          ) : (
            <Button type="button" variant="outline" className="w-full sm:w-auto" onClick={() => void runAction(async () => { await reactivateMember(member.id) })}>
              Reactivate
            </Button>
          )}
          <Button
            type="button"
            className="col-span-2 w-full sm:col-span-1 sm:w-auto"
            onClick={() => {
              if (!window.confirm('Reset this member PIN? Existing devices will be revoked.')) return
              void runAction(async () => {
                setPin((await resetMemberPin(member.id)).initialPin)
              })
            }}
          >
            Reset PIN
          </Button>
        </div>
      </div>

      {actionError && <ErrorState message={actionError} />}
      {memberResource.failure && <FailureNotice failure={memberResource.failure} onRetry={memberResource.reload} />}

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
        <Section resource={membership} loadingMessage="Loading membership...">
          {(data) => <MembershipSection member={member} membership={data} />}
        </Section>
      ) : tab === 'Payments' ? (
        <Section resource={fees} loadingMessage="Loading payments...">
          {(data) => <PaymentsSection fees={data} />}
        </Section>
      ) : tab === 'Attendance' ? (
        <Section resource={attendance} loadingMessage="Loading attendance...">
          {(data) => <AttendanceSection attendance={data} />}
        </Section>
      ) : tab === 'Workouts' ? (
        <Section resource={workouts} loadingMessage="Loading workouts...">
          {(data) => <WorkoutSection memberId={member.id} history={data} />}
        </Section>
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
              <MemberPhoto memberId={member.id} name={member.fullName} hasPhoto={member.hasPhoto} />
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
                        void runAction(() => revokeMemberDevice(member.id, device.id))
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

function Section<T>({
  resource,
  loadingMessage,
  children,
}: {
  resource: ApiResource<T>
  loadingMessage: string
  children: (data: T) => ReactNode
}) {
  if (resource.failure) return <FailureNotice failure={resource.failure} onRetry={resource.reload} />
  if (resource.data === null) return <LoadingState message={loadingMessage} />
  return children(resource.data)
}

function MembershipSection({
  member,
  membership,
}: {
  member: MemberDetails
  membership: MemberSubscriptionHistory
}) {
  const current = membership.current
  const history = membership.subscriptions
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

function PaymentsSection({ fees }: { fees: MemberFeeSummary }) {
  const payable = fees.subscriptions.find((item) => item.canRecordPayment)

  return (
    <div className="space-y-4">
      {payable && (
        <Button asChild>
          <Link to={`/admin/payments/new?subscriptionId=${payable.subscriptionId}`}>Record payment</Link>
        </Button>
      )}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <SummaryCard label="Total charges" value={formatInr(fees.totalCharges)} />
        <SummaryCard label="Payments received" value={formatInr(fees.totalReceived)} />
        <SummaryCard label="Refunds" value={formatInr(fees.totalRefunded)} />
        <SummaryCard label="Outstanding" value={formatInr(fees.outstandingAmount)} />
      </div>
      <Card>
        <CardHeader>
          <CardTitle>Subscription fee status</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          {fees.subscriptions.map((item) => (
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
          {fees.payments.length === 0 && <p className="text-sm text-muted-foreground">No payments recorded.</p>}
          {fees.payments.map((payment) => (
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

function WorkoutSection({ memberId, history }: { memberId: string; history: MemberWorkoutAssignmentHistory }) {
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
        {history.current ? (
          <div className="rounded-lg border px-3 py-2">
            <p className="text-sm font-medium">{history.current.planName}</p>
            <p className="text-xs text-muted-foreground">Version {history.current.versionNumber} · starts {history.current.startDate}</p>
          </div>
        ) : (
          <p className="text-sm text-muted-foreground">No current workout plan is assigned.</p>
        )}
        {history.history.map((item) => (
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
              {formatAttendanceMethod(record.method)} · {formatGymTime(record.checkInAtUtc)}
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
