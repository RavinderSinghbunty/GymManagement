import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { formatGymTime, parseUtcTimestamp } from '@/api/engagement'
import {
  issueKioskActivationCode,
  listKiosks,
  registerKiosk,
  revokeKiosk,
  type Kiosk,
  type KioskActivationCode,
  type KioskEventType,
  type KioskStatus,
} from '@/api/kiosk'
import { BottomSheet } from '@/components/ui/bottom-sheet'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'
import { FailureNotice } from '@/components/ui/failure-notice'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { DataCard } from '@/components/ui/mobile-list'
import { PageHeader } from '@/components/ui/page-header'
import { StatusBadge } from '@/components/ui/status-badge'
import { describeFailure, type ApiFailure } from '@/lib/api-failure'

const statusLabels: Record<KioskStatus, string> = {
  AwaitingActivation: 'Waiting for activation',
  Active: 'Active',
  Expired: 'Expired',
  Revoked: 'Revoked',
}

const eventLabels: Record<KioskEventType, string> = {
  Registered: 'Registered',
  ActivationCodeIssued: 'New activation code created',
  Activated: 'Activated on a tablet',
  Revoked: 'Revoked',
}

export function KioskManagementPage() {
  const [kiosks, setKiosks] = useState<Kiosk[] | null>(null)
  const [loadFailure, setLoadFailure] = useState<ApiFailure | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [name, setName] = useState('')
  const [code, setCode] = useState<KioskActivationCode | null>(null)
  const [revoking, setRevoking] = useState<Kiosk | null>(null)
  const [working, setWorking] = useState(false)

  const load = useCallback(async () => {
    try {
      setKiosks(await listKiosks())
      setLoadFailure(null)
    } catch (cause) {
      setLoadFailure(describeFailure(cause))
    }
  }, [])

  useEffect(() => {
    void load()
  }, [load])

  async function run(action: () => Promise<void>) {
    if (working) return
    setWorking(true)
    setError(null)
    try {
      await action()
      await load()
    } catch (cause) {
      setError(describeFailure(cause).message)
    } finally {
      setWorking(false)
    }
  }

  function onRegister(event: FormEvent) {
    event.preventDefault()
    void run(async () => {
      setCode(await registerKiosk(name.trim()))
      setName('')
    })
  }

  return (
    <div className="space-y-4">
      <PageHeader title="Attendance Kiosks" description="Tablets at the gym entrance that scan member QR codes." />
      <Card>
        <CardHeader>
          <CardTitle>Register a kiosk</CardTitle>
          <CardDescription>Give the tablet a name you will recognise, for example “Main entrance”.</CardDescription>
        </CardHeader>
        <CardContent>
          <form className="flex flex-col gap-3 sm:flex-row sm:items-end" onSubmit={onRegister}>
            <div className="flex-1 space-y-2">
              <Label htmlFor="kioskName">Kiosk name</Label>
              <Input id="kioskName" value={name} maxLength={80} onChange={(event) => setName(event.target.value)} required />
            </div>
            <Button type="submit" className="w-full sm:w-auto" disabled={working || !name.trim()}>
              Register kiosk
            </Button>
          </form>
        </CardContent>
      </Card>
      {code && <ActivationCodePanel key={code.activationCode} code={code} onClose={() => { setCode(null); void load() }} />}
      {error && <ErrorState message={error} />}
      <BottomSheet title="Revoke this kiosk?" open={Boolean(revoking)} onClose={() => setRevoking(null)}>
        {revoking && (
          <>
            <p className="text-sm text-muted-foreground">
              “{revoking.name}” will stop recording attendance immediately and cannot be used again. Past attendance is kept. To use the tablet
              later, register a new kiosk.
            </p>
            <div className="mt-4 flex flex-col gap-2 sm:flex-row">
              <Button
                type="button"
                variant="destructive"
                disabled={working}
                onClick={() =>
                  void run(async () => {
                    await revokeKiosk(revoking.id)
                    if (code?.kioskId === revoking.id) setCode(null)
                    setRevoking(null)
                  })
                }
              >
                {working ? 'Revoking...' : 'Revoke kiosk'}
              </Button>
              <Button type="button" variant="outline" disabled={working} onClick={() => setRevoking(null)}>
                Cancel
              </Button>
            </div>
          </>
        )}
      </BottomSheet>
      {loadFailure && <FailureNotice failure={loadFailure} onRetry={() => void load()} />}
      {!kiosks && !loadFailure && <LoadingState message="Loading kiosks..." />}
      {kiosks?.length === 0 && <EmptyState message="No kiosks registered yet." />}
      <div className="grid gap-3 xl:grid-cols-2">
        {kiosks?.map((kiosk) => (
          <DataCard
            key={kiosk.id}
            actions={
              kiosk.status !== 'Revoked' && (
                <>
                  <Button
                    type="button"
                    variant="outline"
                    disabled={working}
                    onClick={() => void run(async () => setCode(await issueKioskActivationCode(kiosk.id)))}
                  >
                    New activation code
                  </Button>
                  <Button type="button" variant="destructive" disabled={working} onClick={() => setRevoking(kiosk)}>
                    Revoke
                  </Button>
                </>
              )
            }
          >
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-base font-semibold wrap-anywhere">{kiosk.name}</h3>
              <StatusBadge status={statusLabels[kiosk.status]} />
            </div>
            <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
              <Detail label="Registered" value={kiosk.createdAtUtc} />
              <Detail label="Activated" value={kiosk.activatedAtUtc} />
              <Detail label="Last used" value={kiosk.lastSeenAtUtc} />
              {kiosk.revokedAtUtc && <Detail label="Revoked" value={kiosk.revokedAtUtc} />}
            </dl>
            <details className="text-sm">
              <summary className="min-h-11 cursor-pointer content-center text-muted-foreground">History</summary>
              <ul className="space-y-2">
                {kiosk.recentEvents.map((event) => (
                  <li key={`${event.type}-${event.occurredAtUtc}`}>
                    <p>
                      {eventLabels[event.type]}
                      {event.actorUserName && ` by ${event.actorUserName}`}
                    </p>
                    <p className="text-xs text-muted-foreground">{formatGymTime(event.occurredAtUtc)}</p>
                  </li>
                ))}
              </ul>
            </details>
          </DataCard>
        ))}
      </div>
    </div>
  )
}

