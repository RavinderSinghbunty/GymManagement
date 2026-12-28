import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  activateWorkoutPlan,
  createWorkoutPlanVersion,
  deactivateWorkoutPlan,
  difficultyLevels,
  formatWorkoutLabel,
  listWorkoutPlans,
  type WorkoutPlanListItem,
} from '@/api/workouts'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { StatusBadge } from '@/components/ui/status-badge'
import { Button } from '@/components/ui/button'
import { EmptyState, LoadingState } from '@/components/ui/feedback'
import { PageHeader } from '@/components/ui/page-header'
import { Input } from '@/components/ui/input'
import { DataCard, DesktopOnly, MobileOnly, PaginationBar } from '@/components/ui/mobile-list'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'

export function WorkoutPlanListPage() {
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [difficulty, setDifficulty] = useState('')
  const [page, setPage] = useState(1)
  const [items, setItems] = useState<WorkoutPlanListItem[]>([])
  const [totalPages, setTotalPages] = useState(1)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const debouncedSearch = useDebouncedValue(search)

  async function load() {
    const result = await listWorkoutPlans({
      search: debouncedSearch,
      status: status || undefined,
      difficulty: difficulty || undefined,
      page,
      pageSize: 10,
    })
    setItems(result.items)
    setTotalPages(Math.max(result.totalPages, 1))
    setError(null)
  }

  useEffect(() => {
    setLoading(true)
    listWorkoutPlans({
      search: debouncedSearch,
      status: status || undefined,
      difficulty: difficulty || undefined,
      page,
      pageSize: 10,
    })
      .then((result) => {
        setItems(result.items)
        setTotalPages(Math.max(result.totalPages, 1))
        setError(null)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Workout plans could not be loaded.'))
      .finally(() => setLoading(false))
  }, [debouncedSearch, status, difficulty, page])

  async function togglePlan(plan: WorkoutPlanListItem) {
    try {
      if (plan.status === 'Active') {
        if (!window.confirm(`Deactivate ${plan.name}? Existing member assignments will stay in place.`)) return
        await deactivateWorkoutPlan(plan.id)
      } else if (plan.currentVersionStatus === 'Draft') {
        if (!window.confirm(`Activate ${plan.name}?`)) return
        await activateWorkoutPlan(plan.id)
      } else {
        if (!window.confirm(`Create a new draft version of ${plan.name} before activating it again?`)) return
        await createWorkoutPlanVersion(plan.id)
      }
      await load()
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The workout plan could not be updated.')
    }
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title="Workout plans"
        description="Build reusable weekly plans and assign the current active version to members."
        actions={
          <Button asChild className="w-full sm:w-auto">
            <Link to="/admin/workout-plans/new">Create plan</Link>
          </Button>
        }
      />
      <div className="grid gap-3 md:grid-cols-3">
        <Input
          placeholder="Search workout plans"
          aria-label="Search workout plans"
          value={search}
          onChange={(event) => {
            setPage(1)
            setSearch(event.target.value)
          }}
        />
        <select className="native-select" aria-label="Plan status" value={status} onChange={(event) => { setPage(1); setStatus(event.target.value) }}>
          <option value="">All statuses</option>
          <option value="Draft">Draft</option>
          <option value="Active">Active</option>
          <option value="Inactive">Inactive</option>
        </select>
        <select className="native-select" aria-label="Difficulty" value={difficulty} onChange={(event) => { setPage(1); setDifficulty(event.target.value) }}>
          <option value="">All difficulties</option>
          {difficultyLevels.map((item) => (
            <option key={item} value={item}>{item}</option>
          ))}
        </select>
      </div>
      {error && <p className="text-sm text-destructive">{error}</p>}
      {loading && items.length === 0 && <LoadingState message="Loading workout plans..." />}
      {items.length === 0 && !error && !loading && <EmptyState message="No workout plans match the current search. Create a draft plan to get started." />}
      <MobileOnly>
        {items.map((plan) => (
          <DataCard
            key={plan.id}
            actions={
              <>
                <Button asChild variant="outline" className="w-full sm:w-auto">
                  <Link to={`/admin/workout-plans/${plan.id}`}>Preview</Link>
                </Button>
                <Button asChild variant="outline" className="w-full sm:w-auto">
                  <Link to={`/admin/workout-plans/${plan.id}/edit`}>Edit</Link>
                </Button>
                <Button type="button" variant="outline" className="w-full sm:w-auto" onClick={() => void togglePlan(plan)}>
                  {plan.status === 'Active' ? 'Deactivate' : plan.currentVersionStatus === 'Draft' ? 'Activate' : 'New version'}
                </Button>
              </>
            }
          >
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="text-base font-semibold">{plan.name}</p>
                <p className="text-sm text-muted-foreground">Version {plan.currentVersionNumber} · {plan.activeAssignmentCount} active assignments</p>
              </div>
              <StatusBadge status={plan.status} />
            </div>
            <p className="text-sm">{plan.difficulty ?? 'Draft'} · {plan.objective ? formatWorkoutLabel(plan.objective) : 'Objective pending'}</p>
          </DataCard>
        ))}
      </MobileOnly>
      <DesktopOnly>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Plan</TableHead>
              <TableHead>Version</TableHead>
              <TableHead>Difficulty</TableHead>
              <TableHead>Assignments</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((plan) => (
              <TableRow key={plan.id}>
                <TableCell>
                  <p className="font-medium">{plan.name}</p>
                  <p className="text-xs text-muted-foreground">{plan.objective ? formatWorkoutLabel(plan.objective) : 'Draft plan'}</p>
                </TableCell>
                <TableCell>v{plan.currentVersionNumber} · {plan.currentVersionStatus ?? 'Draft'}</TableCell>
                <TableCell>{plan.difficulty ?? '—'}</TableCell>
                <TableCell>{plan.activeAssignmentCount}</TableCell>
                <TableCell>
                  <StatusBadge status={plan.status} />
                </TableCell>
                <TableCell>
                  <div className="flex flex-wrap gap-2">
                    <Button asChild size="sm" variant="outline">
                      <Link to={`/admin/workout-plans/${plan.id}`}>Preview</Link>
                    </Button>
                    <Button asChild size="sm" variant="outline">
                      <Link to={`/admin/workout-plans/${plan.id}/edit`}>Edit</Link>
                    </Button>
                    <Button type="button" size="sm" variant="outline" onClick={() => void togglePlan(plan)}>
                      {plan.status === 'Active' ? 'Deactivate' : plan.currentVersionStatus === 'Draft' ? 'Activate' : 'New version'}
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
