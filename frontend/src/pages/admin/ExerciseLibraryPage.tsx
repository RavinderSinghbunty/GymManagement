import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  activateExercise,
  deactivateExercise,
  difficultyLevels,
  exerciseCategories,
  formatWorkoutLabel,
  listExercises,
  muscleGroups,
  type Exercise,
} from '@/api/workouts'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { StatusBadge } from '@/components/ui/status-badge'
import { Button } from '@/components/ui/button'
import { EmptyState, LoadingState } from '@/components/ui/feedback'
import { PageHeader } from '@/components/ui/page-header'
import { Input } from '@/components/ui/input'
import { DataCard, DesktopOnly, MobileOnly, PaginationBar } from '@/components/ui/mobile-list'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'

export function ExerciseLibraryPage() {
  const [search, setSearch] = useState('')
  const [muscleGroup, setMuscleGroup] = useState('')
  const [category, setCategory] = useState('')
  const [difficulty, setDifficulty] = useState('')
  const [isActive, setIsActive] = useState('')
  const [page, setPage] = useState(1)
  const [items, setItems] = useState<Exercise[]>([])
  const [totalPages, setTotalPages] = useState(1)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const debouncedSearch = useDebouncedValue(search)

  async function load() {
    const result = await listExercises({
      search: debouncedSearch,
      muscleGroup: muscleGroup || undefined,
      category: category || undefined,
      difficulty: difficulty || undefined,
      isActive: isActive || undefined,
      page,
      pageSize: 10,
    })
    setItems(result.items)
    setTotalPages(Math.max(result.totalPages, 1))
    setError(null)
  }

  useEffect(() => {
    setLoading(true)
    listExercises({
      search: debouncedSearch,
      muscleGroup: muscleGroup || undefined,
      category: category || undefined,
      difficulty: difficulty || undefined,
      isActive: isActive || undefined,
      page,
      pageSize: 10,
    })
      .then((result) => {
        setItems(result.items)
        setTotalPages(Math.max(result.totalPages, 1))
        setError(null)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Exercises could not be loaded.'))
      .finally(() => setLoading(false))
  }, [debouncedSearch, muscleGroup, category, difficulty, isActive, page])

  async function toggleExercise(exercise: Exercise) {
    const action = exercise.isActive ? 'deactivate' : 'activate'
    if (!window.confirm(`${action === 'deactivate' ? 'Deactivate' : 'Activate'} ${exercise.name}?`)) return
    try {
      if (exercise.isActive) await deactivateExercise(exercise.id)
      else await activateExercise(exercise.id)
      await load()
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The exercise could not be updated.')
    }
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title="Exercise library"
        description="Create reusable exercises for self-guided workout plans."
        actions={
          <Button asChild className="w-full sm:w-auto">
            <Link to="/admin/exercises/new">Add exercise</Link>
          </Button>
        }
      />
      <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-5">
        <Input
          placeholder="Search exercises"
          aria-label="Search exercises"
          value={search}
          onChange={(event) => {
            setPage(1)
            setSearch(event.target.value)
          }}
        />
        <select className="native-select" aria-label="Muscle group" value={muscleGroup} onChange={(event) => { setPage(1); setMuscleGroup(event.target.value) }}>
          <option value="">All muscle groups</option>
          {muscleGroups.map((item) => (
            <option key={item} value={item}>{formatWorkoutLabel(item)}</option>
          ))}
        </select>
        <select className="native-select" aria-label="Category" value={category} onChange={(event) => { setPage(1); setCategory(event.target.value) }}>
          <option value="">All categories</option>
          {exerciseCategories.map((item) => (
            <option key={item} value={item}>{formatWorkoutLabel(item)}</option>
          ))}
        </select>
        <select className="native-select" aria-label="Difficulty" value={difficulty} onChange={(event) => { setPage(1); setDifficulty(event.target.value) }}>
          <option value="">All difficulties</option>
          {difficultyLevels.map((item) => (
            <option key={item} value={item}>{item}</option>
          ))}
        </select>
        <select className="native-select" aria-label="Exercise status" value={isActive} onChange={(event) => { setPage(1); setIsActive(event.target.value) }}>
          <option value="">All statuses</option>
          <option value="true">Active</option>
          <option value="false">Inactive</option>
        </select>
      </div>
      {error && <p className="text-sm text-destructive">{error}</p>}
      {loading && items.length === 0 && <LoadingState message="Loading exercises..." />}
      {items.length === 0 && !error && !loading && <EmptyState message="No exercises match the current search. Add the first exercise to start building plans." />}
      <MobileOnly>
        {items.map((exercise) => (
          <DataCard
            key={exercise.id}
            actions={
              <>
                <Button asChild variant="outline" className="w-full sm:w-auto">
                  <Link to={`/admin/exercises/${exercise.id}`}>Details</Link>
                </Button>
                <Button asChild variant="outline" className="w-full sm:w-auto">
                  <Link to={`/admin/exercises/${exercise.id}/edit`}>Edit</Link>
                </Button>
                <Button type="button" variant="outline" className="w-full sm:w-auto" onClick={() => void toggleExercise(exercise)}>
                  {exercise.isActive ? 'Deactivate' : 'Activate'}
                </Button>
              </>
            }
          >
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="text-base font-semibold">{exercise.name}</p>
                <p className="text-sm text-muted-foreground">{exercise.description}</p>
              </div>
              <StatusBadge status={exercise.isActive ? 'Active' : 'Inactive'} />
            </div>
            <p className="text-sm">{formatWorkoutLabel(exercise.primaryMuscleGroup)} · {formatWorkoutLabel(exercise.category)} · {exercise.difficulty}</p>
          </DataCard>
        ))}
      </MobileOnly>
      <DesktopOnly>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Exercise</TableHead>
              <TableHead>Muscle group</TableHead>
              <TableHead>Category</TableHead>
              <TableHead>Difficulty</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((exercise) => (
              <TableRow key={exercise.id}>
                <TableCell>
                  <p className="font-medium">{exercise.name}</p>
                  <p className="text-xs text-muted-foreground">{exercise.description}</p>
                </TableCell>
                <TableCell>{formatWorkoutLabel(exercise.primaryMuscleGroup)}</TableCell>
                <TableCell>{formatWorkoutLabel(exercise.category)}</TableCell>
                <TableCell>{exercise.difficulty}</TableCell>
                <TableCell>
                  <StatusBadge status={exercise.isActive ? 'Active' : 'Inactive'} />
                </TableCell>
                <TableCell>
                  <div className="flex flex-wrap gap-2">
                    <Button asChild size="sm" variant="outline">
                      <Link to={`/admin/exercises/${exercise.id}`}>Details</Link>
                    </Button>
                    <Button asChild size="sm" variant="outline">
                      <Link to={`/admin/exercises/${exercise.id}/edit`}>Edit</Link>
                    </Button>
                    <Button type="button" size="sm" variant="outline" onClick={() => void toggleExercise(exercise)}>
                      {exercise.isActive ? 'Deactivate' : 'Activate'}
                    </Button>
                  </div>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </DesktopOnly>
      <PaginationBar page={page} totalPages={totalPages} onPrevious={() => setPage((current) => current - 1)} onNext={() => setPage((current) => current + 1)} />
    </div>
  )
}