function ActivationCodePanel({ code, onClose }: { code: KioskActivationCode; onClose: () => void }) {
  const [expired, setExpired] = useState(false)

  useEffect(() => {
    const remaining = parseUtcTimestamp(code.expiresAtUtc).getTime() - Date.now()
    const timer = window.setTimeout(() => setExpired(true), Math.max(0, remaining))
    return () => window.clearTimeout(timer)
  }, [code.expiresAtUtc])

  return (
    <Card className="border border-primary/60" role="status">
      <CardHeader>
        <CardTitle>Activation code for {code.kioskName}</CardTitle>
        <CardDescription>
          {expired
            ? 'This code has expired. Create a new activation code for this kiosk.'
            : `Works once, until ${formatGymTime(code.expiresAtUtc)}. It is not shown again after you close it.`}
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {!expired && (
          <>
            <p className="font-mono text-2xl font-semibold tracking-widest text-primary select-all sm:text-4xl">{code.activationCode}</p>
            <p className="text-sm">
              On the tablet, open <span className="font-medium break-all">{window.location.origin}/kiosk/attendance</span> and enter this code.
            </p>
          </>
        )}
        <Button type="button" variant="outline" onClick={onClose}>
          Close code
        </Button>
      </CardContent>
    </Card>
  )
}

function Detail({ label, value }: { label: string; value?: string | null }) {
  return (
    <>
      <dt className="text-muted-foreground">{label}</dt>
      <dd>{value ? formatGymTime(value) : 'Not yet'}</dd>
    </>
  )
}
