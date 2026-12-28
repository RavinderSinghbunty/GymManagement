import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatInr, gymToday } from '@/api/memberships'
import {
  formatPaymentMethod,
  formatPaymentStatus,
  getCollectionReport,
  getOutstandingBalances,
  listPayments,
  type CollectionReport,
  type OutstandingBalance,
  type Payment,
} from '@/api/payments'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { DataCard, DesktopOnly, MobileOnly } from '@/components/ui/mobile-list'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'

export function ReportsPage() {
  const today = gymToday()
  const [from, setFrom] = useState(today.slice(0, 8) + '01')
  const [to, setTo] = useState(today)
  const [report, setReport] = useState<CollectionReport | null>(null)
  const [outstanding, setOutstanding] = useState<OutstandingBalance[]>([])
  const [history, setHistory] = useState<Payment[]>([])
  const [error, setError] = useState<string | null>(null)

  async function load() {
    const [collections, balances, payments] = await Promise.all([
      getCollectionReport(from, to),
      getOutstandingBalances(),
      listPayments({ from, to, page: 1, pageSize: 50 }),
    ])
    setReport(collections)
    setOutstanding(balances)
    setHistory(payments.items)
    setError(null)
  }

  useEffect(() => {
    load().catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Reports could not be loaded.'))
  }, [])

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold tracking-tight md:text-3xl">Reports</h2>
        <p className="text-sm text-muted-foreground">Collections and outstanding membership fees.</p>
      </div>
      <div className="flex flex-col gap-3 md:flex-row md:items-end">
        <div className="space-y-2 md:flex-1">
          <Label htmlFor="reportFrom">From date</Label>
          <Input id="reportFrom" type="date" value={from} onChange={(event) => setFrom(event.target.value)} />
        </div>
        <div className="space-y-2 md:flex-1">
          <Label htmlFor="reportTo">To date</Label>
          <Input id="reportTo" type="date" value={to} onChange={(event) => setTo(event.target.value)} />
        </div>
        <Button type="button" className="w-full md:w-auto" onClick={() => void load().catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Reports could not be loaded.'))}>
          Apply dates
        </Button>
      </div>
      {error && <p className="text-sm text-destructive">{error}</p>}
      <Card>
        <CardHeader>
          <CardTitle>Net collection {report ? formatInr(report.totalNetCollected) : '—'}</CardTitle>
        </CardHeader>
        <CardContent className="grid gap-4 lg:grid-cols-3">
          <ReportList title="Daily collection" rows={report?.daily.map((item) => [item.period, formatInr(item.amount)]) ?? []} />
          <ReportList title="Monthly collection" rows={report?.monthly.map((item) => [item.period, formatInr(item.amount)]) ?? []} />
          <ReportList title="By payment method" rows={report?.byMethod.map((item) => [formatPaymentMethod(item.method), formatInr(item.amount)]) ?? []} />
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Payment history</CardTitle>
        </CardHeader>
        <CardContent>
          <MobileOnly>
            {history.map((payment) => (
              <DataCard
                key={payment.id}
                actions={
                  <Button asChild variant="outline" className="w-full">
                    <Link to={`/admin/payments/${payment.id}`}>Open payment</Link>
                  </Button>
                }
              >
                <p className="font-semibold">{payment.memberName}</p>
                <p className="text-sm text-muted-foreground">{payment.receiptNumber}</p>
                <p className="font-medium text-primary">{formatInr(payment.amount)}</p>
                <p className="text-sm text-muted-foreground">
                  {formatPaymentMethod(payment.method)} · {new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}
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
                  <TableHead>Amount</TableHead>
                  <TableHead>Method</TableHead>
                  <TableHead>Date</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {history.map((payment) => (
                  <TableRow key={payment.id}>
                    <TableCell>
                      <Link className="hover:underline" to={`/admin/payments/${payment.id}`}>
                        {payment.receiptNumber}
                      </Link>
                    </TableCell>
                    <TableCell>
                      {payment.memberName}
                      <p className="text-xs text-muted-foreground">{payment.memberCode}</p>
                    </TableCell>
                    <TableCell>{formatInr(payment.amount)}</TableCell>
                    <TableCell>{formatPaymentMethod(payment.method)}</TableCell>
                    <TableCell>{new Date(payment.paidAtUtc).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </DesktopOnly>
          {history.length === 0 && <p className="mt-2 text-sm text-muted-foreground">No payments in this period.</p>}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Outstanding balances</CardTitle>
        </CardHeader>
        <CardContent>
          <MobileOnly>
            {outstanding.map((item) => (
              <DataCard
                key={item.subscriptionId}
                actions={
                  <Button asChild variant="outline" className="w-full">
                    <Link to={`/admin/members/${item.memberId}`}>Open member</Link>
                  </Button>
                }
              >
                <p className="font-semibold">{item.memberName}</p>
                <p className="text-sm text-muted-foreground">{item.memberCode}</p>
                <p className="text-sm">{item.planName}</p>
                <p className="text-sm">Received {formatInr(item.totalReceived)}</p>
                <p className="font-semibold text-primary">Outstanding {formatInr(item.outstandingAmount)}</p>
                <p className="text-sm">{formatPaymentStatus(item.paymentStatus)}</p>
              </DataCard>
            ))}
          </MobileOnly>
          <DesktopOnly>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Member</TableHead>
                  <TableHead>Plan</TableHead>
                  <TableHead>Received</TableHead>
                  <TableHead>Outstanding</TableHead>
                  <TableHead>Status</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {outstanding.map((item) => (
                  <TableRow key={item.subscriptionId}>
                    <TableCell>
                      <Link className="hover:underline" to={`/admin/members/${item.memberId}`}>
                        {item.memberName}
                      </Link>
                      <p className="text-xs text-muted-foreground">{item.memberCode}</p>
                    </TableCell>
                    <TableCell>{item.planName}</TableCell>
                    <TableCell>{formatInr(item.totalReceived)}</TableCell>
                    <TableCell>{formatInr(item.outstandingAmount)}</TableCell>
                    <TableCell>{formatPaymentStatus(item.paymentStatus)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </DesktopOnly>
        </CardContent>
      </Card>
    </div>
  )
}

function ReportList({ title, rows }: { title: string; rows: string[][] }) {
  return (
    <div>
      <p className="mb-2 text-sm font-medium">{title}</p>
      {rows.length === 0 && <p className="text-sm text-muted-foreground">No collections in this period.</p>}
      {rows.map((row) => (
        <div key={row[0]} className="flex justify-between border-b py-1 text-sm">
          <span>{row[0]}</span>
          <span>{row[1]}</span>
        </div>
      ))}
    </div>
  )
}
