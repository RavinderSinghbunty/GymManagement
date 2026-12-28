import { useCallback, useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import QRCode from 'qrcode'
import { formatGymTime } from '@/api/engagement'
import { generateMemberQr, getMemberQr, regenerateMemberQr, type MemberQr } from '@/api/memberQr'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { BottomSheet } from '@/components/ui/bottom-sheet'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ErrorState, LoadingState } from '@/components/ui/feedback'
import { describeFailure, type ApiFailure } from '@/lib/api-failure'

export function MemberQrPage() {
  const [qr, setQr] = useState<MemberQr | null>(null)
  const [failure, setFailure] = useState<ApiFailure | null>(null)
  const [confirming, setConfirming] = useState(false)
  const [working, setWorking] = useState(false)

  const run = useCallback(async (request: () => Promise<MemberQr>) => {
    setWorking(true)
    setFailure(null)
    try {
      setQr(await request())
    } catch (cause) {
      setFailure(describeFailure(cause))
    } finally {
      setWorking(false)
      setConfirming(false)
    }
  }, [])

  useEffect(() => {
    void run(getMemberQr)
  }, [run])

  if (!qr) {
    if (!failure) return <LoadingState message="Loading your QR code..." />
    return (
      <div className="space-y-3">
        <ErrorState message={failure.message} />
        {failure.kind === 'signedOut' ? (
          <SignInLink />
        ) : (
          <Button type="button" onClick={() => void run(getMemberQr)}>
            Try again
          </Button>
        )}
      </div>
    )
  }

  return (
    <div className="mx-auto max-w-md space-y-4">
      {qr.status === 'Ready' && qr.qrContent && (
        <Card>
          <CardHeader className="justify-items-center text-center">
            <BrandLogo className="h-12 w-auto rounded-md" />
            <CardTitle className="text-xl wrap-anywhere">{qr.memberName}</CardTitle>
            <CardDescription>{qr.memberCode}</CardDescription>
          </CardHeader>
          <CardContent className="space-y-4 text-center">
            <QrImage content={qr.qrContent} />
            <p className="text-lg font-semibold">Show this QR code at the gym entrance.</p>
            <p className="text-sm text-muted-foreground">
              Keep it private. Anyone who has a picture of it can check in as you. If the scanner cannot read it, turn up your screen brightness.
            </p>
            {qr.createdAtUtc && <p className="text-xs text-muted-foreground">Created {formatGymTime(qr.createdAtUtc)}</p>}
          </CardContent>
        </Card>
      )}
      {qr.status === 'None' && (
        <Card>
          <CardHeader>
            <CardTitle>Create your entry QR</CardTitle>
            <CardDescription>You do not have a QR code yet. Create one to check in at the tablet by the gym entrance.</CardDescription>
          </CardHeader>
          <CardContent>
            <Button type="button" size="lg" className="w-full" disabled={working} onClick={() => void run(generateMemberQr)}>
              {working ? 'Creating...' : 'Create my QR'}
            </Button>
          </CardContent>
        </Card>
      )}
      {qr.status === 'OnAnotherPhone' && (
        <Card>
          <CardHeader>
            <CardTitle>Your QR is on another phone</CardTitle>
            <CardDescription>
              For your security, a QR code can only be shown on the phone or browser that created it. You can create a new one here instead.
            </CardDescription>
          </CardHeader>
        </Card>
      )}
      {failure && <ErrorState message={failure.message} />}
      {failure?.kind === 'signedOut' && <SignInLink />}
      {qr.status !== 'None' && !confirming && (
        <Button type="button" variant="outline" className="w-full" onClick={() => setConfirming(true)}>
          Create a new QR
        </Button>
      )}
      <BottomSheet title="Create a new QR?" open={confirming} onClose={() => setConfirming(false)}>
        <p className="text-sm text-muted-foreground">
          Your current QR code will stop working immediately, including on any other phone and in any screenshot.
        </p>
        <div className="mt-4 grid gap-2">
          <Button type="button" size="lg" disabled={working} onClick={() => void run(regenerateMemberQr)}>
            {working ? 'Creating...' : 'Create new QR'}
          </Button>
          <Button type="button" variant="outline" disabled={working} onClick={() => setConfirming(false)}>
            Keep current QR
          </Button>
        </div>
      </BottomSheet>
    </div>
  )
}

function QrImage({ content }: { content: string }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    if (!canvasRef.current) return
    let active = true
    QRCode.toCanvas(canvasRef.current, content, {
      width: 720,
      margin: 4,
      errorCorrectionLevel: 'M',
      color: { dark: '#000000', light: '#ffffff' },
    }).then(
      () => active && setFailed(false),
      () => active && setFailed(true),
    )
    return () => {
      active = false
    }
  }, [content])

  return (
    <>
      {failed && <ErrorState message="The QR code could not be drawn. Please reload this page." />}
      <canvas
        ref={canvasRef}
        role="img"
        aria-label="Your member QR code"
        className="mx-auto aspect-square h-auto! w-full! max-w-88 rounded-2xl bg-white"
      />
    </>
  )
}

function SignInLink() {
  return (
    <Button asChild variant="outline">
      <Link to="/member/attendance">Sign in</Link>
    </Button>
  )
}
