import { act, cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { clearCsrfToken } from '@/api/client'
import { KioskAttendancePage } from '@/pages/kiosk/KioskAttendancePage'

const reader = vi.hoisted(() => ({ code: null as string | null, load: vi.fn(), dispose: vi.fn() }))

vi.mock('@/lib/qr-reader', () => ({
  loadQrReader: reader.load,
  createFrameReader: () => ({ read: () => Promise.resolve(reader.code), dispose: reader.dispose }),
}))

type Reply = () => Response | Promise<Response>

const json = (body: unknown, status = 200): Reply => () => new Response(JSON.stringify(body), { status })
const unreachable: Reply = () => Promise.reject(new TypeError('Failed to fetch'))

const memberCode = `AF1-${'A'.repeat(64)}`
const otherMemberCode = `AF1-${'B'.repeat(64)}`
const session = json({ kioskName: 'Main entrance', sessionExpiresAtUtc: '2027-01-27T06:00:00Z' })
const recorded = json({ alreadyCheckedIn: false, memberName: 'Asha Verma', checkInAtUtc: '2026-12-28T01:12:00Z' })

let replies: Record<string, Reply>
let checkIns: string[]
let requests: string[]
let permission: string
let getUserMedia: ReturnType<typeof vi.fn>
let tracks: FakeTrack[]

class FakeTrack extends EventTarget {
  kind = 'video'
  label = 'Back camera'
  readyState = 'live'
  muted = false
  stop = vi.fn(() => {
    this.readyState = 'ended'
  })
  getSettings() {
    return { deviceId: 'back', facingMode: 'environment' }
  }
}

function openStream() {
  const track = new FakeTrack()
  tracks.push(track)
  return Promise.resolve({ getTracks: () => [track], getVideoTracks: () => [track] })
}

const cameraError = (name: string) => () => Promise.reject(new DOMException('', name))

function setCamera(value: unknown) {
  Object.defineProperty(navigator, 'mediaDevices', { configurable: true, value })
}

/** Lets pending promises finish and moves the clock forward in small steps, so React renders in between. */
async function pass(ms = 0) {
  for (let left = ms; left >= 0; left -= 100) await act(() => vi.advanceTimersByTimeAsync(Math.min(left, 100)))
}

async function show(code: string | null) {
  reader.code = code
  await pass(200)
}

async function openKiosk() {
  const view = render(<KioskAttendancePage />)
  await pass()
  return view
}

beforeEach(() => {
  vi.useFakeTimers()
  clearCsrfToken()
  localStorage.clear()
  reader.code = null
  reader.load.mockReset().mockResolvedValue(undefined)
  reader.dispose.mockReset()
  checkIns = []
  requests = []
  tracks = []
  permission = 'granted'
  replies = { '/session': session, '/csrf': json({ token: 'token' }), '/check-in': recorded, '/activate': session }
  vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
    requests.push(url)
    const path = url.replace('/api/v1/kiosk', '')
    if (path === '/check-in') checkIns.push(JSON.parse(String(init.body)).qrCode)
    return Promise.resolve(replies[path]())
  })
  getUserMedia = vi.fn(openStream)
  setCamera({
    getUserMedia,
    enumerateDevices: () =>
      Promise.resolve([
        { kind: 'videoinput', deviceId: 'back', label: 'Back camera' },
        { kind: 'videoinput', deviceId: 'front', label: 'Front camera' },
      ]),
  })
  Object.defineProperty(navigator, 'permissions', {
    configurable: true,
    value: { query: () => Promise.resolve({ state: permission }) },
  })
  vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined)
})

