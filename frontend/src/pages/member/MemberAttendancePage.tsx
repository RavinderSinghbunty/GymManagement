import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError } from '@/api/client'
import { activateDevice, getDeviceSession, type MemberDeviceSession } from '@/api/attendance'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ErrorState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

type AttendanceView = 'checking' | 'activation' | 'ready' | 'inactive' | 'error'

export function MemberAttendancePage() {
  const navigate = useNavigate()
  const [view, setView] = useState<AttendanceView>('checking')
  const [session, setSession] = useState<MemberDeviceSession | null>(null)
  const [mobileNumber, setMobileNumber] = useState('')
  const [pin, setPin] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const started = useRef(false)

  useEffect(() => {
    if (started.current) return
    started.current = true
    void begin()
  }, [])

  async function begin() {
    setView('checking')
    setError(null)
    try {
      const current = await getDeviceSession()
      setSession(current)
      if (current.accountStatus !== 'Active') {
        setView('inactive')
        return
      }
      setView('ready')
    } catch (cause) {
      if (cause instanceof ApiError && cause.status === 401) {
        setSession(null)
        setView('activation')
        return
      }
      setView('error')
      setError('Unable to check this phone. Please check your internet connection and try again.')
    }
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
      navigate('/member/dashboard', { replace: true })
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

  return (
    <div className="mx-auto flex min-h-[70svh] w-full max-w-md flex-col items-center justify-center px-1 py-6 text-center">
      <BrandLogo className="mb-6 h-14 w-auto rounded-md" />

      {view === 'checking' && <StatusBlock title="Checking this phone..." detail="Please wait a moment." />}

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

      {view === 'ready' && session && (
        <Card className="w-full text-left">
          <CardHeader>
            <CardTitle>{session.fullName}</CardTitle>
            <CardDescription>{session.memberCode}</CardDescription>
          </CardHeader>
          <CardContent className="space-y-4">
            <p className="text-sm text-muted-foreground">
              Attendance is recorded at the gym entrance when the registered tablet scans your personal QR code. This page
              does not record attendance.
            </p>
            <div className="grid gap-3">
              <Button asChild size="lg" className="w-full">
                <Link to="/member/qr">Show my QR</Link>
              </Button>
              <Button asChild variant="outline" className="w-full">
                <Link to="/member/dashboard">Go to Home</Link>
              </Button>
              <Button asChild variant="outline" className="w-full">
                <Link to="/member/attendance/history">Attendance history</Link>
              </Button>
            </div>
          </CardContent>
        </Card>
      )}

      {view === 'inactive' && (
        <StatusBlock title="Account inactive" detail="Please contact the gym administrator for assistance." />
      )}

      {view === 'error' && (
        <div className="w-full space-y-4">
          <StatusBlock title="Something went wrong" detail={error ?? 'Please try again.'} />
          <Button type="button" className="w-full" size="lg" onClick={() => void begin()}>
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
      {title === 'Checking this phone...' && (
        <div className="mx-auto size-8 animate-spin rounded-full border-2 border-primary border-t-transparent" />
      )}
      <h2 className="text-2xl font-semibold">{title}</h2>
      <p className="text-sm text-muted-foreground">{detail}</p>
    </div>
  )
}