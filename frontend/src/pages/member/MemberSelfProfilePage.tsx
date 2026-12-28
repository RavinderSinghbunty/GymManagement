import { useEffect, useState, type FormEvent, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import type { Gender } from '@/api/members'
import { logoutDevice } from '@/api/attendance'
import { clearCsrfToken } from '@/api/client'
import { getMemberProfile, updateMemberProfile, type MemberPortalProfile } from '@/api/memberPortal'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ErrorState, SuccessState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'

export function MemberSelfProfilePage() {
  const navigate = useNavigate()
  const [profile, setProfile] = useState<MemberPortalProfile | null>(null)
  const [fullName, setFullName] = useState('')
  const [mobileNumber, setMobileNumber] = useState('')
  const [email, setEmail] = useState('')
  const [dateOfBirth, setDateOfBirth] = useState('')
  const [gender, setGender] = useState<Gender>('Unspecified')
  const [address, setAddress] = useState('')
  const [emergencyContactName, setEmergencyContactName] = useState('')
  const [emergencyContactPhone, setEmergencyContactPhone] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  function apply(next: MemberPortalProfile) {
    setProfile(next)
    setFullName(next.fullName)
    setMobileNumber(next.mobileNumber)
    setEmail(next.email ?? '')
    setDateOfBirth(next.dateOfBirth ?? '')
    setGender(next.gender)
    setAddress(next.address ?? '')
    setEmergencyContactName(next.emergencyContactName ?? '')
    setEmergencyContactPhone(next.emergencyContactPhone ?? '')
  }

  useEffect(() => {
    getMemberProfile()
      .then(apply)
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Your profile could not be loaded.'))
  }, [])

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (saving) return
    setSaving(true)
    setError(null)
    setMessage(null)
    try {
      const previousMobile = profile?.mobileNumber
      const saved = await updateMemberProfile({
        fullName,
        mobileNumber,
        email: email || undefined,
        dateOfBirth: dateOfBirth || undefined,
        gender,
        address: address || undefined,
        emergencyContactName: emergencyContactName || undefined,
        emergencyContactPhone: emergencyContactPhone || undefined,
      })
      if (previousMobile && saved.mobileNumber !== previousMobile) {
        clearCsrfToken()
        navigate('/member/attendance')
        return
      }
      apply(saved)
      setMessage('Your profile was updated.')
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Your profile could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  if (error && !profile) return <p className="text-sm text-destructive">{error}</p>
  if (!profile) return <p className="text-sm text-muted-foreground">Loading your profile...</p>

  return (
    <div className="space-y-4">
    <Card>
      <CardHeader>
        <CardTitle>My Profile</CardTitle>
        <CardDescription>Member code, account status, and joining date can only be changed by the gym. Changing your mobile number signs this phone out until you activate again.</CardDescription>
      </CardHeader>
      <CardContent>
        <form className="grid gap-4" onSubmit={(event) => void onSubmit(event)}>
          <ReadOnly label="Member code" value={profile.memberCode} />
          <ReadOnly label="Account status" value={profile.accountStatus} />
          <ReadOnly label="Joining date" value={profile.joiningDate} />
          <Field label="Full name" htmlFor="fullName">
            <Input id="fullName" value={fullName} onChange={(event) => setFullName(event.target.value)} required />
          </Field>
          <Field label="Mobile number" htmlFor="mobileNumber">
            <Input id="mobileNumber" type="tel" inputMode="tel" autoComplete="tel" value={mobileNumber} onChange={(event) => setMobileNumber(event.target.value)} required />
          </Field>
          <Field label="Email" htmlFor="email">
            <Input id="email" type="email" inputMode="email" autoComplete="email" value={email} onChange={(event) => setEmail(event.target.value)} />
          </Field>
          <Field label="Date of birth" htmlFor="dateOfBirth">
            <Input id="dateOfBirth" type="date" value={dateOfBirth} onChange={(event) => setDateOfBirth(event.target.value)} />
          </Field>
          <Field label="Gender" htmlFor="gender">
            <select
              id="gender"
              className="native-select"
              value={gender}
              onChange={(event) => setGender(event.target.value as Gender)}
            >
              <option value="Unspecified">Unspecified</option>
              <option value="Male">Male</option>
              <option value="Female">Female</option>
              <option value="Other">Other</option>
            </select>
          </Field>
          <Field label="Address" htmlFor="address">
            <Textarea id="address" value={address} onChange={(event) => setAddress(event.target.value)} />
          </Field>
          <Field label="Emergency contact name" htmlFor="emergencyContactName">
            <Input id="emergencyContactName" value={emergencyContactName} onChange={(event) => setEmergencyContactName(event.target.value)} />
          </Field>
          <Field label="Emergency contact phone" htmlFor="emergencyContactPhone">
            <Input id="emergencyContactPhone" type="tel" inputMode="tel" value={emergencyContactPhone} onChange={(event) => setEmergencyContactPhone(event.target.value)} />
          </Field>
          {message && <SuccessState message={message} />}
          {error && <ErrorState message={error} />}
          <FormActions>
            <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={saving}>
              {saving ? 'Saving...' : 'Save profile'}
            </Button>
          </FormActions>
        </form>
      </CardContent>
    </Card>
    <Card>
      <CardHeader>
        <CardTitle>Phone and account</CardTitle>
        <CardDescription>Manage remembered phones or sign out of this device.</CardDescription>
      </CardHeader>
      <CardContent className="grid gap-3">
        <Button asChild variant="outline" className="w-full">
          <Link to="/member/qr">My entry QR</Link>
        </Button>
        <Button asChild variant="outline" className="w-full">
          <Link to="/member/attendance/history">Attendance calendar</Link>
        </Button>
        <Button asChild variant="outline" className="w-full">
          <Link to="/member/achievements">Visit achievements</Link>
        </Button>
        <Button asChild variant="outline" className="w-full">
          <Link to="/member/progress">Workout progress</Link>
        </Button>
        <Button asChild variant="outline" className="w-full">
          <Link to="/member/devices">Manage devices</Link>
        </Button>
        <Button
          type="button"
          variant="outline"
          className="w-full"
          onClick={() => {
            if (!window.confirm('Sign out of this phone?')) return
            void logoutDevice()
              .catch(() => undefined)
              .finally(() => {
                clearCsrfToken()
                navigate('/member/attendance')
              })
          }}
        >
          Logout
        </Button>
      </CardContent>
    </Card>
    </div>
  )
}

function Field({ label, htmlFor, children }: { label: string; htmlFor: string; children: ReactNode }) {
  return (
    <div className="space-y-2">
      <Label htmlFor={htmlFor}>{label}</Label>
      {children}
    </div>
  )
}

function ReadOnly({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <p className="text-sm text-muted-foreground">{label}</p>
      <p className="text-sm font-medium">{value}</p>
    </div>
  )
}
