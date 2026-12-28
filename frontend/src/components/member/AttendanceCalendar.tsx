import { useMemo, useState, type KeyboardEvent } from 'react'
import { formatAttendanceMethod } from '@/api/attendance'
import { formatGymTime, monthLabel, type MemberCalendar, type MemberCalendarDay } from '@/api/engagement'
import { Button } from '@/components/ui/button'

const weekdays = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']

type AttendanceCalendarProps = {
  calendar: MemberCalendar
  onPrevious: () => void
  onNext: () => void
}

export function AttendanceCalendar({ calendar, onPrevious, onNext }: AttendanceCalendarProps) {
  const [selectedDate, setSelectedDate] = useState<string | null>(calendar.today)
  const fallbackDate = calendar.days.some((day) => day.date === calendar.today)
    ? calendar.today
    : calendar.days[0]?.date ?? null
  const resolvedDate = calendar.days.some((day) => day.date === selectedDate) ? selectedDate : fallbackDate
  const selected = calendar.days.find((day) => day.date === resolvedDate) ?? null
  const blanks = useMemo(() => mondayOffset(calendar.year, calendar.month), [calendar.year, calendar.month])

  function moveSelection(delta: number) {
    const currentIndex = calendar.days.findIndex((day) => day.date === resolvedDate)
    const nextIndex = Math.min(calendar.days.length - 1, Math.max(0, (currentIndex < 0 ? 0 : currentIndex) + delta))
    setSelectedDate(calendar.days[nextIndex]?.date ?? null)
  }

  function onKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === 'ArrowRight') {
      event.preventDefault()
      moveSelection(1)
    } else if (event.key === 'ArrowLeft') {
      event.preventDefault()
      moveSelection(-1)
    } else if (event.key === 'ArrowDown') {
      event.preventDefault()
      moveSelection(7)
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      moveSelection(-7)
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between gap-2">
        <Button type="button" variant="outline" onClick={onPrevious} aria-label="Previous month">
          Previous
        </Button>
        <p className="text-center text-sm font-semibold">{monthLabel(calendar.year, calendar.month)}</p>
        <Button
          type="button"
          variant="outline"
          onClick={onNext}
          disabled={!calendar.canGoToNextMonth}
          aria-label="Next month"
        >
          Next
        </Button>
      </div>
      <p className="text-sm text-muted-foreground">
        {calendar.attendanceCount === 0
          ? 'No attendance recorded for this month.'
          : `${calendar.attendanceCount} attendance ${calendar.attendanceCount === 1 ? 'day' : 'days'} this month.`}
      </p>
      <div
        role="grid"
        aria-label={`${monthLabel(calendar.year, calendar.month)} attendance calendar`}
        tabIndex={0}
        onKeyDown={onKeyDown}
        className="grid w-full grid-cols-7 gap-0.5 sm:gap-1"
      >
        {weekdays.map((day) => (
          <div key={day} className="py-1 text-center text-xs font-medium text-muted-foreground">
            {day}
          </div>
        ))}
        {Array.from({ length: blanks }).map((_, index) => (
          <div key={`blank-${index}`} />
        ))}
        {calendar.days.map((day) => (
          <CalendarDayButton
            key={day.date}
            day={day}
            selected={day.date === resolvedDate}
            onSelect={() => setSelectedDate(day.date)}
          />
        ))}
      </div>
      <div className="rounded-xl border border-border bg-muted/40 px-3 py-3 text-sm">
        {selected ? <DayDetails day={selected} /> : <p className="text-muted-foreground">Select a day to view attendance details.</p>}
      </div>
    </div>
  )
}

function CalendarDayButton({
  day,
  selected,
  onSelect,
}: {
  day: MemberCalendarDay
  selected: boolean
  onSelect: () => void
}) {
  const label = day.attended
    ? `${day.date}, attendance recorded`
    : day.isToday
      ? `${day.date}, today, no attendance recorded`
      : `${day.date}, no attendance recorded`

  return (
    <button
      type="button"
      role="gridcell"
      aria-label={label}
      aria-selected={selected}
      aria-current={day.isToday ? 'date' : undefined}
      onClick={onSelect}
      className={`flex min-h-11 min-w-11 w-full items-center justify-center rounded-lg text-sm outline-none focus-visible:ring-2 focus-visible:ring-brand-bright ${
        day.attended
          ? 'bg-primary font-semibold text-primary-foreground'
          : day.isToday
            ? 'border border-primary text-foreground'
            : day.isFuture
              ? 'text-muted-foreground/60'
              : 'bg-muted text-muted-foreground'
      } ${selected ? 'ring-2 ring-brand-bright' : ''}`}
    >
      {Number(day.date.slice(-2))}
    </button>
  )
}

function DayDetails({ day }: { day: MemberCalendarDay }) {
  if (day.attended && day.checkInAtUtc) {
    return (
      <div className="space-y-1">
        <p className="font-medium">{day.date}</p>
        <p>Checked in at {formatGymTime(day.checkInAtUtc)}</p>
        {day.method && <p className="text-muted-foreground">{formatAttendanceMethod(day.method)}</p>}
      </div>
    )
  }

  return (
    <div className="space-y-1">
      <p className="font-medium">{day.date}</p>
      <p className="text-muted-foreground">
        {day.isFuture ? 'This date is still ahead.' : 'No attendance recorded for this date.'}
      </p>
    </div>
  )
}

function mondayOffset(year: number, month: number) {
  const weekday = new Date(Date.UTC(year, month - 1, 1)).getUTCDay()
  return weekday === 0 ? 6 : weekday - 1
}
