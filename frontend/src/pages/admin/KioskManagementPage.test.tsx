import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { clearCsrfToken } from '@/api/client'
import { formatAttendanceMethod } from '@/api/attendance'
import type { Kiosk, KioskStatus } from '@/api/kiosk'
import { KioskManagementPage } from '@/pages/admin/KioskManagementPage'

const base = '/api/v1/admin/kiosks'

let kiosks: Kiosk[]
let posts: { url: string; body?: unknown }[]

function kiosk(status: KioskStatus): Kiosk {
  return {
    id: 'kiosk-1',
    name: 'Main entrance',
    status,
    createdAtUtc: '2026-12-28T01:00:00',
    lastSeenAtUtc: status === 'Active' ? '2026-12-28T01:12:00' : null,
    recentEvents: [{ type: 'Registered', occurredAtUtc: '2026-12-28T01:00:00', actorUserName: 'admin' }],
  }
}

function codeReply(expiresAtUtc: string) {
  return new Response(
    JSON.stringify({ kioskId: 'kiosk-1', kioskName: 'Main entrance', activationCode: 'ABCD-2345-WXYZ', expiresAtUtc }),
  )
}

let nextCode: () => Response

beforeEach(() => {
  clearCsrfToken()
  kiosks = []
  posts = []
  nextCode = () => codeReply(new Date(Date.now() + 600_000).toISOString())
  vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
    if (url === `${base}/csrf`) return Promise.resolve(new Response(JSON.stringify({ token: 'admin-token' })))
    if (init.method === 'GET') return Promise.resolve(new Response(JSON.stringify(kiosks)))
    expect(new Headers(init.headers).get('X-CSRF-TOKEN')).toBe('admin-token')
    posts.push({ url, body: init.body ? JSON.parse(String(init.body)) : undefined })
    if (url.endsWith('/revoke')) {
      kiosks = [kiosk('Revoked')]
      return Promise.resolve(new Response(null, { status: 204 }))
    }
    kiosks = [kiosk('AwaitingActivation')]
    return Promise.resolve(nextCode())
  })
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

test('registers a kiosk and shows its activation code until it is closed', async () => {
  render(<KioskManagementPage />)
  await screen.findByText('No kiosks registered yet.')
  fireEvent.change(screen.getByLabelText('Kiosk name'), { target: { value: ' Main entrance ' } })
  fireEvent.click(screen.getByRole('button', { name: 'Register kiosk' }))

  await screen.findByText('ABCD-2345-WXYZ')
  await screen.findByText('Waiting for activation')
  expect(posts).toEqual([{ url: base, body: { name: 'Main entrance' } }])

  fireEvent.click(screen.getByRole('button', { name: 'Close code' }))
  expect(screen.queryByText('ABCD-2345-WXYZ')).toBeNull()
})

test('hides an activation code that has expired', async () => {
  kiosks = [kiosk('Expired')]
  nextCode = () => codeReply('2020-01-01T00:00:00')
  render(<KioskManagementPage />)
  fireEvent.click(await screen.findByRole('button', { name: 'New activation code' }))
  await screen.findByText(/This code has expired/)
  expect(screen.queryByText('ABCD-2345-WXYZ')).toBeNull()
})

test('revokes a kiosk only after confirmation', async () => {
  kiosks = [kiosk('Active')]
  render(<KioskManagementPage />)
  fireEvent.click(await screen.findByRole('button', { name: 'Revoke' }))
  expect(posts).toEqual([])
  fireEvent.click(screen.getByRole('button', { name: 'Revoke kiosk' }))

  await screen.findAllByText('Revoked')
  expect(posts).toEqual([{ url: `${base}/kiosk-1/revoke`, body: undefined }])
  expect(screen.queryByRole('button', { name: 'New activation code' })).toBeNull()
})

test('shows who changed a kiosk', async () => {
  kiosks = [kiosk('Active')]
  render(<KioskManagementPage />)
  expect(await screen.findByText('Registered by admin')).toBeTruthy()
})

test('names kiosk attendance in lists and history', () => {
  expect([formatAttendanceMethod('Kiosk'), formatAttendanceMethod('Qr'), formatAttendanceMethod('Manual')]).toEqual([
    'Kiosk scan',
    'QR check-in',
    'Manual',
  ])
})
