import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { clearCsrfToken } from '@/api/client'
import { MemberAttendanceHistoryPage } from '@/pages/member/MemberAttendanceHistoryPage'
import { MemberDashboardPage } from '@/pages/member/MemberDashboardPage'
import { MemberQrPage } from '@/pages/member/MemberQrPage'

const draw = vi.hoisted(() => vi.fn())
vi.mock('qrcode', () => ({ default: { toCanvas: draw } }))

const member = { memberName: 'Asha Verma', memberCode: 'GYM-2026-0001' }
const ready = (qrContent: string) => ({ ...member, status: 'Ready', qrContent, createdAtUtc: '2026-12-28T01:12:00Z' })

let replies: Record<string, () => Response | Promise<Response>>
let requests: string[]

const json = (body: unknown, status = 200) => () => new Response(JSON.stringify(body), { status })
const drawn = () => draw.mock.lastCall?.[1]

function openPage() {
  return render(
    <MemoryRouter>
      <MemberQrPage />
    </MemoryRouter>,
  )
}

beforeEach(() => {
  clearCsrfToken()
  draw.mockReset().mockResolvedValue(undefined)
  requests = []
  replies = {
    'GET /qr': json(ready('AF1-FIRST')),
    'GET /csrf': json({ token: 'token' }),
    'POST /qr': json(ready('AF1-CREATED')),
    'POST /qr/regenerate': json(ready('AF1-SECOND')),
  }
  vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
    const key = `${init.method} ${url.replace('/api/v1/member-portal', '')}`
    requests.push(key)
    return Promise.resolve(replies[key]())
  })
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

test('shows the QR code with the member name and code', async () => {
  const { container } = openPage()
  expect(await screen.findByRole('img', { name: 'Your member QR code' })).toBeTruthy()
  expect(screen.getByText('Asha Verma')).toBeTruthy()
  expect(screen.getByText('GYM-2026-0001')).toBeTruthy()
  expect(screen.getByText('Show this QR code at the gym entrance.')).toBeTruthy()
  expect(drawn()).toBe('AF1-FIRST')
  // The credential is only drawn. It is not readable text on the page.
  expect(container.innerHTML).not.toContain('AF1-')
})

test('creates the first QR code', async () => {
  replies['GET /qr'] = json({ ...member, status: 'None' })
  openPage()
  fireEvent.click(await screen.findByRole('button', { name: 'Create my QR' }))
  await screen.findByRole('img', { name: 'Your member QR code' })
  expect(drawn()).toBe('AF1-CREATED')
})

test('replaces the QR code only after confirmation', async () => {
  openPage()
  fireEvent.click(await screen.findByRole('button', { name: 'Create a new QR' }))
  expect(screen.getByText(/will stop working immediately/)).toBeTruthy()
  fireEvent.click(screen.getByRole('button', { name: 'Keep current QR' }))
  expect(requests).toEqual(['GET /qr'])

  fireEvent.click(screen.getByRole('button', { name: 'Create a new QR' }))
  fireEvent.click(screen.getByRole('button', { name: 'Create new QR' }))
  await waitFor(() => expect(drawn()).toBe('AF1-SECOND'))
  expect(screen.queryByText(/will stop working immediately/)).toBeNull()
})

test('explains a QR code that belongs to another phone', async () => {
  replies['GET /qr'] = json({ ...member, status: 'OnAnotherPhone' })
  openPage()
  await screen.findByText('Your QR is on another phone')
  expect(screen.queryByRole('img', { name: 'Your member QR code' })).toBeNull()
})

test('keeps the current QR code when replacing it fails', async () => {
  replies['POST /qr/regenerate'] = json({}, 500)
  openPage()
  fireEvent.click(await screen.findByRole('button', { name: 'Create a new QR' }))
  fireEvent.click(screen.getByRole('button', { name: 'Create new QR' }))
  await screen.findByText(/server could not complete/)
  expect(screen.getByRole('img', { name: 'Your member QR code' })).toBeTruthy()
})

test('can retry after the QR code could not be loaded', async () => {
  replies['GET /qr'] = () => Promise.reject(new TypeError('Failed to fetch'))
  openPage()
  await screen.findByText(/could not be reached/)
  replies['GET /qr'] = json(ready('AF1-FIRST'))
  fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
  expect(await screen.findByRole('img', { name: 'Your member QR code' })).toBeTruthy()
})

test.each([
  ['dashboard', MemberDashboardPage],
  ['attendance history', MemberAttendanceHistoryPage],
])('the %s links to the QR code and not to the check-in page', async (_name, Page) => {
  replies['GET /dashboard'] = json({ fullName: 'Asha Verma', accountStatus: 'Active', membershipStatus: 'Active', outstandingAmount: 0, totalReceived: 0 })
  replies['GET /engagement'] = json({ monthlyGoal: {}, recentAchievements: [] })
  replies['GET /attendance?page=1&pageSize=10'] = json({ history: { items: [], totalCount: 0, pageSize: 10 } })
  replies['GET /attendance/calendar'] = json({}, 500)
  const { container } = render(
    <MemoryRouter>
      <Page />
    </MemoryRouter>,
  )
  const links = await screen.findAllByRole('link', { name: 'Show my QR' })
  expect(links.map((link) => link.getAttribute('href'))).toEqual(['/member/qr'])
  expect(container.querySelector('a[href="/member/attendance"]')).toBeNull()
})

test('sends a signed-out member to the member sign-in', async () => {
  replies['GET /qr'] = json({}, 401)
  openPage()
  expect((await screen.findByRole('link', { name: 'Sign in' })).getAttribute('href')).toBe('/member/attendance')
})
