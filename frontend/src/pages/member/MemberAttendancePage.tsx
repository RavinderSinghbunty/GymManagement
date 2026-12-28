import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Check } from 'lucide-react'
import { ApiError } from '@/api/client'
import {
  activateDevice,
  checkIn,
  getDeviceSession,
  getTodayAttendance,
  type AttendanceRecord,
  type MemberDeviceSession,
} from '@/api/attendance'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

type AttendanceView =
  | 'checking'
  | 'activation'
  | 'processing'
  | 'success'
  | 'already'
  | 'expired'
  | 'inactive'
  | 'ineligible'
  | 'error'

const networkMessage = 'Unable to complete check-in. Please check your internet connection and try again.'

let visitCheckInAtUtc: string | null = null
let sharedCheckIn: Promise<AttendanceRecord> | null = null

function checkInOnce() {
  if (!sharedCheckIn) {
    sharedCheckIn = checkIn().finally(() => {
      sharedCheckIn = null
    })
  }
  return sharedCheckIn
}

export function MemberAttendancePage() {
  const [view, setView] = useState<AttendanceView>('checking')
  const [record, setRecord] = useState<AttendanceRecord | null>(null)
  const [session, setSession] = useState<MemberDeviceSession | null>(null)
  const [mobileNumber, setMobileNumber] = useState('')
  const [pin, setPin] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [ineligibleMessage, setIneligibleMessage] = useState('Please contact the gym administrator for assistance.')
  const [submitting, setSubmitting] = useState(false)
  const started = useRef(false)

  useEffect(() => {
    if (started.current) return
    started.current = true
    void beginAttendance()
  }, [])

  async function beginAttendance() {
    setView('checking')
    setError(null)
    try {
      const current = await getDeviceSession()
      setSession(current)
      await continueAfterSession(current)
    } catch (cause) {
      if (cause instanceof ApiError && cause.status === 401) {
        setSession(null)
        setView('activation')
        return
      }
      setView('error')
      setError(networkMessage)
    }
  }

  async function continueAfterSession(current: MemberDeviceSession) {
    if (current.accountStatus !== 'Active') {
      setView('inactive')
      return
    }

    const today = await getTodayAttendance()
    if (today.checkedIn && today.record) {
      showExistingOrFresh(today.record)
      return
    }

    if (!current.canCheckIn) {
      showIneligible(current.checkInBlockedReason)
      return
    }

    await completeCheckIn()
  }

  async function completeCheckIn() {
    setView('processing')
    setError(null)
    try {
      const recorded = await checkInOnce()
      if (!isConfirmedAttendance(recorded)) {
        setView('error')
        setError(networkMessage)
        return
      }
      visitCheckInAtUtc = recorded.checkInAtUtc
      setRecord(recorded)
      setView('success')
    } catch (cause) {
      await handleCheckInFailure(cause)
    }
  }

  async function handleCheckInFailure(cause: unknown) {
    if (cause instanceof ApiError && cause.status === 401) {
      setSession(null)
      setView('activation')
      return
    }

    if (cause instanceof ApiError && cause.status === 409) {
      try {
        const today = await getTodayAttendance()
        if (today.checkedIn && today.record) {
          showExistingOrFresh(today.record)
          return
        }
      } catch {
        // Fall through to the eligibility or retry state.
      }
      showIneligible(cause.message)
      return
    }

    setView('error')
    setError(networkMessage)
  }

  function showExistingOrFresh(existing: AttendanceRecord) {
    setRecord(existing)
    setView(visitCheckInAtUtc === existing.checkInAtUtc ? 'success' : 'already')
  }

  function showIneligible(reason?: string | null) {
    const text = reason ?? ''
    if (/inactive/i.test(text)) {
      setView('inactive')
      return
    }
    if (/expired/i.test(text)) {
      setView('expired')
      return
    }
    setIneligibleMessage(text || 'Please contact the gym administrator for assistance.')
    setView('ineligible')
  }

  async function onActivate(event: FormEvent) {
    event.preventDefault()
    if (submitting) return
    const digits = mobileNumber.replace(/\D/g, '')
    const normalized = digits.length === 12 && digits.startsWith('91') ? digits.slice(2) : digits
    if (normalized.length !== 10 || !/^[6-9]/.test(normalized)) {
      setError('Enter a valid 10-digit mobile number.')
      return
    }
    if (pin.length !== 6) {
      setError('Enter the 6-digit PIN.')
      return
    }

    setSubmitting(true)
    setError(null)
    try {
      const current = await activateDevice({
        mobileNumber: normalized,
        pin,
        deviceName: navigator.userAgent.includes('iPhone') ? 'iPhone' : 'Member phone',
      })
      setSession(current)
      setPin('')
      try {
        await continueAfterSession(current)
      } catch {
        setView('error')
        setError(networkMessage)
      }
    } catch (cause) {
      if (cause instanceof ApiError && /inactive/i.test(cause.message)) {
        setView('inactive')
        return
      }
      setError(cause instanceof Error ? cause.message : 'The device could not be activated.')
    } finally {
      setSubmitting(false)
    }
  }

  async function onRetry() {
    if (session) {
      await continueAfterSession(session)
      return
    }
    await beginAttendance()
  }

  return (
    <div className="mx-auto flex min-h-[70svh] w-full max-w-md flex-col items-center justify-center px-1 py-6 text-center">
      <BrandLogo className="mb-6 h-14 w-auto rounded-md" />

      {view === 'checking' && <StatusBlock title="Checking this phone..." detail="Please wait a moment." />}
      {view === 'processing' && <StatusBlock title="Checking you in..." detail="Please wait a moment." />}

      {view === 'activation' && (
        <div className="w-full text-left">
          <h2 className="text-center text-2xl font-semibold">Activate this phone</h2>
          <p className="mt-2 text-center text-sm text-muted-foreground">
            Enter your registered mobile number and 6-digit PIN issued by ARYA FITNESS.
          </p>
          <form className="mt-6 space-y-4" onSubmit={(event) => void onActivate(event)} noValidate>
            <div className="space-y-2">
              <Label htmlFor="mobileNumber">Mobile number</Label>
              <div className="flex gap-2">
                <span className="inline-flex h-12 min-w-14 items-center justify-center rounded-lg border border-input bg-secondary px-3 text-base font-medium">
                  +91
                </span>
                <Input
                  id="mobileNumber"
                  type="tel"
                  inputMode="numeric"
                  autoComplete="tel-national"
                  maxLength={10}
                  value={mobileNumber}
                  onChange={(event) => setMobileNumber(event.target.value.replace(/\D/g, '').slice(0, 10))}
                  enterKeyHint="next"
                  required
                />
              </div>
            </div>
            <div className="space-y-2">
              <Label htmlFor="pin">Activation PIN</Label>
              <Input
                id="pin"
                type="text"
                inputMode="numeric"
                pattern="[0-9]*"
                maxLength={6}
                value={pin}
                onChange={(event) => setPin(event.target.value.replace(/\D/g, '').slice(0, 6))}
                autoComplete="one-time-code"
                enterKeyHint="done"
                required
              />
            </div>
            {error && <ErrorState message={error} />}
            <Button type="submit" className="w-full" size="lg" disabled={submitting}>
              {submitting ? 'Activating...' : 'Activate device'}
            </Button>
          </form>
        </div>
      )}

      {view === 'success' && record && (
        <ResultBlock
          icon
          title="You're checked in!"
          lines={['Welcome to ARYA FITNESS.', 'Your attendance has been recorded for today.']}
          record={record}
        />
      )}

      {view === 'already' && record && (
        <ResultBlock
          icon
          title="You're already checked in!"
          lines={['Your attendance for today has been recorded.']}
          record={record}
        />
      )}

      {view === 'expired' && (
        <StatusBlock
          title="Membership expired"
          detail="Please contact the gym administrator to renew your membership."
        />
      )}

      {view === 'inactive' && (
        <StatusBlock title="Account inactive" detail="Please contact the gym administrator for assistance." />
      )}

      {view === 'ineligible' && <StatusBlock title="Check-in unavailable" detail={ineligibleMessage} />}

      {view === 'error' && (
        <div className="w-full space-y-4">
          <StatusBlock title="Unable to complete check-in" detail={error ?? networkMessage} />
          <Button type="button" className="w-full" size="lg" onClick={() => void onRetry()}>
            Retry
          </Button>
        </div>
      )}
    </div>
  )
}

