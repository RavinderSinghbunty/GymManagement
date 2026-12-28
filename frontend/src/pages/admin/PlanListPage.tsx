import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  activateMembershipPlan,
  deactivateMembershipPlan,
  formatDuration,
  formatInr,
  listMembershipPlans,
  type MembershipPlan,
} from '@/api/memberships'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { StatusBadge } from '@/components/ui/status-badge'
import { Button } from '@/components/ui/button'
import { EmptyState, LoadingState } from '@/components/ui/feedback'
import { PageHeader } from '@/components/ui/page-header'
import { Input } from '@/components/ui/input'
import { DataCard, DesktopOnly, MobileOnly, PaginationBar } from '@/components/ui/mobile-list'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'

export function PlanListPage() {
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)
  const [items, setItems] = useState<MembershipPlan[]>([])
  const [totalPages, setTotalPages] = useState(1)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const debouncedSearch = useDebouncedValue(search)

  async function load() {
    const result = await listMembershipPlans({
      search: debouncedSearch,
      status: status || undefined,
      page,
      pageSize: 10,
    })
    setItems(result.items)
    setTotalPages(Math.max(result.totalPages, 1))
    setError(null)
  }

  useEffect(() => {
    setLoading(true)
    listMembershipPlans({
      search: debouncedSearch,
      status: status || undefined,
      page,
      pageSize: 10,
    })
      .then((result) => {
        setItems(result.items)
        setTotalPages(Math.max(result.totalPages, 1))
        setError(null)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Plans could not be loaded.'))
      .finally(() => setLoading(false))
  }, [debouncedSearch, status, page])

  async function togglePlan(plan: MembershipPlan) {
    const action = plan.status === 'Active' ? 'deactivate' : 'activate'
    if (!window.confirm(`${action === 'deactivate' ? 'Deactivate' : 'Activate'} ${plan.name}?`)) return
    try {
      if (plan.status === 'Active') {
        await deactivateMembershipPlan(plan.id)
      } else {
        await activateMembershipPlan(plan.id)
      }
      await load()
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The plan could not be updated.')
    }
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title="Membership plans"
        description="Create and manage plans used for member subscriptions."
        actions={
          <Button asChild className="w-full sm:w-auto">
            <Link to="/admin/plans/new">Add plan</Link>
          </Button>
        }
      />
      <div className="grid gap-3 md:grid-cols-[1fr_180px]">
        <Input
          placeholder="Search plans"
          aria-label="Search plans"
          value={search}
          onChange={(event) => {
            setPage(1)
            setSearch(event.target.value)
          }}
        />
        <select
          className="native-select"
          aria-label="Plan status"
          value={status}
          onChange={(event) => {
            setPage(1)
            setStatus(event.target.value)
          }}
        >
          <option value="">All plan statuses</option>
          <option value="Active">Active</option>
          <option value="Inactive">Inactive</option>
        </select>
      </div>
      {error && <p className="text-sm text-destructive">{error}</p>}
      {loading && items.length === 0 && <LoadingState message="Loading plans..." />}
      {items.length === 0 && !error && !loading && <EmptyState message="No membership plans match the current search." />}
      <MobileOnly>
        {items.map((plan) => (
          <DataCard
            key={plan.id}
            actions={
              <>
                <Button asChild variant="outline" className="w-full sm:w-auto">
                  <Link to={`/admin/plans/${plan.id}/edit`}>Edit</Link>
                </Button>
                <Button type="button" variant="outline" className="w-full sm:w-auto" onClick={() => void togglePlan(plan)}>
                  {plan.status === 'Active' ? 'Deactivate' : 'Activate'}
                </Button>
              </>
            }
          >
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="text-base font-semibold">{plan.name}</p>
                {plan.description && <p className="text-sm text-muted-foreground">{plan.description}</p>}
              </div>
              <StatusBadge status={plan.status} />
            </div>
            <p className="text-sm">{formatDuration(plan.durationValue, plan.durationUnit)}</p>
            <p className="text-base font-semibold text-primary">{formatInr(plan.price)}</p>
          </DataCard>
        ))}
      </MobileOnly>
      <DesktopOnly>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Plan</TableHead>
              <TableHead>Duration</TableHead>
              <TableHead>Price</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((plan) => (
              <TableRow key={plan.id}>
                <TableCell>
                  <p className="font-medium">{plan.name}</p>
                  {plan.description && <p className="text-xs text-muted-foreground">{plan.description}</p>}
                </TableCell>
                <TableCell>{formatDuration(plan.durationValue, plan.durationUnit)}</TableCell>
                <TableCell>{formatInr(plan.price)}</TableCell>
                <TableCell>
                  <StatusBadge status={plan.status} />
                </TableCell>
                <TableCell>
                  <div className="flex flex-wrap gap-2">
                    <Button asChild size="sm" variant="outline">
                      <Link to={`/admin/plans/${plan.id}/edit`}>Edit</Link>
                    </Button>
                    <Button type="button" size="sm" variant="outline" onClick={() => void togglePlan(plan)}>
                      {plan.status === 'Active' ? 'Deactivate' : 'Activate'}
                    </Button>
                  </div>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </DesktopOnly>
      <PaginationBar
        page={page}
        totalPages={totalPages}
        onPrevious={() => setPage((current) => current - 1)}
        onNext={() => setPage((current) => current + 1)}
      />
    </div>
  )
}
