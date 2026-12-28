import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import { Camera, Check, Clock, Maximize, RefreshCw, TriangleAlert, Wifi, WifiOff } from 'lucide-react'
import { ApiError } from '@/api/client'
import { parseUtcTimestamp } from '@/api/engagement'
import { checkInAtKiosk, getKioskSession, type KioskCheckIn } from '@/api/kiosk'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { Button } from '@/components/ui/button'
import { useQrCamera, type CameraFailure } from '@/lib/use-qr-camera'

type ScanResult =
  | { tone: 'success'; memberName: string }
  | { tone: 'already'; memberName: string; checkInAtUtc: string }
  | { tone: 'problem'; title: string; message: string; retryCode?: string }

type ScannerView = { kind: 'scanning' } | { kind: 'processing' } | { kind: 'result'; result: ScanResult }

const memberQrPrefix = 'AF1-'
const sameCodeQuietMs = 3_000
const resultMs = { success: 4_000, already: 4_000, problem: 7_000 }

const cameraMessages: Record<CameraFailure, { title: string; message: string }> = {
  permission: {
    title: 'Camera unavailable',
    message: 'Camera unavailable. Please check camera permissions.',
  },
  unavailable: {
    title: 'Camera unavailable',
    message: 'Camera unavailable. Please check camera permissions.',
  },
  insecure: {
    title: 'Camera unavailable',
    message: 'The camera only works on the secure address of this site, starting with https://.',
  },
  reader: {
    title: 'Camera unavailable',
    message: 'Check the internet connection, then restart the camera.',
  },
}

const invalidQr: ScanResult = {
  tone: 'problem',
  title: 'Invalid QR',
  message: "We couldn't recognise your QR. Please show your personal member QR.",
}

