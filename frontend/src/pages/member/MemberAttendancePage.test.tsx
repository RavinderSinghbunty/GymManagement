import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { MemberAttendancePage } from '@/pages/member/MemberAttendancePage'

const session = {
  memberCode: 'GYM-2026-0001',
  fullName: 'Asha Verma',
  accountStatus: 'Active',
  membershipStatus: 'Active',
  checkedInToday: false,
  canCheckIn: false,
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

let routes: Record<string, () => Response | Promise<Response>>
let posts: string[]

beforeEach(() => {
  posts = []
  routes = {
    '/api/v1/member-device/me': () => json(session),
    '/api/v1/member-device/activate': () => json(session),
  }
  vi.stubGlobal('fetch', (url: string, init: RequestInit = {}) => {
    if (init.method === 'POST') posts.push(url)
    if (url === '/api/v1/member-portal/csrf') return Promise.resolve(json({ token: 'token' }))
    if (url === '/api/v1/member-device/activate') return Promise.resolve(json(session))
    const handler = routes[url]
    return Promise.resolve(handler ? handler() : json({ title: 'Not found' }, 404))
  })
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

test('shows the QR page for an activated phone and never calls the old check-in API', async () => {
  render(
    <MemoryRouter>
      <MemberAttendancePage />
    </MemoryRouter>,
  )
  expect(await screen.findByText(/does not record attendance/i)).toBeTruthy()
  expect(screen.getByRole('link', { name: 'Show my QR' }).getAttribute('href')).toBe('/member/qr')
  expect(posts).toEqual([])
})

test('activates a phone and opens the member home without recording attendance', async () => {
  routes['/api/v1/member-device/me'] = () => json({ title: 'Unauthorized' }, 401)
  render(
    <MemoryRouter initialEntries={['/member/attendance']}>
      <Routes>
        <Route path="/member/attendance" element={<MemberAttendancePage />} />
        <Route path="/member/dashboard" element={<p>Member home</p>} />
      </Routes>
    </MemoryRouter>,
  )
  await screen.findByLabelText('Mobile number')
  fireEvent.change(screen.getByLabelText('Mobile number'), { target: { value: '9000000001' } })
  fireEvent.change(screen.getByLabelText('Activation PIN'), { target: { value: '123456' } })
  fireEvent.click(screen.getByRole('button', { name: 'Activate device' }))
  await waitFor(() => expect(screen.getByText('Member home')).toBeTruthy())
  expect(posts).toEqual(['/api/v1/member-device/activate'])
  expect(posts).not.toContain('/api/v1/member-attendance/check-in')
})