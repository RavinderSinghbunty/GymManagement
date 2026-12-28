import { Link, NavLink, Outlet, useLocation } from 'react-router'
import { CreditCard, Dumbbell, Home, TrendingUp, User } from 'lucide-react'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { Button } from '@/components/ui/button'

const links = [
  { to: '/member/dashboard', label: 'Home', icon: Home },
  { to: '/member/membership', label: 'Plan', icon: CreditCard },
  { to: '/member/workout', label: 'Workout', icon: Dumbbell },
  { to: '/member/progress', label: 'Progress', icon: TrendingUp },
  { to: '/member/profile', label: 'Profile', icon: User },
]

export function MemberLayout() {
  const location = useLocation()
  const checkInScreen = location.pathname === '/member/attendance'

  return (
    <div className="min-h-svh bg-background">
      <header className="sticky top-0 z-30 border-b border-border bg-secondary print:hidden">
        <div className="mx-auto flex max-w-3xl items-center justify-between gap-3 px-4 py-3">
          <div className="flex min-w-0 items-center gap-3">
            <Link to="/member/dashboard" aria-label="Go to Home" className="shrink-0 rounded-md">
              <BrandLogo compact className="h-10 w-auto rounded-md" />
            </Link>
            <div className="hidden min-w-0 sm:block">
              <p className="text-[11px] font-medium tracking-[0.18em] text-primary uppercase">Member</p>
              <p className="truncate text-sm font-semibold">ARYA FITNESS</p>
            </div>
            <h1 className="sr-only">ARYA FITNESS</h1>
          </div>
          {!checkInScreen && (
            <Button asChild size="lg">
              <NavLink to="/member/attendance">Check in</NavLink>
            </Button>
          )}
        </div>
      </header>
      <main className={`mx-auto max-w-3xl px-4 py-5 ${checkInScreen ? 'pb-8' : 'safe-bottom'}`}>
        <Outlet />
      </main>
      {!checkInScreen && (
        <nav className="fixed inset-x-0 bottom-0 z-30 border-t border-border bg-secondary pb-[env(safe-area-inset-bottom)] print:hidden">
          <div className="mx-auto grid max-w-3xl grid-cols-5">
            {links.map((link) => {
              const Icon = link.icon
              return (
                <NavLink
                  key={link.to}
                  to={link.to}
                  className={({ isActive }) =>
                    `flex min-h-14 flex-col items-center justify-center gap-1 px-1 text-xs ${
                      isActive ? 'font-semibold text-primary' : 'text-muted-foreground'
                    }`
                  }
                >
                  <Icon className="size-5" />
                  {link.label}
                </NavLink>
              )
            })}
          </div>
        </nav>
      )}
    </div>
  )
}
