import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import {
  createExercise,
  difficultyLevels,
  equipmentTypes,
  exerciseCategories,
  formatWorkoutLabel,
  getExercise,
  muscleGroups,
  updateExercise,
  type DifficultyLevel,
  type EquipmentType,
  type Exercise,
  type ExerciseCategory,
  type ExerciseUpsertRequest,
  type MuscleGroup,
} from '@/api/workouts'
import { Button } from '@/components/ui/button'
import { ErrorState, LoadingState } from '@/components/ui/feedback'
import { FormActions } from '@/components/ui/form-actions'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { PageHeader } from '@/components/ui/page-header'
import { StatusBadge } from '@/components/ui/status-badge'

const emptyForm: ExerciseUpsertRequest = {
  name: '',
  description: '',
  primaryMuscleGroup: 'Chest',
  secondaryMuscleGroups: [],
  category: 'Strength',
  equipment: 'Bodyweight',
  difficulty: 'Beginner',
  instructions: '',
  breathingGuidance: '',
  safetyNotes: '',
  imageUrl: '',
  videoUrl: '',
}

type ExerciseFormPageProps = {
  mode: 'create' | 'edit' | 'details'
}

export function ExerciseFormPage({ mode }: ExerciseFormPageProps) {
  const { id } = useParams()
  const navigate = useNavigate()
  const [exercise, setExercise] = useState<Exercise | null>(null)
  const [form, setForm] = useState<ExerciseUpsertRequest>(emptyForm)
  const [error, setError] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({})
  const [loading, setLoading] = useState(mode !== 'create')
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    if (mode === 'create' || !id) return
    getExercise(id)
      .then((details) => {
        setExercise(details)
        setForm({
          name: details.name,
          description: details.description,
          primaryMuscleGroup: details.primaryMuscleGroup,
          secondaryMuscleGroups: details.secondaryMuscleGroups,
          category: details.category,
          equipment: details.equipment,
          difficulty: details.difficulty,
          instructions: details.instructions,
          breathingGuidance: details.breathingGuidance ?? '',
          safetyNotes: details.safetyNotes ?? '',
          imageUrl: details.imageUrl ?? '',
          videoUrl: details.videoUrl ?? '',
        })
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The exercise could not be loaded.'))
      .finally(() => setLoading(false))
  }, [id, mode])

  function update<K extends keyof ExerciseUpsertRequest>(key: K, value: ExerciseUpsertRequest[K]) {
    setForm((current) => ({ ...current, [key]: value }))
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (submitting) return
    const nextErrors: Record<string, string> = {}
    if (form.name.trim().length < 2) nextErrors.name = 'Enter an exercise name.'
    if (!form.description.trim()) nextErrors.description = 'Enter a description members can understand.'
    if (!form.instructions.trim()) nextErrors.instructions = 'Enter exercise instructions.'
    setFieldErrors(nextErrors)
    if (Object.keys(nextErrors).length > 0) return
    setSubmitting(true)
    setError(null)
    try {
      const saved = mode === 'create' ? await createExercise(form) : await updateExercise(id!, form)
      navigate(`/admin/exercises/${saved.id}`)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The exercise could not be saved.')
    } finally {
      setSubmitting(false)
    }
  }

  if (loading) return <LoadingState message="Loading exercise..." />
  if (error && mode !== 'create' && !exercise) return <ErrorState message={error} />

  if (mode === 'details' && exercise) {
    return (
      <div className="space-y-4">
        <PageHeader
          title={exercise.name}
          description={exercise.description}
          actions={
            <>
              <Button asChild variant="outline" className="w-full sm:w-auto">
                <Link to="/admin/exercises">Back to library</Link>
              </Button>
              <Button asChild className="w-full sm:w-auto">
                <Link to={`/admin/exercises/${exercise.id}/edit`}>Edit exercise</Link>
              </Button>
            </>
          }
        />
        <div className="flex flex-wrap gap-2">
          <StatusBadge status={exercise.isActive ? 'Active' : 'Inactive'} />
          {exercise.isReferenced && <StatusBadge status="Used in plans" />}
        </div>
        <dl className="grid gap-4 rounded-2xl border border-border bg-card p-4 md:grid-cols-2">
          <Detail label="Primary muscle" value={formatWorkoutLabel(exercise.primaryMuscleGroup)} />
          <Detail label="Secondary muscles" value={exercise.secondaryMuscleGroups.map(formatWorkoutLabel).join(', ') || 'None'} />
          <Detail label="Category" value={formatWorkoutLabel(exercise.category)} />
          <Detail label="Equipment" value={formatWorkoutLabel(exercise.equipment)} />
          <Detail label="Difficulty" value={exercise.difficulty} />
          <Detail label="Instructions" value={exercise.instructions} />
          <Detail label="Breathing guidance" value={exercise.breathingGuidance || 'Not provided'} />
          <Detail label="Safety notes" value={exercise.safetyNotes || 'Not provided'} />
          <Detail label="Image URL" value={exercise.imageUrl || 'Not provided'} href={exercise.imageUrl} />
          <Detail label="Video URL" value={exercise.videoUrl || 'Not provided'} href={exercise.videoUrl} />
        </dl>
        <p className="text-sm text-muted-foreground">Use appropriate technique and seek qualified guidance where necessary. Stop if you feel pain.</p>
      </div>
    )
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title={mode === 'create' ? 'Add exercise' : 'Edit exercise'}
        description="Write instructions that ordinary gym members can follow safely."
      />
      <form className="grid gap-4 lg:grid-cols-2" onSubmit={(event) => void handleSubmit(event)} noValidate>
        <div className="space-y-2 lg:col-span-2">
          <Label htmlFor="name">Exercise name</Label>
          <Input id="name" value={form.name} onChange={(event) => update('name', event.target.value)} aria-invalid={Boolean(fieldErrors.name)} />
          {fieldErrors.name && <p className="text-sm text-destructive">{fieldErrors.name}</p>}
        </div>
        <div className="space-y-2 lg:col-span-2">
          <Label htmlFor="description">Description</Label>
          <Textarea id="description" value={form.description} onChange={(event) => update('description', event.target.value)} aria-invalid={Boolean(fieldErrors.description)} />
          {fieldErrors.description && <p className="text-sm text-destructive">{fieldErrors.description}</p>}
        </div>
        <SelectField id="primaryMuscleGroup" label="Primary muscle group" value={form.primaryMuscleGroup} options={muscleGroups} onChange={(value) => update('primaryMuscleGroup', value as MuscleGroup)} />
        <SelectField id="category" label="Category" value={form.category} options={exerciseCategories} onChange={(value) => update('category', value as ExerciseCategory)} />
        <SelectField id="equipment" label="Equipment" value={form.equipment} options={equipmentTypes} onChange={(value) => update('equipment', value as EquipmentType)} />
        <SelectField id="difficulty" label="Difficulty" value={form.difficulty} options={difficultyLevels} onChange={(value) => update('difficulty', value as DifficultyLevel)} />
        <div className="space-y-2 lg:col-span-2">
          <p className="text-sm font-medium">Secondary muscle groups</p>
          <div className="grid grid-cols-2 gap-2 md:grid-cols-3">
            {muscleGroups.filter((item) => item !== form.primaryMuscleGroup).map((item) => {
              const checked = form.secondaryMuscleGroups.includes(item)
              return (
                <label key={item} className="flex min-h-12 items-center gap-2 rounded-xl border border-border px-3 text-sm">
                  <input
                    type="checkbox"
                    checked={checked}
                    onChange={() =>
                      update(
                        'secondaryMuscleGroups',
                        checked ? form.secondaryMuscleGroups.filter((group) => group !== item) : [...form.secondaryMuscleGroups, item],
                      )
                    }
                  />
                  {formatWorkoutLabel(item)}
                </label>
              )
            })}
          </div>
        </div>
        <div className="space-y-2 lg:col-span-2">
          <Label htmlFor="instructions">Instructions</Label>
          <Textarea id="instructions" value={form.instructions} onChange={(event) => update('instructions', event.target.value)} aria-invalid={Boolean(fieldErrors.instructions)} />
          {fieldErrors.instructions && <p className="text-sm text-destructive">{fieldErrors.instructions}</p>}
        </div>
        <div className="space-y-2">
          <Label htmlFor="breathingGuidance">Breathing guidance</Label>
          <Textarea id="breathingGuidance" value={form.breathingGuidance} onChange={(event) => update('breathingGuidance', event.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="safetyNotes">Safety notes</Label>
          <Textarea id="safetyNotes" value={form.safetyNotes} onChange={(event) => update('safetyNotes', event.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="imageUrl">Demonstration image URL</Label>
          <Input id="imageUrl" value={form.imageUrl} onChange={(event) => update('imageUrl', event.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="videoUrl">Demonstration video URL</Label>
          <Input id="videoUrl" value={form.videoUrl} onChange={(event) => update('videoUrl', event.target.value)} />
        </div>
        {error && (
          <div className="lg:col-span-2">
            <ErrorState message={error} />
          </div>
        )}
        <div className="lg:col-span-2">
          <FormActions>
            <Button type="submit" size="lg" className="w-full sm:w-auto" disabled={submitting}>
              {submitting ? 'Saving...' : mode === 'create' ? 'Create exercise' : 'Save exercise'}
            </Button>
            <Button asChild type="button" variant="outline" className="w-full sm:w-auto">
              <Link to="/admin/exercises">Cancel</Link>
            </Button>
          </FormActions>
        </div>
      </form>
    </div>
  )
}

function SelectField({
  id,
  label,
  value,
  options,
  onChange,
}: {
  id: string
  label: string
  value: string
  options: string[]
  onChange: (value: string) => void
}) {
  return (
    <div className="space-y-2">
      <Label htmlFor={id}>{label}</Label>
      <select id={id} className="native-select" value={value} onChange={(event) => onChange(event.target.value)}>
        {options.map((item) => (
          <option key={item} value={item}>
            {formatWorkoutLabel(item)}
          </option>
        ))}
      </select>
    </div>
  )
}

function Detail({ label, value, href }: { label: string; value: string; href?: string | null }) {
  return (
    <div>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="mt-1 text-sm">
        {href ? (
          <a href={href} target="_blank" rel="noreferrer" className="text-primary underline-offset-4 hover:underline">
            {value}
          </a>
        ) : (
          value
        )}
      </dd>
    </div>
  )
}
