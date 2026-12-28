import { useEffect, useState } from 'react'
import { getMemberDevices, revokeMemberDevice, type MemberPortalDevice } from '@/api/memberPortal'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export function MemberDevicesPage() {
  const [devices, setDevices] = useState<MemberPortalDevice[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)

  async function load() {
    setDevices(await getMemberDevices())
  }

  useEffect(() => {
    load().catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Your devices could not be loaded.'))
  }, [])

  async function onRevoke(device: MemberPortalDevice) {
    if (!window.confirm(`Revoke ${device.deviceName}? That phone will need to activate again.`)) return
    setError(null)
    setMessage(null)
    try {
      await revokeMemberDevice(device.id)
      await load()
      setMessage('The device was revoked.')
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'The device could not be revoked.')
    }
  }

  if (error && !devices) return <p className="text-sm text-destructive">{error}</p>
  if (!devices) return <p className="text-sm text-muted-foreground">Loading your devices...</p>

  const current = devices.find((device) => device.isCurrent)
  const others = devices.filter((device) => !device.isCurrent)

  return (
    <div className="space-y-4">
      <Card>
        <CardHeader>
          <CardTitle>My Devices</CardTitle>
          <CardDescription>Use Logout to sign out of this phone. Other remembered phones can be revoked here.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          {message && <p className="text-sm font-medium">{message}</p>}
          {error && <p className="text-sm text-destructive">{error}</p>}
          {current && <DeviceCard device={current} />}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Other remembered devices</CardTitle>
        </CardHeader>
        <CardContent className="space-y-3">
          {others.length === 0 && <p className="text-sm text-muted-foreground">No other remembered devices.</p>}
          {others.map((device) => (
            <div key={device.id} className="space-y-2">
              <DeviceCard device={device} />
              {!device.isRevoked && (
                <Button type="button" variant="outline" onClick={() => void onRevoke(device)}>
                  Revoke device
                </Button>
              )}
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}

function DeviceCard({ device }: { device: MemberPortalDevice }) {
  return (
    <div className="rounded-lg border px-3 py-2 text-sm">
      <div className="flex items-center justify-between gap-2">
        <p className="font-medium">{device.deviceName}</p>
        <Badge variant={device.isRevoked ? 'secondary' : 'default'}>{device.isRevoked ? 'Revoked' : device.isCurrent ? 'This phone' : 'Active'}</Badge>
      </div>
      <p className="text-muted-foreground">Registered {formatDate(device.createdAtUtc)}</p>
      <p className="text-muted-foreground">Last used {formatDate(device.lastSeenAtUtc)}</p>
    </div>
  )
}

function formatDate(value: string) {
  return new Date(value).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata' })
}
