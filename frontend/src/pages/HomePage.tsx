import { Link } from 'react-router'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { HealthStatusCard } from '@/components/HealthStatusCard'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export function HomePage() {
  return (
    <div className="min-h-svh bg-background">
      <div className="mx-auto flex max-w-4xl flex-col gap-6 px-4 py-10">
        <div className="flex flex-col items-start gap-4">
          <BrandLogo className="h-16 w-auto rounded-lg" />
          <div>
            <p className="text-xs font-medium tracking-[0.22em] text-primary uppercase">Premium fitness club</p>
            <h1 className="mt-2 text-3xl font-semibold tracking-tight">ARYA FITNESS</h1>
            <p className="mt-2 max-w-2xl text-muted-foreground">
              Member check-in and club operations for ARYA FITNESS.
            </p>
          </div>
        </div>
        <div className="grid gap-4 md:grid-cols-2">
          <Card>
            <CardHeader>
              <CardTitle>Member portal</CardTitle>
              <CardDescription>Activate this phone, check in, and view your membership.</CardDescription>
            </CardHeader>
            <CardContent>
              <Button asChild>
                <Link to="/member">Open member portal</Link>
              </Button>
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Admin portal</CardTitle>
              <CardDescription>Manage members, plans, payments, and attendance.</CardDescription>
            </CardHeader>
            <CardContent>
              <Button asChild variant="outline">
                <Link to="/admin/login">Open admin portal</Link>
              </Button>
            </CardContent>
          </Card>
        </div>
        <HealthStatusCard />
      </div>
    </div>
  )
}