export function KioskScanner({ kioskName, onSignedOut }: { kioskName: string; onSignedOut: () => void }) {
  const [view, setView] = useState<ScannerView>({ kind: 'scanning' })
  const [lastCheckIn, setLastCheckIn] = useState<KioskCheckIn | null>(null)
  const [connected, setConnected] = useConnection(onSignedOut)
  const busyRef = useRef(false)
  // Held in memory only, so a phone left in front of the camera is not sent again and again.
  const lastCodeRef = useRef<{ code: string; seenAt: number } | null>(null)

  async function submit(code: string) {
    busyRef.current = true
    setView({ kind: 'processing' })
    let result: ScanResult
    try {
      const checkIn = await checkInAtKiosk(code)
      setConnected(true)
      if (!checkIn.alreadyCheckedIn) setLastCheckIn(checkIn)
      result = describeCheckIn(checkIn)
    } catch (cause) {
      if (cause instanceof ApiError && cause.status === 401) {
        onSignedOut()
        return
      }
      setConnected(cause instanceof ApiError)
      result = describeProblem(cause, code)
    }
    // A scan that was not completed may be tried again straight away.
    if (result.tone === 'problem' && result.retryCode) lastCodeRef.current = null
    setView({ kind: 'result', result })
  }

  function onCode(code: string) {
    if (busyRef.current) return
    const now = Date.now()
    const last = lastCodeRef.current
    lastCodeRef.current = { code, seenAt: now }
    if (last?.code === code && now - last.seenAt < sameCodeQuietMs) return
    if (!code.startsWith(memberQrPrefix)) {
      busyRef.current = true
      setView({ kind: 'result', result: invalidQr })
      return
    }
    void submit(code)
  }

  const resume = useCallback(() => {
    if (lastCodeRef.current) lastCodeRef.current.seenAt = Date.now()
    busyRef.current = false
    setView({ kind: 'scanning' })
  }, [])

  useEffect(() => {
    if (view.kind !== 'result') return
    const timer = window.setTimeout(resume, resultMs[view.result.tone])
    return () => window.clearTimeout(timer)
  }, [view, resume])

  useEffect(() => {
    if (!lastCheckIn) return
    const timer = window.setTimeout(() => setLastCheckIn(null), 60_000)
    return () => window.clearTimeout(timer)
  }, [lastCheckIn])

  const camera = useQrCamera(view.kind === 'scanning', onCode)
  useScreenAwake()

  const cameraRunning = camera.status === 'running'

  return (
    <div className="flex h-svh flex-col overflow-hidden overscroll-none bg-background select-none">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-primary/30 bg-sidebar px-4 py-3 md:px-6">
        <div className="flex min-w-0 items-center gap-4">
          <BrandLogo className="h-12 w-auto rounded-lg md:h-14" />
          <div className="min-w-0">
            <h1 className="text-lg font-semibold md:text-xl">ARYA FITNESS</h1>
            <p className="truncate text-sm text-muted-foreground">{kioskName}</p>
          </div>
        </div>
        <div className="flex items-center gap-2 text-sm md:gap-3">
          <StatusPill ok={cameraRunning} icon={<Camera className="size-4" />}>
            {cameraRunning ? 'Camera on' : camera.status === 'starting' ? 'Camera starting' : 'Camera off'}
          </StatusPill>
          <StatusPill ok={connected} icon={connected ? <Wifi className="size-4" /> : <WifiOff className="size-4" />}>
            {connected ? 'Connected' : 'No connection'}
          </StatusPill>
          {document.fullscreenEnabled && (
            <Button type="button" variant="outline" size="icon" aria-label="Full screen" onClick={() => void toggleFullScreen()}>
              <Maximize className="size-5" />
            </Button>
          )}
        </div>
      </header>

      <main className="relative flex min-h-0 flex-1 flex-col items-center gap-4 px-4 py-4 md:px-6">
        <h2 className="text-center text-2xl font-semibold text-balance md:text-4xl">Scan your member QR code.</h2>
        {!connected && (
          <p className="rounded-xl border border-destructive/50 bg-destructive/10 px-4 py-2 text-center text-base text-destructive" role="alert">
            No internet connection. Attendance cannot be recorded until it returns.
          </p>
        )}
        <div className="relative min-h-0 w-full max-w-4xl flex-1 overflow-hidden rounded-3xl border border-border bg-black">
          <video
            ref={camera.videoRef}
            className={`size-full object-cover ${camera.mirrored ? '-scale-x-100' : ''} ${cameraRunning ? '' : 'invisible'}`}
            aria-label="Camera preview"
            autoPlay
            muted
            playsInline
          />
          {cameraRunning && <ScanFrame />}
          {!cameraRunning && (
            <div className="absolute inset-0 flex flex-col items-center justify-center gap-5 overflow-y-auto p-6 text-center">
              {camera.status === 'idle' && (
                <>
                  <p className="max-w-md text-lg text-muted-foreground">
                    The camera is used only to read member QR codes. No pictures or video are saved.
                  </p>
                  <Button type="button" className="h-16 px-10 text-xl" onClick={() => void camera.start()}>
                    <Camera className="size-6" /> Start camera
                  </Button>
                </>
              )}
              {camera.status === 'starting' && (
                <p className="text-xl text-muted-foreground" role="status">
                  Starting the camera...
                </p>
              )}
              {camera.failure && (
                <div className="max-w-lg space-y-4" role="alert">
                  <TriangleAlert className="mx-auto size-12 text-primary" />
                  <p className="text-2xl font-semibold">{cameraMessages[camera.failure].title}</p>
                  <p className="text-lg text-muted-foreground">{cameraMessages[camera.failure].message}</p>
                  <Button type="button" className="h-14 px-8 text-lg" onClick={() => void camera.start()}>
                    <RefreshCw className="size-5" /> Restart camera
                  </Button>
                </div>
              )}
            </div>
          )}
        </div>
      </main>

      <footer className="flex min-h-20 flex-wrap items-center justify-between gap-3 border-t border-border bg-sidebar px-4 py-3 md:px-6">
        <p className="line-clamp-2 min-w-0 flex-1 text-base">
          {lastCheckIn ? (
            <span className="text-primary">
              Last check-in: {lastCheckIn.memberName} at {formatTime(lastCheckIn.checkInAtUtc)}
            </span>
          ) : (
            <span className="text-muted-foreground">Open your member portal and choose “Show my QR”.</span>
          )}
        </p>
        {cameraRunning && (
          <div className="flex items-center gap-2">
            {camera.cameras.length > 1 && (
              <select
                className="native-select max-w-48"
                aria-label="Camera"
                value={camera.cameraId}
                onChange={(event) => camera.selectCamera(event.target.value)}
              >
                {camera.cameras.map((option) => (
                  <option key={option.id} value={option.id}>
                    {option.label}
                  </option>
                ))}
              </select>
            )}
            <Button type="button" variant="outline" onClick={() => void camera.start()}>
              <RefreshCw className="size-4" /> Restart camera
            </Button>
          </div>
        )}
      </footer>

      {view.kind === 'processing' && (
        <Overlay className="bg-background/95 text-foreground">
          <div className="size-16 animate-spin rounded-full border-4 border-primary border-t-transparent" />
          <p className="text-3xl font-semibold">Checking you in...</p>
        </Overlay>
      )}
      {view.kind === 'result' && (
        <ResultOverlay result={view.result} onRetry={(code) => void submit(code)} />
      )}
    </div>
  )
}

