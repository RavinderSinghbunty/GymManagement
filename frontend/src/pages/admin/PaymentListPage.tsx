import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatInr } from '@/api/memberships'
import { formatPaymentMethod, listPayments, type Payment } from '@/api/payments'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { Label } from '@/components/ui/label'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { EmptyState, LoadingState } from '@/components/ui/feedback'
import { PageHeader } from '@/components/ui/page-header'
import { Input } from '@/components/ui/input'
import { DataCard, DesktopOnly, MobileOnly, PaginationBar } from '@/components/ui/mobile-list'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'

export function PaymentListPage() {
  const [search, setSearch] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [method, setMethod] = useState('')
  const [page, setPage] = useState(1)
  const [items, setItems] = useState<Payment[]>([])
  const [totalPages, setTotalPages] = useState(1)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const debouncedSearch = useDebouncedValue(search)

  useEffect(() => {
    setLoading(true)
    listPayments({ search: debouncedSearch, from: from || undefined, to: to || undefined, method: method || undefined, page, pageSize: 10 })
      .then((result) => {
        setItems(result.items)
        setTotalPages(Math.max(result.totalPages, 1))
        setError(null)
      })
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Payments could not be loaded.'))
      .finally(() => setLoading(false))
  }, [debouncedSearch, from, to, method, page])

  return (
    <div className="space-y-4">
      <PageHeader
        title="Payments"
        description="Record and review membership fee collections."
        actions={
          <Button asChild className="w-full sm:w-auto">
            <Link to="/admin/members">Collect payment</Link>
          </Button>
        }
      />
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <Input placeholder="Receipt, member or code" aria-label="Search payments" value={search} onChange={(event) => { setPage(1); setSearch(event.target.value) }} />
        <div className="space-y-2">
          <Label htmlFor="paymentFrom">From date</Label>
          <Input id="paymentFrom" type="date" value={from} onChange={(event) => { setPage(1); setFrom(event.target.value) }} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="paymentTo">To date</Label>
          <Input id="paymentTo" type="date" value={to} onChange={(event) => { setPage(1); setTo(event.target.value) }} />
        </div>
        <select className="native-select" aria-label="Payment method" value={method} onChange={(event) => { setPage(1); setMethod(event.target.value) }}>
          <option value="">All methods</option>
          <option value="Cash">Cash</option>
          <option value="Upi">UPI</option>
          <option value="BankTransfer">Bank Transfer</option>
        </select>
      </div>
      {error && <p className="text-sm text-destructive">{error}</p>}
      {loading && items.length === 0 && <LoadingState message="Loading payments..." />}
      {items.length === 0 && !error && !loading && <EmptyState message="No payments match the current filters." />}
      <MobileOnly>
        {items.map((payment) => (
          <DataCard
            key={payment.id}
            actions={
              <Button asChild variant="outline" className="w-full">
                <Link to={`/admin/payments/${payment.id}`}>Open payment</Link>
              </Button>
            }
          >
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="text-base font-semibold">{payment.memberName}</p>
                <p className="text-sm text-muted-foreground">{payment.memberCode}</p>
              </div>
              <p className="text-base font-semibold text-primary">{formatInr(payment.amount)}</p>
            </div>
            <p className="text-sm">{payment.receiptNumber}{payment.isReversed ? ' · Reversed' : ''}</p>
            <p className="text-sm text-muted-foreground">
              {payment.planName} · {formatPaymentMethod(payment.method)}
            </p>
            <p className="text-sm text-muted-foreground">
              {new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}
            </p>
          </DataCard>
        ))}
      </MobileOnly>
      <DesktopOnly>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Receipt</TableHead>
              <TableHead>Member</TableHead>
              <TableHead>Plan</TableHead>
              <TableHead>Amount</TableHead>
              <TableHead>Method</TableHead>
              <TableHead>Reference</TableHead>
              <TableHead>Date</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((payment) => (
              <TableRow key={payment.id}>
                <TableCell>
                  <Link className="font-medium hover:underline" to={`/admin/payments/${payment.id}`}>
                    {payment.receiptNumber}
                  </Link>
                  {payment.isReversed && <Badge className="ml-2" variant="secondary">Reversed</Badge>}
                </TableCell>
                <TableCell>
                  {payment.memberName}
                  <p className="text-xs text-muted-foreground">{payment.memberCode}</p>
                </TableCell>
                <TableCell>{payment.planName}</TableCell>
                <TableCell>{formatInr(payment.amount)}</TableCell>
                <TableCell>{formatPaymentMethod(payment.method)}</TableCell>
                <TableCell>{payment.transactionReference || '—'}</TableCell>
                <TableCell>{new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}</TableCell>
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
