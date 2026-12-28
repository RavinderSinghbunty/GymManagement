import { useEffect, useState } from 'react'
import { getMemberAchievements, type MemberAchievement, type MemberAchievements } from '@/api/engagement'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/feedback'

export function MemberAchievementsPage() {
  const [data, setData] = useState<MemberAchievements | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function load() {
    setError(null)
    try {
      setData(await getMemberAchievements())
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Achievements could not be loaded.')
    }
  }

  useEffect(() => {
    void load()
  }, [])

  if (error && !data) {
    return (
      <div className="space-y-3">
        <ErrorState message={error} />
        <Button type="button" onClick={() => void load()}>
          Retry
        </Button>
      </div>
    )
  }

  if (!data) return <LoadingState message="Loading achievements..." />

  return (
    <div className="space-y-4">
      <h2 className="text-lg font-semibold">Visit achievements</h2>
      <Card>
        <CardHeader>
          <CardTitle>Achievements</CardTitle>
          <CardDescription>Badges are awarded from your recorded gym visits.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          {data.earned.length === 0 && <EmptyState message="No achievements earned yet. Your first visit will unlock the first badge." />}
          {data.earned.map((achievement) => (
            <AchievementCard key={achievement.code} achievement={achievement} />
          ))}
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Upcoming milestones</CardTitle>
        </CardHeader>
        <CardContent className="space-y-3">
          {data.upcoming.length === 0 && <p className="text-sm text-muted-foreground">All current milestones are complete.</p>}
          {data.upcoming.map((achievement) => (
            <AchievementCard key={achievement.code} achievement={achievement} />
          ))}
        </CardContent>
      </Card>
    </div>
  )
}

function AchievementCard({ achievement }: { achievement: MemberAchievement }) {
  return (
    <div className={`rounded-xl border px-3 py-3 ${achievement.earned ? 'border-primary/50 bg-primary/10' : 'border-border'}`}>
      <div className="flex items-center justify-between gap-2">
        <p className="font-medium">{achievement.name}</p>
        <span className={`text-xs ${achievement.earned ? 'text-primary' : 'text-muted-foreground'}`}>
          {achievement.earned ? 'Earned' : 'Upcoming'}
        </span>
      </div>
      <p className="mt-1 text-sm text-muted-foreground">{achievement.description}</p>
      {achievement.earned && achievement.awardedOnDate && (
        <p className="mt-2 text-xs text-muted-foreground">Awarded {achievement.awardedOnDate}</p>
      )}
    </div>
  )
}
