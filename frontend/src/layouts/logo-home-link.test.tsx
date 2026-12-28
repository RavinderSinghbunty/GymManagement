import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, expect, test, vi } from 'vitest'
import { AdminLayout } from '@/layouts/AdminLayout'
import { MemberLayout } from '@/layouts/MemberLayout'

vi.mock('@/auth/AuthContext', () => ({
  useAuth: () => ({ user: { userName: 'admin', roles: ['Admin'] }, logout: vi.fn() }),
}))

afterEach(cleanup)

function openAdminPayment() {
  render(
    <MemoryRouter initialEntries={['/admin/payments/1']}>
      <Routes>
        <Route path="/admin" element={<AdminLayout />}>
          <Route index element={<p>Admin home</p>} />
          <Route path="payments/:id" element={<p>Payment details</p>} />
        </Route>
      </Routes>
    </MemoryRouter>,
  )
}

test('every admin logo opens the admin home', () => {
  openAdminPayment()
  const count = screen.getAllByRole('link', { name: 'Go to Home' }).length
  expect(count).toBe(2)
  cleanup()

  for (let index = 0; index < count; index++) {
    openAdminPayment()
    fireEvent.click(screen.getAllByRole('link', { name: 'Go to Home' })[index])
    expect(screen.getByText('Admin home')).toBeTruthy()
    cleanup()
  }
})

test('the logo in the mobile menu opens the admin home and closes the menu', () => {
  openAdminPayment()
  fireEvent.click(screen.getByRole('button', { name: 'Open menu' }))
  const menu = screen.getByRole('button', { name: 'Close menu' }).closest('aside')!
  fireEvent.click(menu.querySelector('a[aria-label="Go to Home"]')!)
  expect(screen.getByText('Admin home')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Close menu' })).toBeNull()
})

test('member content keeps its space below the bottom navigation', () => {
  render(
    <MemoryRouter initialEntries={['/member/dashboard']}>
      <Routes>
        <Route path="/member" element={<MemberLayout />}>
          <Route path="dashboard" element={<p>Member home</p>} />
        </Route>
      </Routes>
    </MemoryRouter>,
  )
  // py-5 would override the larger bottom space that clears the fixed navigation.
  const main = screen.getByRole('main')
  expect(main.className).toContain('safe-bottom')
  expect(main.className).not.toMatch(/(^|\s)py-/)
})

test.each(['membership', 'workout', 'progress', 'profile', 'qr', 'attendance', 'attendance/history', 'payments/1/receipt'])(
  'the member logo opens the member home from %s, and the header has no check-in button',
  (section) => {
    render(
      <MemoryRouter initialEntries={[`/member/${section}`]}>
        <Routes>
          <Route path="/member" element={<MemberLayout />}>
            <Route path="dashboard" element={<p>Member home</p>} />
            <Route path="*" element={<p>Member section</p>} />
          </Route>
        </Routes>
      </MemoryRouter>,
    )
    expect(screen.getByText('Member section')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Check in' })).toBeNull()

    fireEvent.click(screen.getByRole('link', { name: 'Go to Home' }))
    expect(screen.getByText('Member home')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Check in' })).toBeNull()
  },
)
