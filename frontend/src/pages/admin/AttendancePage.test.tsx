import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, test, vi } from 'vitest'
import { AttendancePage } from '@/pages/admin/AttendancePage'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

test('shows a kiosk check-in at gym time and corrects from the real time', async () => {
  // The API sends UTC times without a time zone suffix.
  const checkInAtUtc = '2026-12-28T13:00:00'
  const record = {
    id: 'record-1',
    memberId: 'member-1',
    memberCode: 'GYM-2026-0001',
    memberName: 'Asha Verma',
    checkInAtUtc,
    attendanceDate: '2026-12-28',
    method: 'Kiosk',
    originalAttendanceDate: '2026-12-28',
    originalMethod: 'Kiosk',
    isCorrected: false,
  }
  vi.stubGlobal('fetch', (url: string) => {
    const body = url.includes('/summary') ? { checkInCount: 1 } : { items: url.includes('/attendance?') ? [record] : [], totalPages: 1 }
    return Promise.resolve(new Response(JSON.stringify(body)))
  })
  render(
    <MemoryRouter>
      <AttendancePage />
    </MemoryRouter>,
  )

  // The page renders both its mobile and desktop layouts; CSS shows one of them.
  expect(await screen.findAllByText(/6:30:00 pm/i)).toHaveLength(2)
  expect(screen.getAllByText('Kiosk scan')).toHaveLength(2)

  fireEvent.click(screen.getAllByRole('button', { name: 'Correct' })[0])
  const input = screen.getByLabelText('Corrected check-in') as HTMLInputElement
  expect(new Date(input.value).getTime()).toBe(Date.parse(`${checkInAtUtc}Z`))
})