function StatusBlock({ title, detail }: { title: string; detail: string }) {
  return (
    <div className="space-y-3" role="status" aria-live="polite">
      {(title === 'Checking this phone...' || title === 'Checking you in...') && (
        <div className="mx-auto size-8 animate-spin rounded-full border-2 border-primary border-t-transparent" />
      )}
      <h2 className="text-2xl font-semibold">{title}</h2>
      <p className="text-sm text-muted-foreground">{detail}</p>
    </div>
  )
}

function ResultBlock({
  icon,
  title,
  lines,
  record,
}: {
  icon?: boolean
  title: string
  lines: string[]
  record: AttendanceRecord
}) {
  return (
    <div className="space-y-4" role="status" aria-live="polite">
      {icon && (
        <div className="mx-auto flex size-16 items-center justify-center rounded-full bg-primary text-primary-foreground">
          <Check className="size-8" strokeWidth={3} />
        </div>
      )}
      <h2 className="text-3xl font-semibold tracking-tight">{title}</h2>
      <div className="space-y-1 text-sm text-muted-foreground">
        {lines.map((line) => (
          <p key={line}>{line}</p>
        ))}
      </div>
      <div className="rounded-2xl border border-border bg-card px-4 py-4">
        <p className="text-base font-medium">{formatGymDate(record.attendanceDate)}</p>
        <p className="mt-1 text-sm text-muted-foreground">{formatGymTime(record.checkInAtUtc)}</p>
      </div>
    </div>
  )
}

function isConfirmedAttendance(record: AttendanceRecord | null | undefined): record is AttendanceRecord {
  return Boolean(record?.id && record.attendanceDate && record.checkInAtUtc)
}

function formatGymDate(value: string) {
  return new Date(`${value}T12:00:00+05:30`).toLocaleDateString('en-IN', {
    weekday: 'long',
    day: 'numeric',
    month: 'long',
    year: 'numeric',
    timeZone: 'Asia/Kolkata',
  })
}

function formatGymTime(value: string) {
  const utc = /Z$|[+-]\d{2}:\d{2}$/.test(value) ? value : `${value}Z`
  return new Date(utc).toLocaleTimeString('en-IN', {
    hour: 'numeric',
    minute: '2-digit',
    timeZone: 'Asia/Kolkata',
  })
}
