import { useMemo, useState, type KeyboardEvent } from 'react'
import { Link } from 'react-router'
import { formatGymTime, monthLabel } from '@/api/engagement'
import type { WorkoutConsistencyCalendar as CalendarData } from '@/api/consistency'
import { Button } from '@/components/ui/button'

const weekdays = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']

function mondayOffset(year: number, month: number) {
  const day = new Date(Date.UTC(year, month - 1, 1)).getUTCDay()
  return day === 0 ? 6 : day - 1
}

function stateClass(state: string, selected: boolean) {
  const base = selected ? 'ring-2 ring-primary ' : ''
  switch (state) {
    case 'Completed':
      return `${base}bg-primary text-primary-foreground`
    case 'Partial':
      return `${base}bg-primary/30 text-foreground`
    case 'Abandoned':
      return `${base}bg-muted text-muted-foreground`
    case 'Rest':
    case 'FutureRest':
      return `${base}bg-secondary text-muted-foreground`
    case 'Missed':
    case 'ScheduledToday':
      return `${base}border border-border bg-card`
    case 'FutureTraining':
    case 'Future':
      return `${base}text-muted-foreground/70`
    default:
      return `${base}text-muted-foreground`
  }
}

function stateLabel(state: string) {
  switch (state) {
    case 'Completed':
      return 'Completed workout'
    case 'Partial':
      return 'Partially completed workout'
    case 'Abandoned':
      return 'Abandoned workout'
    case 'Rest':
      return 'Rest day'
    case 'FutureRest':
      return 'Upcoming rest day'
    case 'Missed':
      return 'Scheduled workout not completed'
    case 'ScheduledToday':
      return 'Scheduled workout today'
    case 'FutureTraining':
      return 'Upcoming scheduled workout'
    case 'Unassigned':
      return 'No assigned workout plan'
    case 'Future':
      return 'Upcoming day with no assigned plan'
    default:
      return 'No workout scheduled'
  }
}

export function WorkoutConsistencyCalendar({
  calendar,
  onPrevious,
  onNext,
}: {
  calendar: CalendarData
  onPrevious: () => void
  onNext: () => void
}) {
  const [selectedDate, setSelectedDate] = useState<string | null>(calendar.today)
  const fallbackDate = calendar.days.some((day) => day.date === calendar.today) ? calendar.today : calendar.days[0]?.date ?? null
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
    <div className="space-y-4 overflow-x-hidden">
      <div className="flex items-center justify-between gap-2">
        <Button type="button" variant="outline" onClick={onPrevious} aria-label="Previous month">
          Previous
        </Button>
        <p className="text-center text-sm font-semibold">{monthLabel(calendar.year, calendar.month)}</p>
        <Button type="button" variant="outline" onClick={onNext} disabled={!calendar.canGoToNextMonth} aria-label="Next month">
          Next
        </Button>
      </div>
      <div
        role="grid"
        aria-label={`${monthLabel(calendar.year, calendar.month)} workout consistency calendar`}
        tabIndex={0}
        onKeyDown={onKeyDown}
        className="grid w-full grid-cols-7 gap-0 sm:gap-1"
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
          <button
            key={day.date}
            type="button"
            className={`min-h-11 min-w-0 rounded-lg text-sm ${stateClass(day.state, day.date === resolvedDate)} ${day.isToday ? 'font-semibold' : ''}`}
            aria-label={`${day.date}, ${stateLabel(day.state)}`}
            aria-current={day.isToday ? 'date' : undefined}
            onClick={() => setSelectedDate(day.date)}
          >
            {Number(day.date.slice(8))}
          </button>
        ))}
      </div>
      {selected && (
        <div className="rounded-2xl border border-border bg-card p-4 text-sm">
          <p className="font-medium">{selected.date}</p>
          <p className="text-muted-foreground">{stateLabel(selected.state)}</p>
          {selected.workoutTitle && <p className="mt-2">{selected.workoutTitle}</p>}
          {selected.sessionStatus && <p>Status: {selected.sessionStatus}</p>}
          {selected.completedAtUtc && <p>Completed at {formatGymTime(selected.completedAtUtc)}</p>}
          {(selected.completedExerciseCount > 0 || selected.completedSetCount > 0) && (
            <p>
              {selected.completedExerciseCount} exercises · {selected.completedSetCount} sets
            </p>
          )}
          {selected.sessionId && (
            <Button asChild variant="outline" className="mt-3 w-full">
              <Link to={`/member/workout/history/${selected.sessionId}`}>Open session</Link>
            </Button>
          )}
        </div>
      )}
    </div>
  )
}