afterEach(() => {
  cleanup()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

test('explains the camera and prefers the rear one when it is started', async () => {
  permission = 'prompt'
  await openKiosk()
  expect(screen.getByRole('heading', { name: 'Scan your member QR code.' })).toBeTruthy()
  expect(screen.getByText(/No pictures or video are saved/)).toBeTruthy()
  expect(getUserMedia).not.toHaveBeenCalled()

  fireEvent.click(screen.getByRole('button', { name: 'Start camera' }))
  await pass()
  expect(screen.getByText('Camera on')).toBeTruthy()
  expect(getUserMedia.mock.calls[0][0]).toMatchObject({ audio: false, video: { facingMode: { ideal: 'environment' } } })
})

test('records a scan once and returns to scanning by itself', async () => {
  await openKiosk()
  await show(memberCode)
  expect(screen.getByText(/WELCOME, ASHA VERMA!/)).toBeTruthy()
  expect(screen.getByText("You're Checked In!")).toBeTruthy()
  expect(screen.getByText(/HAVE AN AMAZING WORKOUT!/)).toBeTruthy()

  // The phone is still in front of the camera when scanning continues.
  await pass(10_000)
  expect(screen.queryByText(/WELCOME, ASHA VERMA!/)).toBeNull()
  expect(screen.getByText(/Last check-in: Asha Verma/)).toBeTruthy()
  expect(checkIns).toEqual([memberCode])

  await show(otherMemberCode)
  expect(checkIns).toEqual([memberCode, otherMemberCode])
})

test('sends nothing else while a check-in is being processed', async () => {
  let finish: (response: Response) => void = () => undefined
  replies['/check-in'] = () => new Promise((resolve) => (finish = resolve))
  await openKiosk()
  await show(memberCode)
  expect(screen.getByText('Checking you in...')).toBeTruthy()
  await show(otherMemberCode)
  await pass(2_000)
  expect(checkIns).toEqual([memberCode])
  expect(screen.queryByText(/Welcome/)).toBeNull()

  finish(await recorded())
  await pass()
  expect(screen.getByText(/WELCOME, ASHA VERMA!/)).toBeTruthy()
})

test('shows the existing check-in for a member who already checked in', async () => {
  replies['/check-in'] = json({ alreadyCheckedIn: true, memberName: 'Asha Verma', checkInAtUtc: '2026-12-28T01:12:00Z' })
  await openKiosk()
  await show(memberCode)
  expect(screen.getByText(/WELCOME BACK, ASHA VERMA!/)).toBeTruthy()
  expect(screen.getByText("You're already checked in today.")).toBeTruthy()
  expect(screen.getByText(/make every rep count/)).toBeTruthy()
  expect(screen.getByText(/Checked in at 6:42/)).toBeTruthy()
  expect(screen.queryByText("You're Checked In!")).toBeNull()
})

test('rejects a QR code that is not a member QR without sending it', async () => {
  await openKiosk()
  await show('https://example.com')
  expect(screen.getByText("We couldn't recognise your QR. Please show your personal member QR.")).toBeTruthy()
  expect(checkIns).toEqual([])
})

test.each([
  ['InvalidQr', "We couldn't recognise your QR. Please show your personal member QR."],
  ['RevokedQr', 'This QR is no longer active. Please generate a new QR from your member profile.'],
  ['MemberUnavailable', 'Please speak to the gym team at the desk.'],
])('explains a scan refused as %s', async (code, message) => {
  replies['/check-in'] = json({ title: 'Internal title', code }, 422)
  await openKiosk()
  await show(memberCode)
  expect(screen.getByText(message)).toBeTruthy()
  expect(screen.queryByText('Internal title')).toBeNull()
  expect(screen.queryByRole('button', { name: 'Try again' })).toBeNull()
})

test.each<[string, Reply, string]>([
  ['the network fails', unreachable, 'Connection issue. Please try again shortly.'],
  ['the server fails', json({ title: 'SqlException' }, 500), 'Connection issue. Please try again shortly.'],
  ['the response is not a confirmation', json({}), 'Connection issue. Please try again shortly.'],
])('never shows success when %s, and can retry', async (_name, reply, message) => {
  replies['/check-in'] = reply
  await openKiosk()
  await show(memberCode)
  expect(screen.getByText(message)).toBeTruthy()
  expect(screen.queryByText(/Welcome|successfully|SqlException/)).toBeNull()

  replies['/check-in'] = recorded
  reader.code = null
  fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
  await pass()
  expect(screen.getByText(/WELCOME, ASHA VERMA!/)).toBeTruthy()
  expect(checkIns).toEqual([memberCode, memberCode])
})

test('gives up on a server that does not answer', async () => {
  const controller = new AbortController()
  vi.spyOn(AbortSignal, 'timeout').mockReturnValue(controller.signal)
  replies['/check-in'] = () =>
    new Promise((_, reject) => controller.signal.addEventListener('abort', () => reject(controller.signal.reason)))
  await openKiosk()
  await show(memberCode)
  controller.abort(new DOMException('', 'TimeoutError'))
  await pass()
  expect(screen.getByText('Connection issue. Please try again shortly.')).toBeTruthy()
  expect(screen.getByText('No connection')).toBeTruthy()
})

test.each([
  ['NotAllowedError', 'Camera unavailable. Please check camera permissions.'],
  ['NotFoundError', 'Camera unavailable. Please check camera permissions.'],
  ['NotReadableError', 'Camera unavailable. Please check camera permissions.'],
])('explains %s and restarts the camera on request', async (name, message) => {
  getUserMedia.mockImplementation(cameraError(name))
  await openKiosk()
  expect(screen.getByText(message)).toBeTruthy()
  expect(screen.getByText('Camera off')).toBeTruthy()

  getUserMedia.mockImplementation(openStream)
  fireEvent.click(screen.getByRole('button', { name: 'Restart camera' }))
  await pass()
  expect(screen.getByText('Camera on')).toBeTruthy()
})

test('explains that the camera needs a secure address', async () => {
  setCamera(undefined)
  await openKiosk()
  expect(screen.getByText(/starting with https:\/\//)).toBeTruthy()
})

test('releases the camera when the scanner cannot be loaded', async () => {
  reader.load.mockRejectedValue(new TypeError('Failed to fetch'))
  await openKiosk()
  expect(screen.getByText('Camera unavailable')).toBeTruthy()
  expect(tracks[0].stop).toHaveBeenCalled()
})

test('reports a camera that stops while scanning', async () => {
  await openKiosk()
  act(() => void tracks[0].dispatchEvent(new Event('ended')))
  expect(screen.getByText('Camera unavailable')).toBeTruthy()
})

test('stops the old camera when another one is chosen and remembers the choice', async () => {
  await openKiosk()
  fireEvent.change(screen.getByRole('combobox', { name: 'Camera' }), { target: { value: 'front' } })
  await pass()
  expect(tracks[0].stop).toHaveBeenCalled()
  expect(getUserMedia.mock.lastCall?.[0]).toMatchObject({ video: { deviceId: { exact: 'front' } } })
  expect({ ...localStorage }).toEqual({ 'arya-kiosk-camera': 'front' })
})

test('stops the camera when the page is closed', async () => {
  const { unmount } = await openKiosk()
  expect(tracks[0].stop).not.toHaveBeenCalled()
  unmount()
  expect(tracks[0].stop).toHaveBeenCalled()
  expect(reader.dispose).toHaveBeenCalled()
})

test('stops a camera that only opens after the page was closed', async () => {
  let open: () => void = () => undefined
  getUserMedia.mockImplementation(() => new Promise((resolve) => (open = () => resolve(openStream()))))
  const { unmount } = await openKiosk()
  unmount()
  open()
  await pass()
  expect(tracks[0].stop).toHaveBeenCalled()
})

test('asks for an activation code and opens the scanner', async () => {
  replies['/session'] = json({}, 401)
  await openKiosk()
  const input = screen.getByLabelText('Activation code') as HTMLInputElement
  fireEvent.change(input, { target: { value: 'abcd2345wxyz' } })
  expect(input.value).toBe('ABCD-2345-WXYZ')

  replies['/activate'] = json({ title: 'Internal title' }, 401)
  fireEvent.click(screen.getByRole('button', { name: 'Activate tablet' }))
  await pass()
  expect(screen.getByText(/incorrect, already used or expired/)).toBeTruthy()

  replies['/activate'] = session
  fireEvent.click(screen.getByRole('button', { name: 'Activate tablet' }))
  await pass()
  expect(screen.getByText('Main entrance')).toBeTruthy()
  expect(requests.some((url) => url.includes('ABCD'))).toBe(false)
  expect(localStorage).toHaveLength(0)
})

test('stops scanning when the kiosk was revoked', async () => {
  replies['/check-in'] = json({}, 401)
  await openKiosk()
  await show(memberCode)
  expect(screen.getByText('Activate this tablet')).toBeTruthy()
  expect(tracks[0].stop).toHaveBeenCalled()
  cleanup()

  // The regular connection check notices it even when nobody scans.
  reader.code = null
  await openKiosk()
  expect(screen.getByText('Main entrance')).toBeTruthy()
  replies['/session'] = json({}, 401)
  await pass(60_000)
  expect(screen.getByText('Activate this tablet')).toBeTruthy()
})

test('waits for the server when it cannot be reached at startup', async () => {
  replies['/session'] = unreachable
  await openKiosk()
  expect(screen.getByText('Unable to connect')).toBeTruthy()
  replies['/session'] = session
  await pass(10_000)
  expect(screen.getByText('Main entrance')).toBeTruthy()
})

test('writes no QR code to the console, addresses or browser storage', async () => {
  const log = (['log', 'info', 'warn', 'error', 'debug'] as const).map((level) => vi.spyOn(console, level))
  await openKiosk()
  await show(memberCode)
  expect(log.flatMap((spy) => spy.mock.calls)).toEqual([])
  expect(requests.join()).not.toContain('AF1-')
  expect(window.location.href).not.toContain('AF1-')
  expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain('AF1-')
})
