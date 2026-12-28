import { useState, type FormEvent, type ReactNode } from 'react'
import type { Gender, MemberAccountStatus, MemberDetails, MemberUpsertRequest } from '@/api/members'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'

type MemberFormProps = {
  initial?: MemberDetails
  submitLabel: string
  onSubmit: (payload: MemberUpsertRequest, photo?: File) => Promise<void>
}

const emptyForm: MemberUpsertRequest = {
  fullName: '',
  mobileNumber: '',
  email: '',
  dateOfBirth: '',
  gender: 'Unspecified',
  address: '',
  emergencyContactName: '',
  emergencyContactPhone: '',
  joiningDate: new Date().toISOString().slice(0, 10),
  accountStatus: 'Active',
}

export function MemberForm({ initial, submitLabel, onSubmit }: MemberFormProps) {
  const [form, setForm] = useState<MemberUpsertRequest>(
    initial
      ? {
          fullName: initial.fullName,
          mobileNumber: initial.mobileNumber,
          email: initial.email ?? '',
          dateOfBirth: initial.dateOfBirth ?? '',
          gender: initial.gender,
          address: initial.address ?? '',
          emergencyContactName: initial.emergencyContactName ?? '',
          emergencyContactPhone: initial.emergencyContactPhone ?? '',
          joiningDate: initial.joiningDate,
          accountStatus: initial.accountStatus,
        }
      : emptyForm,
  )
  const [photo, setPhoto] = useState<File | undefined>()
  const [error, setError] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<{ fullName?: string; mobileNumber?: string; joiningDate?: string }>({})
  const [submitting, setSubmitting] = useState(false)

  function update<K extends keyof MemberUpsertRequest>(key: K, value: MemberUpsertRequest[K]) {
    setForm((current) => ({ ...current, [key]: value }))
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (submitting) return
    const nextErrors = {
      fullName: form.fullName.trim() ? undefined : 'Enter the member name.',
      mobileNumber: form.mobileNumber.trim() ? undefined : 'Enter a mobile number.',
      joiningDate: form.joiningDate ? undefined : 'Choose a joining date.',
    }
    setFieldErrors(nextErrors)
    if (nextErrors.fullName || nextErrors.mobileNumber || nextErrors.joiningDate) return
    setSubmitting(true)
    setError(null)
    try {
      await onSubmit(
        {
          ...form,
          email: form.email || undefined,
          dateOfBirth: form.dateOfBirth || undefined,
          address: form.address || undefined,
          emergencyContactName: form.emergencyContactName || undefined,
          emergencyContactPhone: form.emergencyContactPhone || undefined,
        },
        photo,
      )
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The member could not be saved.')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <form className="grid gap-6 pb-4" onSubmit={(event) => void handleSubmit(event)} noValidate>
      <section className="grid gap-4 lg:grid-cols-2">
        <h3 className="text-base font-semibold lg:col-span-2">Contact</h3>
        <Field label="Full name" htmlFor="fullName" error={fieldErrors.fullName}>
          <Input id="fullName" autoComplete="name" value={form.fullName} onChange={(event) => update('fullName', event.target.value)} required aria-invalid={Boolean(fieldErrors.fullName)} />
        </Field>
        <Field label="Mobile number" htmlFor="mobileNumber" error={fieldErrors.mobileNumber}>
          <Input
            id="mobileNumber"
            type="tel"
            inputMode="tel"
            autoComplete="tel"
            value={form.mobileNumber}
            onChange={(event) => update('mobileNumber', event.target.value)}
            required
            aria-invalid={Boolean(fieldErrors.mobileNumber)}
          />
          {initial && (
            <p className="text-xs text-muted-foreground">Changing the mobile number signs the member out of remembered phones. They must activate again with the new number and PIN.</p>
          )}
        </Field>
        <Field label="Email" htmlFor="email">
          <Input id="email" type="email" inputMode="email" autoComplete="email" value={form.email} onChange={(event) => update('email', event.target.value)} />
        </Field>
      </section>
      <section className="grid gap-4 lg:grid-cols-2">
        <h3 className="text-base font-semibold lg:col-span-2">Personal details</h3>
        <Field label="Date of birth" htmlFor="dateOfBirth">
          <Input id="dateOfBirth" type="date" value={form.dateOfBirth} onChange={(event) => update('dateOfBirth', event.target.value)} />
        </Field>
        <Field label="Gender" htmlFor="gender">
          <select
            id="gender"
            className="native-select"
            value={form.gender}
            onChange={(event) => update('gender', event.target.value as Gender)}
          >
            <option value="Unspecified">Unspecified</option>
            <option value="Male">Male</option>
            <option value="Female">Female</option>
            <option value="Other">Other</option>
          </select>
        </Field>
        <Field label="Joining date" htmlFor="joiningDate" error={fieldErrors.joiningDate}>
          <Input id="joiningDate" type="date" value={form.joiningDate} onChange={(event) => update('joiningDate', event.target.value)} required aria-invalid={Boolean(fieldErrors.joiningDate)} />
        </Field>
        <Field label="Account status" htmlFor="accountStatus">
          <select
            id="accountStatus"
            className="native-select"
            value={form.accountStatus}
            onChange={(event) => update('accountStatus', event.target.value as MemberAccountStatus)}
          >
            <option value="Active">Active</option>
            <option value="Inactive">Inactive</option>
          </select>
        </Field>
        <Field label="Profile photo" htmlFor="photo">
          <Input id="photo" type="file" accept="image/jpeg,image/png,image/webp" onChange={(event) => setPhoto(event.target.files?.[0])} />
        </Field>
        <div className="lg:col-span-2">
          <Field label="Address" htmlFor="address">
            <Textarea id="address" value={form.address} onChange={(event) => update('address', event.target.value)} />
          </Field>
        </div>
      </section>
      <section className="grid gap-4 lg:grid-cols-2">
        <h3 className="text-base font-semibold lg:col-span-2">Emergency contact</h3>
        <Field label="Emergency contact name" htmlFor="emergencyContactName">
          <Input
            id="emergencyContactName"
            value={form.emergencyContactName}
            onChange={(event) => update('emergencyContactName', event.target.value)}
          />
        </Field>
        <Field label="Emergency contact phone" htmlFor="emergencyContactPhone">
          <Input
            id="emergencyContactPhone"
            type="tel"
            inputMode="tel"
            value={form.emergencyContactPhone}
            onChange={(event) => update('emergencyContactPhone', event.target.value)}
          />
        </Field>
      </section>
      {error && <ErrorState message={error} />}
      <FormActions>
        <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={submitting}>
          {submitting ? 'Saving...' : submitLabel}
        </Button>
      </FormActions>
    </form>
  )
}

function Field({
  label,
  htmlFor,
  error,
  children,
}: {
  label: string
  htmlFor: string
  error?: string
  children: ReactNode
}) {
  return (
    <div className="space-y-2">
      <Label htmlFor={htmlFor}>{label}</Label>
      {children}
      {error && (
        <p className="text-sm text-destructive" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
