import { useCallback, useEffect, useState } from 'react'
import { ApiError, clearCsrfToken } from '@/api/client'
import { getKioskSession, type KioskSession } from '@/api/kiosk'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { KioskActivation } from '@/components/kiosk/KioskActivation'
import { KioskScanner } from '@/components/kiosk/KioskScanner'
import { Button } from '@/components/ui/button'

type KioskView = 'checking' | 'activation' | 'unreachable' | 'ready'

export function KioskAttendancePage() {
  const [view, setView] = useState<KioskView>('checking')
  const [session, setSession] = useState<KioskSession | null>(null)

  const open = useCallback((current: KioskSession) => {
    // The request token belongs to the identity that asked for it, which has just changed.
    clearCsrfToken()
    setSession(current)
    setView('ready')
  }, [])

  const requireActivation = useCallback(() => {
    clearCsrfToken()
    setSession(null)
    setView('activation')
  }, [])

  const check = useCallback(() => {
    getKioskSession().then(open, (cause: unknown) => {
      if (cause instanceof ApiError && cause.status === 401) requireActivation()
      else setView('unreachable')
    })
  }, [open, requireActivation])

  useEffect(check, [check])
  useStayOnPage()

  useEffect(() => {
    if (view !== 'unreachable') return
    const timer = window.setInterval(check, 10_000)
    return () => window.clearInterval(timer)
  }, [view, check])

  if (view === 'ready' && session) return <KioskScanner kioskName={session.kioskName} onSignedOut={requireActivation} />

  return (
    <main className="flex min-h-svh flex-col items-center justify-center gap-8 overscroll-none bg-background px-6 py-8 text-center">
      <BrandLogo className="h-20 w-auto rounded-xl" />
      <h1 className="sr-only">ARYA FITNESS attendance kiosk</h1>
      {view === 'checking' && (
        <p className="text-xl text-muted-foreground" role="status">
          Starting the attendance kiosk...
        </p>
      )}
      {view === 'activation' && <KioskActivation onActivated={open} />}
      {view === 'unreachable' && (
        <div className="max-w-lg space-y-5" role="alert">
          <h2 className="text-3xl font-semibold">Unable to connect</h2>
          <p className="text-lg text-muted-foreground">
            Check this tablet's internet connection. The kiosk keeps trying to connect by itself.
          </p>
          <Button type="button" className="h-14 px-8 text-lg" onClick={check}>
            Try again
          </Button>
        </div>
      )}
    </main>
  )
}

/** Keeps the Back button or gesture from leaving the kiosk. A reload or a typed address still works. */
function useStayOnPage() {
  useEffect(() => {
    const stay = () => window.history.pushState(window.history.state, '', window.location.href)
    stay()
    window.addEventListener('popstate', stay)
    return () => window.removeEventListener('popstate', stay)
  }, [])
}
