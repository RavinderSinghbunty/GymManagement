import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import QRCode from 'qrcode'
import {
  getAttendanceQr,
  getAttendanceSettings,
  updateAttendanceSettings,
  type AttendanceSettings,
} from '@/api/attendance'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function AttendanceQrPage() {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const [settings, setSettings] = useState<AttendanceSettings | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [saved, setSaved] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  async function load() {
    const [qr, current] = await Promise.all([getAttendanceQr(), getAttendanceSettings()])
    setSettings(current)
    if (canvasRef.current) {
      await QRCode.toCanvas(canvasRef.current, qr.attendanceUrl, { width: 280, margin: 1 })
    }
  }

  useEffect(() => {
    load().catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'The QR code could not be loaded.'))
  }, [])

  async function onSave(event: FormEvent) {
    event.preventDefault()
    if (!settings || saving) return
    setSaving(true)
    try {
      const updated = await updateAttendanceSettings(settings)
      setSettings(updated)
      setSaved('Settings saved.')
      setError(null)
      await load()
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Settings could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  function download() {
    const canvas = canvasRef.current
    if (!canvas) return
    const link = document.createElement('a')
    link.href = canvas.toDataURL('image/png')
    link.download = 'gym-attendance-qr.png'
    link.click()
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap gap-2 print:hidden">
        <Button asChild variant="outline">
          <Link to="/admin/attendance">Back to attendance</Link>
        </Button>
        <Button type="button" onClick={() => window.print()}>Print QR code</Button>
        <Button type="button" variant="outline" onClick={download}>Download QR code</Button>
      </div>
      {error && <p className="text-sm text-destructive print:hidden">{error}</p>}
      {saved && <p className="text-sm print:hidden">{saved}</p>}
      <Card className="print:border-0 print:shadow-none">
        <CardHeader>
          <CardTitle>{settings?.gymName ?? 'Gym attendance'}</CardTitle>
          <CardDescription>
            Scan this QR code to open the member sign-in page for phone activation. Attendance is recorded through the gym kiosk scanning each member's personal QR code.
          </CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col items-center gap-3">
          <canvas ref={canvasRef} className="h-auto w-full max-w-[280px] rounded-lg bg-white p-2" />
          <p className="break-all text-center text-sm text-muted-foreground">{settings?.attendanceUrl}</p>
        </CardContent>
      </Card>
      {settings && (
        <Card className="print:hidden">
          <CardHeader>
            <CardTitle>Attendance settings</CardTitle>
          </CardHeader>
          <CardContent>
            <form className="grid max-w-xl gap-3" onSubmit={(event) => void onSave(event)}>
              <div className="space-y-2">
                <Label htmlFor="gymName">Gym name</Label>
                <Input id="gymName" value={settings.gymName} onChange={(event) => setSettings({ ...settings, gymName: event.target.value })} />
              </div>
              <div className="space-y-2">
                <Label htmlFor="attendanceUrl">Attendance URL</Label>
                <Input id="attendanceUrl" value={settings.attendanceUrl} onChange={(event) => setSettings({ ...settings, attendanceUrl: event.target.value })} />
              </div>
              <div className="space-y-2">
                <Label htmlFor="maxDevices">Maximum active devices</Label>
                <Input
                  id="maxDevices"
                  type="number"
                  inputMode="numeric"
                  min="1"
                  max="10"
                  value={settings.maxActiveDevices}
                  onChange={(event) => setSettings({ ...settings, maxActiveDevices: Number(event.target.value) })}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="monthlyGoal">Monthly attendance goal</Label>
                <Input
                  id="monthlyGoal"
                  type="number"
                  inputMode="numeric"
                  min="1"
                  max="31"
                  value={settings.monthlyAttendanceGoalDays}
                  onChange={(event) => setSettings({ ...settings, monthlyAttendanceGoalDays: Number(event.target.value) })}
                />
                <p className="text-xs text-muted-foreground">A change applies to the next calendar month. The current month keeps its existing goal.</p>
              </div>
              <label className="flex min-h-11 items-center gap-3 text-sm">
                <input
                  type="checkbox"
                  className="size-5"
                  checked={settings.allowExpiredMembership}
                  onChange={(event) => setSettings({ ...settings, allowExpiredMembership: event.target.checked })}
                />
                Allow expired memberships to check in
              </label>
              <Button type="submit" className="w-full sm:w-auto" disabled={saving}>
                {saving ? 'Saving...' : 'Save settings'}
              </Button>
            </form>
          </CardContent>
        </Card>
      )}
    </div>
  )
}
