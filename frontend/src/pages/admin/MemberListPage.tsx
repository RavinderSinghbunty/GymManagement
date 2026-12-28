import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  listMembers,
  type MemberListItem,
  type MemberSortField,
  type SortDirection,
} from '@/api/members'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { MemberPhoto } from '@/components/members/MemberPhoto'
import { StatusBadge } from '@/components/ui/status-badge'
import { Button } from '@/components/ui/button'
import { EmptyState, LoadingState } from '@/components/ui/feedback'
import { PageHeader } from '@/components/ui/page-header'
import { Input } from '@/components/ui/input'
import { DataCard, DesktopOnly, MobileOnly, PaginationBar } from '@/components/ui/mobile-list'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'

const columns: { field?: MemberSortField; label: string }[] = [
  { field: 'memberCode', label: 'Code' },
  { field: 'fullName', label: 'Name' },
  { label: 'Mobile' },
  { field: 'joiningDate', label: 'Joined' },
  { field: 'accountStatus', label: 'Account status' },
]

export function MemberListPage() {
  const [search, setSearch] = useState('')
  const [accountStatus, setAccountStatus] = useState('')
  const [sortBy, setSortBy] = useState<MemberSortField>('memberCode')
  const [sortDirection, setSortDirection] = useState<SortDirection>('asc')
  const [page, setPage] = useState(1)
  const [items, setItems] = useState<MemberListItem[]>([])
  const [totalPages, setTotalPages] = useState(1)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const debouncedSearch = useDebouncedValue(search)

  useEffect(() => {
    setLoading(true)
    listMembers({
      search: debouncedSearch,
      accountStatus: accountStatus || undefined,
      sortBy,
      sortDirection,
      page,
      pageSize: 10,
    })
      .then((result) => {
        setItems(result.items)
        setTotalPages(Math.max(result.totalPages, 1))
        setError(null)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Members could not be loaded.'))
      .finally(() => setLoading(false))
  }, [debouncedSearch, accountStatus, sortBy, sortDirection, page])

  function toggleSort(field: MemberSortField) {
    setPage(1)
    if (sortBy === field) {
      setSortDirection((current) => (current === 'asc' ? 'desc' : 'asc'))
      return
    }
    setSortBy(field)
    setSortDirection('asc')
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title="Members"
        description="Search, filter and manage gym members."
        actions={
          <Button asChild className="w-full sm:w-auto">
            <Link to="/admin/members/new">Add member</Link>
          </Button>
        }
      />
      <div className="grid gap-3 md:grid-cols-[1fr_180px]">
        <Input
          placeholder="Name, mobile or code"
          aria-label="Search members"
          value={search}
          onChange={(event) => {
            setPage(1)
            setSearch(event.target.value)
          }}
        />
        <select
          className="native-select"
          aria-label="Account status"
          value={accountStatus}
          onChange={(event) => {
            setPage(1)
            setAccountStatus(event.target.value)
          }}
        >
          <option value="">All account statuses</option>
          <option value="Active">Active</option>
          <option value="Inactive">Inactive</option>
        </select>
      </div>
      {error && <p className="text-sm text-destructive">{error}</p>}
      {loading && items.length === 0 && <LoadingState message="Loading members..." />}
      {items.length === 0 && !error && !loading && <EmptyState message="No members match the current search." />}
      <MobileOnly>
        {items.map((member) => (
          <DataCard
            key={member.id}
            actions={
              <Button asChild variant="outline" className="w-full">
                <Link to={`/admin/members/${member.id}`}>Open profile</Link>
              </Button>
            }
          >
            <div className="flex items-start justify-between gap-3">
              <div className="flex min-w-0 items-center gap-3">
                <MemberPhoto memberId={member.id} name={member.fullName} hasPhoto={member.hasPhoto} size="thumbnail" />
                <div className="min-w-0">
                  <p className="text-base font-semibold break-words">{member.fullName}</p>
                  <p className="text-sm text-muted-foreground">{member.memberCode}</p>
                </div>
              </div>
              <StatusBadge status={member.accountStatus} />
            </div>
            <p className="text-sm">{member.mobileNumber}</p>
            <p className="text-sm text-muted-foreground">Joined {member.joiningDate}</p>
          </DataCard>
        ))}
      </MobileOnly>
      <DesktopOnly>
        <Table>
          <TableHeader>
            <TableRow>
              {columns.map((column) => (
                <TableHead key={column.label}>
                  {column.field ? (
                    <button
                      type="button"
                      className="min-h-11 font-medium hover:underline"
                      onClick={() => toggleSort(column.field!)}
                    >
                      {column.label}
                      {sortBy === column.field ? (sortDirection === 'asc' ? ' ↑' : ' ↓') : ''}
                    </button>
                  ) : (
                    column.label
                  )}
                </TableHead>
              ))}
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((member) => (
              <TableRow key={member.id}>
                <TableCell>
                  <Link className="font-medium hover:underline" to={`/admin/members/${member.id}`}>
                    {member.memberCode}
                  </Link>
                </TableCell>
                <TableCell>
                  <div className="flex items-center gap-3">
                    <MemberPhoto memberId={member.id} name={member.fullName} hasPhoto={member.hasPhoto} size="thumbnail" />
                    {member.fullName}
                  </div>
                </TableCell>
                <TableCell>{member.mobileNumber}</TableCell>
                <TableCell>{member.joiningDate}</TableCell>
                <TableCell>
                  <StatusBadge status={member.accountStatus} />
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
