import { useMemo, useState } from 'react'
import {
  formatChartValue,
  formatGymDate,
  metricLabel,
  type WorkoutPerformanceChartPoint,
  type WorkoutPerformanceMetric,
} from '@/api/performance'
import { EmptyState } from '@/components/ui/feedback'

type ExercisePerformanceChartProps = {
  points: WorkoutPerformanceChartPoint[]
  metric: WorkoutPerformanceMetric
}

const WIDTH = 320
const HEIGHT = 196
const PAD_LEFT = 42
const PAD_RIGHT = 12
const PAD_TOP = 16
const PAD_BOTTOM = 36

export function ExercisePerformanceChart({ points, metric }: ExercisePerformanceChartProps) {
  const ordered = useMemo(
    () =>
      [...points].sort((left, right) =>
        left.workoutDate === right.workoutDate
          ? left.sessionId.localeCompare(right.sessionId)
          : left.workoutDate.localeCompare(right.workoutDate),
      ),
    [points],
  )
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const selected = ordered.find((point) => pointKey(point) === selectedId) ?? ordered[ordered.length - 1] ?? null

  if (ordered.length === 0) {
    return (
      <div className="space-y-2">
        <p className="text-sm text-muted-foreground">{metricLabel(metric)}</p>
        <EmptyState message="No recorded chart points for this measurement in the selected range." />
      </div>
    )
  }

  if (ordered.length === 1) {
    const point = ordered[0]
    return (
      <div className="space-y-2">
        <p className="text-sm text-muted-foreground">{metricLabel(metric)}</p>
        <p className="text-sm">
          {formatGymDate(point.workoutDate)} · {formatChartValue(point.value, metric, point.unit)}
        </p>
        <EmptyState message="More history is needed before a trend can be shown. Complete another workout with this measurement." />
      </div>
    )
  }

  const values = ordered.map((point) => point.value)
  const minValue = 0
  const maxValue = Math.max(...values, 1)
  const dates = ordered.map((point) => dateNumber(point.workoutDate))
  const minDate = Math.min(...dates)
  const maxDate = Math.max(...dates)
  const plotWidth = WIDTH - PAD_LEFT - PAD_RIGHT
  const plotHeight = HEIGHT - PAD_TOP - PAD_BOTTOM

  function xFor(date: string) {
    if (maxDate === minDate) return PAD_LEFT + plotWidth / 2
    return PAD_LEFT + ((dateNumber(date) - minDate) / (maxDate - minDate)) * plotWidth
  }

  function yFor(value: number) {
    return PAD_TOP + (1 - (value - minValue) / (maxValue - minValue)) * plotHeight
  }

  const line = ordered.map((point) => `${xFor(point.workoutDate)},${yFor(point.value)}`).join(' ')
  const labelIndexes = dateLabelIndexes(ordered.length)
  const unit = ordered[0]?.unit ?? ''

  return (
    <div className="space-y-3">
      <p className="text-sm text-muted-foreground">{metricLabel(metric)}</p>
      <svg
        viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
        className="h-auto w-full"
        role="img"
        aria-label={`${metricLabel(metric)} over time`}
      >
        <line x1={PAD_LEFT} y1={PAD_TOP} x2={PAD_LEFT} y2={HEIGHT - PAD_BOTTOM} stroke="currentColor" className="text-border" />
        <line
          x1={PAD_LEFT}
          y1={HEIGHT - PAD_BOTTOM}
          x2={WIDTH - PAD_RIGHT}
          y2={HEIGHT - PAD_BOTTOM}
          stroke="currentColor"
          className="text-border"
        />
        <text x={4} y={PAD_TOP + 4} className="fill-muted-foreground text-[10px]">
          {formatChartValue(maxValue, metric, unit)}
        </text>
        <text x={4} y={HEIGHT - PAD_BOTTOM} className="fill-muted-foreground text-[10px]">
          {formatChartValue(minValue, metric, unit)}
        </text>
        <polyline fill="none" stroke="var(--chart-1)" strokeWidth="2.5" points={line} />
        {ordered.map((point) => {
          const selectedPoint = selected && pointKey(selected) === pointKey(point)
          return (
            <g key={pointKey(point)}>
              <circle
                cx={xFor(point.workoutDate)}
                cy={yFor(point.value)}
                r={selectedPoint ? 6 : 4.5}
                fill="var(--chart-1)"
                stroke="#111214"
                strokeWidth="1.5"
              />
              <circle
                cx={xFor(point.workoutDate)}
                cy={yFor(point.value)}
                r="14"
                fill="transparent"
                className="cursor-pointer"
                tabIndex={0}
                role="button"
                aria-label={`${formatGymDate(point.workoutDate)}: ${formatChartValue(point.value, metric, point.unit)}`}
                onClick={() => setSelectedId(pointKey(point))}
                onKeyDown={(event) => {
                  if (event.key === 'Enter' || event.key === ' ') {
                    event.preventDefault()
                    setSelectedId(pointKey(point))
                  }
                }}
              >
                <title>
                  {formatGymDate(point.workoutDate)}: {formatChartValue(point.value, metric, point.unit)}
                </title>
              </circle>
            </g>
          )
        })}
        {labelIndexes.map((index) => {
          const point = ordered[index]
          return (
            <text
              key={`label-${pointKey(point)}`}
              x={xFor(point.workoutDate)}
              y={HEIGHT - 12}
              textAnchor={index === 0 ? 'start' : index === ordered.length - 1 ? 'end' : 'middle'}
              className="fill-muted-foreground text-[10px]"
            >
              {shortDate(point.workoutDate)}
            </text>
          )
        })}
      </svg>
      {selected && (
        <p className="text-sm" aria-live="polite">
          {formatGymDate(selected.workoutDate)} · {formatChartValue(selected.value, metric, selected.unit)}
        </p>
      )}
      <ol className="sr-only">
        {ordered.map((point) => (
          <li key={`sr-${pointKey(point)}`}>
            {formatGymDate(point.workoutDate)}: {formatChartValue(point.value, metric, point.unit)}
          </li>
        ))}
      </ol>
    </div>
  )
}

function pointKey(point: WorkoutPerformanceChartPoint) {
  return `${point.sessionId}-${point.workoutDate}-${point.metric}`
}

function dateNumber(value: string) {
  const [year, month, day] = value.split('-').map(Number)
  return Date.UTC(year, (month ?? 1) - 1, day ?? 1)
}

function shortDate(value: string) {
  const [year, month, day] = value.split('-').map(Number)
  if (!year || !month || !day) return value
  return new Date(year, month - 1, day).toLocaleDateString('en-GB', { day: 'numeric', month: 'short' })
}

function dateLabelIndexes(count: number) {
  if (count <= 4) return Array.from({ length: count }, (_, index) => index)
  return [0, Math.floor((count - 1) / 2), count - 1]
}