function ResultOverlay({
  result,
  onRetry,
}: {
  result: ScanResult
  onRetry: (code: string) => void
}) {
  if (result.tone === 'success') {
    const name = result.memberName.toUpperCase()
    return (
      <WelcomeOverlay>
        <SuccessIcon />
        <p className="max-w-5xl text-4xl leading-tight font-black tracking-tight text-primary text-balance wrap-anywhere sm:text-5xl md:text-7xl">
          WELCOME, {name}!
        </p>
        <p className="max-w-4xl text-3xl font-bold text-foreground text-balance md:text-5xl">You&apos;re Checked In!</p>
        <p className="max-w-3xl text-xl leading-relaxed text-muted-foreground md:text-3xl">
          Your fitness journey continues. Make today count!
        </p>
        <p className="max-w-3xl text-2xl font-bold tracking-wide text-primary md:text-4xl">HAVE AN AMAZING WORKOUT! 💪</p>
      </WelcomeOverlay>
    )
  }

  if (result.tone === 'already') {
    const name = result.memberName.toUpperCase()
    return (
      <WelcomeOverlay>
        <div className="flex size-28 animate-in items-center justify-center rounded-full border-4 border-primary/40 bg-primary/10 text-primary duration-500 zoom-in-95 md:size-32">
          <Clock className="size-16 md:size-20" strokeWidth={2.5} aria-hidden />
        </div>
        <p className="max-w-5xl text-4xl leading-tight font-black tracking-tight text-primary text-balance wrap-anywhere sm:text-5xl md:text-6xl">
          WELCOME BACK, {name}!
        </p>
        <p className="max-w-3xl text-3xl font-semibold text-foreground md:text-4xl">You&apos;re already checked in today.</p>
        <p className="max-w-3xl text-xl leading-relaxed text-muted-foreground md:text-2xl">
          Have a great workout and make every rep count!
        </p>
        <p className="text-lg text-primary/90 md:text-xl">Checked in at {formatTime(result.checkInAtUtc)}</p>
      </WelcomeOverlay>
    )
  }

  return (
    <Overlay className="bg-background/95 text-foreground">
      <div className="flex size-24 items-center justify-center rounded-full bg-destructive/15 text-destructive">
        <TriangleAlert className="size-14" strokeWidth={2.5} aria-hidden />
      </div>
      <p className="max-w-4xl text-3xl font-bold text-balance md:text-5xl">{result.title}</p>
      <p className="max-w-3xl text-xl text-muted-foreground md:text-2xl">{result.message}</p>
      {result.retryCode && (
        <Button type="button" className="mt-2 h-14 px-8 text-lg" onClick={() => onRetry(result.retryCode!)}>
          Try again
        </Button>
      )}
    </Overlay>
  )
}

function WelcomeOverlay({ children }: { children: ReactNode }) {
  return (
    <Overlay className="bg-gradient-to-b from-background via-background to-sidebar text-foreground">
      <div className="pointer-events-none absolute inset-0 bg-[radial-gradient(circle_at_top,rgba(245,196,0,0.16),transparent_55%)]" aria-hidden />
      <div className="relative flex max-w-5xl animate-in flex-col items-center gap-4 duration-500 fade-in slide-in-from-bottom-4 md:gap-6">
        {children}
      </div>
    </Overlay>
  )
}

function SuccessIcon() {
  return (
    <div className="relative flex size-32 items-center justify-center md:size-40" aria-hidden>
      <span className="absolute inset-0 animate-ping rounded-full bg-primary/20" />
      <span className="absolute inset-3 rounded-full bg-primary/10" />
      <div className="relative flex size-full items-center justify-center rounded-full border-4 border-primary bg-primary text-primary-foreground shadow-[0_0_48px_rgba(245,196,0,0.35)]">
        <Check className="size-20 animate-in duration-700 zoom-in-50 md:size-24" strokeWidth={3} />
      </div>
    </div>
  )
}

function Overlay({ className, children }: { className: string; children: ReactNode }) {
  return (
    <div
      className={`fixed inset-0 z-50 flex flex-col items-center justify-center gap-6 overflow-y-auto p-6 text-center ${className}`}
      role="status"
      aria-live="assertive"
    >
      {children}
    </div>
  )
}

