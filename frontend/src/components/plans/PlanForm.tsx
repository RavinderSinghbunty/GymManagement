import { useState, type FormEvent } from 'react'
import type { DurationUnit, MembershipPlan, MembershipPlanStatus, MembershipPlanUpsertRequest } from '@/api/memberships'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'

type PlanFormProps = {
  initial?: MembershipPlan
  submitLabel: string
  onSubmit: (payload: MembershipPlanUpsertRequest) => Promise<void>
}

const emptyForm: MembershipPlanUpsertRequest = {
  name: '',
  description: '',
  durationValue: 1,
  durationUnit: 'Months',
  price: 0,
  status: 'Active',
}

export function PlanForm({ initial, submitLabel, onSubmit }: PlanFormProps) {
  const [form, setForm] = useState<MembershipPlanUpsertRequest>(
    initial
      ? {
          name: initial.name,
          description: initial.description ?? '',
          durationValue: initial.durationValue,
          durationUnit: initial.durationUnit,
          price: initial.price,
          status: initial.status,
        }
      : emptyForm,
  )
  const [error, setError] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<{ name?: string; durationValue?: string; price?: string }>({})
  const [submitting, setSubmitting] = useState(false)

  function update<K extends keyof MembershipPlanUpsertRequest>(key: K, value: MembershipPlanUpsertRequest[K]) {
    setForm((current) => ({ ...current, [key]: value }))
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (submitting) return
    const nextErrors = {
      name: form.name.trim() ? undefined : 'Enter a plan name.',
      durationValue: form.durationValue >= 1 ? undefined : 'Enter a duration of at least 1.',
      price: form.price > 0 ? undefined : 'Enter a price greater than zero.',
    }
    setFieldErrors(nextErrors)
    if (nextErrors.name || nextErrors.durationValue || nextErrors.price) return
    setSubmitting(true)
    setError(null)
    try {
      await onSubmit(form)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The plan could not be saved.')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <form className="grid gap-4 pb-4 lg:grid-cols-2" onSubmit={(event) => void handleSubmit(event)} noValidate>
      <div className="space-y-2 lg:col-span-2">
        <Label htmlFor="name">Plan name</Label>
        <Input id="name" value={form.name} onChange={(event) => update('name', event.target.value)} required aria-invalid={Boolean(fieldErrors.name)} />
        {fieldErrors.name && <p className="text-sm text-destructive">{fieldErrors.name}</p>}
      </div>
      <div className="space-y-2 lg:col-span-2">
        <Label htmlFor="description">Description</Label>
        <Textarea id="description" value={form.description} onChange={(event) => update('description', event.target.value)} />
      </div>
      <div className="space-y-2">
        <Label htmlFor="durationValue">Duration</Label>
        <Input
          id="durationValue"
          type="number"
          inputMode="numeric"
          min={1}
          value={form.durationValue}
          onChange={(event) => update('durationValue', Number(event.target.value))}
          required
          aria-invalid={Boolean(fieldErrors.durationValue)}
        />
        {fieldErrors.durationValue && <p className="text-sm text-destructive">{fieldErrors.durationValue}</p>}
      </div>
      <div className="space-y-2">
        <Label htmlFor="durationUnit">Duration unit</Label>
        <select
          id="durationUnit"
          className="native-select"
          value={form.durationUnit}
          onChange={(event) => update('durationUnit', event.target.value as DurationUnit)}
        >
          <option value="Days">Days</option>
          <option value="Months">Months</option>
        </select>
      </div>
      <div className="space-y-2">
        <Label htmlFor="price">Price (INR)</Label>
        <Input
          id="price"
          type="number"
          inputMode="decimal"
          min={0.01}
          step="0.01"
          value={form.price}
          onChange={(event) => update('price', Number(event.target.value))}
          required
          aria-invalid={Boolean(fieldErrors.price)}
        />
        {fieldErrors.price && <p className="text-sm text-destructive">{fieldErrors.price}</p>}
      </div>
      <div className="space-y-2">
        <Label htmlFor="status">Plan status</Label>
        <select
          id="status"
          className="native-select"
          value={form.status}
          onChange={(event) => update('status', event.target.value as MembershipPlanStatus)}
        >
          <option value="Active">Active</option>
          <option value="Inactive">Inactive</option>
        </select>
      </div>
      {error && (
        <div className="lg:col-span-2">
          <ErrorState message={error} />
        </div>
      )}
      <div className="lg:col-span-2">
        <FormActions>
          <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={submitting}>
            {submitting ? 'Saving...' : submitLabel}
          </Button>
        </FormActions>
      </div>
    </form>
  )
}
