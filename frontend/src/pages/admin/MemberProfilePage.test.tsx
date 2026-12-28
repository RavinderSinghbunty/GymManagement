import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { MemberEditPage } from '@/pages/admin/MemberEditPage'
import { MemberListPage } from '@/pages/admin/MemberListPage'
import { MemberProfilePage } from '@/pages/admin/MemberProfilePage'

type Reply = () => Response | Promise<Response>

const json = (body: unknown, status = 200): Reply => () => new Response(JSON.stringify(body), { status })
const image: Reply = () => new Response(new Blob(['image']), { status: 200 })
const photoMissing = json({ title: 'No photo is available for this member.' }, 404)
const unreachable: Reply = () => Promise.reject(new TypeError('Failed to fetch'))

let memberNumber = 0
let id = ''
let routes: Record<string, Reply> = {}
let requests: string[] = []

function member(hasPhoto: boolean) {
  return {
    id,
    memberCode: 'GYM-2026-0001',
    fullName: 'Asha Verma',
    mobileNumber: '9000000001',
    gender: 'Female',
    joiningDate: '2026-01-01',
    accountStatus: 'Active',
    hasPhoto,
    hasAccount: true,
    devices: [],
  }
}

beforeEach(() => {
  // Missing photos are remembered per member for the whole page session, so each test uses its own member.
  id = `member-${++memberNumber}`
  requests = []
  routes = {
    '': json(member(true)),
    '/photo': image,
    '/subscriptions': json({ current: null, subscriptions: [] }),
    '/payments': json({ totalCharges: 0, totalReceived: 0, totalRefunded: 0, outstandingAmount: 0, subscriptions: [], payments: [] }),
    '/attendance': json([]),
  }
  vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
    requests.push(url)
    if (url === '/api/v1/member-portal/csrf') return Promise.resolve(json({ token: 'token' })())
    const upload = routes[`${init.method} ${url.replace(`/api/v1/members/${id}`, '')}`]
    if (upload) return Promise.resolve(upload())
    if (url.startsWith('/api/v1/admin/workout-assignments/members/')) return Promise.resolve(json({ current: null, history: [] })())
    if (url.startsWith('/api/v1/members?')) {
      return Promise.resolve(json({ items: [member(true)], page: 1, pageSize: 10, totalCount: 1, totalPages: 1 })())
    }
    return Promise.resolve(routes[url.replace(`/api/v1/members/${id}`, '')]())
  })
  URL.createObjectURL = () => 'blob:photo'
  URL.revokeObjectURL = () => undefined
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

function openProfile() {
  return render(
    <MemoryRouter initialEntries={[`/admin/members/${id}`]}>
      <Routes>
        <Route path="/admin/members/:id" element={<MemberProfilePage />} />
        <Route path="/admin/members/:id/edit" element={<MemberEditPage />} />
      </Routes>
    </MemoryRouter>,
  )
}

const profileHeading = () => screen.findByRole('heading', { name: 'Asha Verma' })
const photoRequests = () => requests.filter((url) => url.endsWith('/photo')).length

test('shows the member photo', async () => {
  openProfile()
  await profileHeading()
  expect((await screen.findByAltText('Asha Verma')).getAttribute('src')).toBe('blob:photo')
})

test('shows a placeholder without requesting a photo when the member has none', async () => {
  routes[''] = json(member(false))
  openProfile()
  await profileHeading()
  expect(screen.getByRole('img', { name: 'No photo available' })).toBeTruthy()
  expect(photoRequests()).toBe(0)
})

test('keeps the profile when the photo is missing and does not request it again', async () => {
  routes['/photo'] = photoMissing
  openProfile()
  await profileHeading()
  await screen.findByRole('img', { name: 'No photo available' })
  expect(screen.getByText('9000000001')).toBeTruthy()
  expect(screen.queryByText('Member not found')).toBeNull()

  cleanup()
  openProfile()
  await screen.findByRole('img', { name: 'No photo available' })
  expect(photoRequests()).toBe(1)
})

test('replaces an image that cannot be decoded with the placeholder', async () => {
  openProfile()
  fireEvent.error(await screen.findByAltText('Asha Verma'))
  expect(await screen.findByRole('img', { name: 'No photo available' })).toBeTruthy()
  expect(screen.queryByAltText('Asha Verma')).toBeNull()
})

test.each<[string, Reply]>([
  ['403', json({ title: 'Forbidden' }, 403)],
  ['500', json({ title: 'An unexpected error occurred.' }, 500)],
  ['a network failure', unreachable],
])('keeps the profile and offers a retry when the photo fails with %s', async (_name, reply) => {
  routes['/photo'] = reply
  openProfile()
  await screen.findByRole('img', { name: 'Photo could not be loaded' })
  await profileHeading()
  expect(screen.getByText('9000000001')).toBeTruthy()
  expect(screen.queryByRole('alert')).toBeNull()
  expect(photoRequests()).toBe(1)

  routes['/photo'] = image
  fireEvent.click(screen.getByRole('button', { name: 'Retry photo' }))
  expect(await screen.findByAltText('Asha Verma')).toBeTruthy()
})