function ScanFrame() {
  const corner = 'absolute size-14 border-primary'
  return (
    <div className="pointer-events-none absolute inset-0 flex items-center justify-center [container-type:size]" aria-hidden>
      <div className="relative size-[75cqmin]">
        <span className={`${corner} top-0 left-0 rounded-tl-3xl border-t-6 border-l-6`} />
        <span className={`${corner} top-0 right-0 rounded-tr-3xl border-t-6 border-r-6`} />
        <span className={`${corner} bottom-0 left-0 rounded-bl-3xl border-b-6 border-l-6`} />
        <span className={`${corner} right-0 bottom-0 rounded-br-3xl border-r-6 border-b-6`} />
      </div>
    </div>
  )
}

function StatusPill({ ok, icon, children }: { ok: boolean; icon: ReactNode; children: ReactNode }) {
  return (
    <span
      className={`flex min-h-10 items-center gap-2 rounded-full border px-3 ${ok ? 'border-success/50 text-success' : 'border-destructive/50 text-destructive'}`}
      role="status"
    >
      {icon}
      {children}
    </span>
  )
}

/** Regularly confirms that the server is reachable and that this kiosk has not been revoked. */
function useConnection(onSignedOut: () => void) {
  const [connected, setConnected] = useState(true)

  useEffect(() => {
    let active = true
    const check = () => {
      getKioskSession().then(
        () => active && setConnected(true),
        (cause: unknown) => {
          if (!active) return
          if (cause instanceof ApiError && cause.status === 401) onSignedOut()
          else setConnected(false)
        },
      )
    }
    const goOffline = () => setConnected(false)
    const timer = window.setInterval(check, connected ? 60_000 : 10_000)
    window.addEventListener('online', check)
    window.addEventListener('offline', goOffline)
    return () => {
      active = false
      window.clearInterval(timer)
      window.removeEventListener('online', check)
      window.removeEventListener('offline', goOffline)
    }
  }, [connected, onSignedOut])

  return [connected, setConnected] as const
}

/** Asks the browser to keep the screen on. Where this is not supported, the tablet's own setting is used. */
function useScreenAwake() {
  useEffect(() => {
    let active = true
    let lock: WakeLockSentinel | undefined
    const request = () => {
      if (document.visibilityState !== 'visible') return
      navigator.wakeLock
        ?.request('screen')
        .then((next) => {
          if (active) lock = next
          else void next.release()
        })
        .catch(() => undefined)
    }
    request()
    // The browser releases the lock whenever the page is hidden.
    document.addEventListener('visibilitychange', request)
    return () => {
      active = false
      document.removeEventListener('visibilitychange', request)
      void lock?.release()
    }
  }, [])
}

async function toggleFullScreen() {
  try {
    if (document.fullscreenElement) await document.exitFullscreen()
    else await document.documentElement.requestFullscreen()
  } catch {
    // The kiosk works the same without full screen.
  }
}

function describeCheckIn(checkIn: KioskCheckIn): ScanResult {
  if (checkIn.alreadyCheckedIn) {
    return { tone: 'already', memberName: checkIn.memberName, checkInAtUtc: checkIn.checkInAtUtc }
  }
  return { tone: 'success', memberName: checkIn.memberName }
}

function describeProblem(cause: unknown, retryCode: string): ScanResult {
  if (!(cause instanceof ApiError)) {
    return {
      tone: 'problem',
      title: 'Connection issue',
      message: 'Connection issue. Please try again shortly.',
      retryCode,
    }
  }
  if (cause.status === 422) {
    const code = (cause.details as { code?: string } | undefined)?.code
    if (code === 'RevokedQr') {
      return {
        tone: 'problem',
        title: 'QR not active',
        message: 'This QR is no longer active. Please generate a new QR from your member profile.',
      }
    }
    if (code === 'MemberUnavailable') {
      return { tone: 'problem', title: 'Unable to check in', message: 'Please speak to the gym team at the desk.' }
    }
    return invalidQr
  }
  return {
    tone: 'problem',
    title: 'Unable to check in',
    message:
      cause.status === 429
        ? 'The kiosk is busy. Please wait a moment and try again.'
        : 'Connection issue. Please try again shortly.',
    retryCode,
  }
}

function formatTime(value: string) {
  return parseUtcTimestamp(value).toLocaleTimeString('en-IN', { hour: 'numeric', minute: '2-digit', timeZone: 'Asia/Kolkata' })
}