test('shows the profile while the photo is still loading and gives up on a stalled photo', async () => {
  const controller = new AbortController()
  const timeout = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(controller.signal)
  routes['/photo'] = () =>
    new Promise((_, reject) => controller.signal.addEventListener('abort', () => reject(controller.signal.reason)))
  openProfile()
  await profileHeading()
  expect(screen.getByRole('status', { name: 'Loading photo' })).toBeTruthy()

  controller.abort(new DOMException('', 'TimeoutError'))
  await screen.findByRole('img', { name: 'Photo could not be loaded' })
  expect(screen.queryByRole('status', { name: 'Loading photo' })).toBeNull()
  await profileHeading()
  timeout.mockRestore()
})

function choosePhotoAndSave() {
  fireEvent.change(screen.getByLabelText('Profile photo'), { target: { files: [new File(['new'], 'new.jpg', { type: 'image/jpeg' })] } })
  fireEvent.click(screen.getByRole('button', { name: 'Save changes' }))
}

test('an uploaded photo replaces the placeholder', async () => {
  // The recorded file is missing at first, which the app remembers for this member.
  routes['/photo'] = photoMissing
  openProfile()
  await screen.findByRole('img', { name: 'No photo available' })

  fireEvent.click(screen.getByRole('link', { name: 'Edit' }))
  await screen.findByLabelText('Profile photo')
  routes['POST /photo'] = () => {
    routes['/photo'] = image
    return new Response(null, { status: 204 })
  }
  choosePhotoAndSave()
  expect(await screen.findByAltText('Asha Verma')).toBeTruthy()
})

test('a failed upload keeps the form and the member details', async () => {
  routes['POST /photo'] = json({ title: 'Profile photo must be a JPEG, PNG or WebP image.' }, 400)
  openProfile()
  await profileHeading()
  fireEvent.click(screen.getByRole('link', { name: 'Edit' }))
  await screen.findByLabelText('Profile photo')
  choosePhotoAndSave()
  await screen.findByText(/details were saved, but the photo was not/)
  expect((screen.getByLabelText('Full name') as HTMLInputElement).value).toBe('Asha Verma')
})

test.each([
  ['Membership', '/subscriptions', 'No subscriptions yet.'],
  ['Payments', '/payments', 'No payments recorded.'],
  ['Attendance', '/attendance', 'No attendance recorded.'],
])('keeps the profile when %s fails and recovers on retry', async (tab, route, emptyText) => {
  const working = routes[route]
  // Even a 404 from a secondary request must not be reported as a missing member.
  routes[route] = json({ title: 'Section unavailable.' }, 404)
  openProfile()
  await profileHeading()
  fireEvent.click(screen.getByRole('button', { name: tab }))
  await screen.findByText('Section unavailable.')
  await profileHeading()
  expect(screen.queryByText('Member not found')).toBeNull()

  routes[route] = working
  fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
  expect(await screen.findByText(emptyText)).toBeTruthy()
})

test('shows not found only when the member request returns 404', async () => {
  routes[''] = json({ title: 'The member was not found.' }, 404)
  openProfile()
  await screen.findByRole('heading', { name: 'Member not found' })
  expect(requests).toEqual([`/api/v1/members/${id}`])
})

test.each<[string, Reply, RegExp]>([
  ['401', json({}, 401), /session has ended/],
  ['403', json({}, 403), /do not have permission/],
  ['500', json({ title: 'An unexpected error occurred.' }, 500), /server could not complete/],
  ['network failure', unreachable, /could not be reached/],
  ['non-JSON response', () => new Response('<html></html>', { status: 200 }), /unexpected response/],
  ['wrong JSON response', json({}), /unexpected response/],
])('reports a member %s distinctly', async (_name, reply, message) => {
  routes[''] = reply
  openProfile()
  await screen.findByText(message)
  expect(screen.queryByText('Member not found')).toBeNull()
})

test('retries the member after a server failure', async () => {
  routes[''] = json({}, 500)
  openProfile()
  const retry = await screen.findByRole('button', { name: 'Try again' })
  routes[''] = json(member(false))
  fireEvent.click(retry)
  expect(await profileHeading()).toBeTruthy()
})

test('member list uses the same placeholder and requests a missing photo once', async () => {
  routes['/photo'] = photoMissing
  render(
    <MemoryRouter>
      <MemberListPage />
    </MemoryRouter>,
  )
  // The page renders both its mobile and desktop layouts; CSS shows one of them.
  await waitFor(() => expect(screen.getAllByRole('img', { name: 'No photo available' })).toHaveLength(2))
  expect(photoRequests()).toBe(1)
})
