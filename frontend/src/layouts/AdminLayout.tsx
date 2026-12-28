import { useState } from 'react'
import { Link, NavLink, Outlet, useNavigate } from 'react-router'
import {
  CalendarCheck,
  CreditCard,
  LayoutDashboard,
  LogOut,
  Menu,
  MoreHorizontal,
  PanelLeftClose,
  PanelLeftOpen,
  Settings,
  TabletSmartphone,
  Users,
  Wallet,
  BarChart3,
  Trophy,
  Dumbbell,
  ClipboardList,
  UserRoundCheck,
  X,
} from 'lucide-react'
import { useAuth } from '@/auth/AuthContext'
import { BrandLogo } from '@/components/brand/BrandLogo'
import { Button } from '@/components/ui/button'

const links = [
  { to: '/admin', label: 'Dashboard', icon: LayoutDashboard },
  { to: '/admin/members', label: 'Members', icon: Users },
  { to: '/admin/plans', label: 'Membership Plans', icon: CreditCard },
  { to: '/admin/payments', label: 'Payments', icon: Wallet },
  { to: '/admin/reports', label: 'Reports', icon: BarChart3 },
  { to: '/admin/attendance', label: 'Attendance', icon: CalendarCheck },
  { to: '/admin/kiosks', label: 'Attendance Kiosks', icon: TabletSmartphone },
  { to: '/admin/engagement', label: 'Member Activity', icon: Trophy },
  { to: '/admin/exercises', label: 'Exercise Library', icon: Dumbbell },
  { to: '/admin/workout-plans', label: 'Workout Plans', icon: ClipboardList },
  { to: '/admin/workout-assignments', label: 'Member Assignments', icon: UserRoundCheck },
  { to: '/admin/workout-consistency', label: 'Workout Consistency', icon: Trophy },
  { to: '/admin/attendance/qr', label: 'Settings', icon: Settings },
]

const bottomLinks = [
  { to: '/admin', label: 'Home', icon: LayoutDashboard },
  { to: '/admin/members', label: 'Members', icon: Users },
  { to: '/admin/payments', label: 'Pay', icon: Wallet },
  { to: '/admin/attendance', label: 'Attend', icon: CalendarCheck },
]

export function AdminLayout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [collapsed, setCollapsed] = useState(false)
  const [mobileOpen, setMobileOpen] = useState(false)

  async function onLogout() {
    await logout()
    navigate('/admin/login')
  }

  const sidebar = (
    <div className="flex h-full min-h-full flex-col">
      <div className={`flex items-center gap-3 px-4 py-5 ${collapsed ? 'justify-center' : ''}`}>
        <Link to="/admin" aria-label="Go to Home" className="rounded-md" onClick={() => setMobileOpen(false)}>
          <BrandLogo compact className={collapsed ? 'h-9 w-auto rounded-md' : 'h-12 w-auto rounded-md'} />
        </Link>
        {!collapsed && (
          <p className="text-[11px] font-medium tracking-[0.18em] text-primary uppercase">Admin</p>
        )}
      </div>
      <nav className="flex flex-1 flex-col gap-1 px-3">
        {links.map((link) => {
          const Icon = link.icon
          return (
            <NavLink
              key={link.to}
              to={link.to}
              end={link.to === '/admin' || link.to === '/admin/attendance'}
              onClick={() => setMobileOpen(false)}
              className={({ isActive }) =>
                `flex min-h-12 items-center gap-3 rounded-xl px-3 py-2 text-sm ${
                  isActive
                    ? 'bg-primary font-semibold text-primary-foreground'
                    : 'text-sidebar-foreground/80 hover:bg-sidebar-accent hover:text-sidebar-foreground'
                } ${collapsed ? 'justify-center' : ''}`
              }
            >
              <Icon className="size-5 shrink-0" />
              {!collapsed && <span>{link.label}</span>}
            </NavLink>
          )
        })}
      </nav>
      <div className="border-t border-sidebar-border p-3">
        {!collapsed && (
          <div className="mb-3 rounded-xl bg-sidebar-accent px-3 py-2">
            <p className="text-xs text-muted-foreground">Signed in</p>
            <p className="truncate text-sm font-medium">{user?.userName}</p>
          </div>
        )}
        <Button type="button" variant="outline" className="w-full" onClick={() => void onLogout()}>
          <LogOut className="size-4" />
          {!collapsed && 'Logout'}
        </Button>
      </div>
    </div>
  )

  return (
    <div className="min-h-svh bg-background lg:grid" style={{ gridTemplateColumns: collapsed ? '88px 1fr' : '260px 1fr' }}>
      <aside className="hidden border-r border-sidebar-border bg-sidebar text-sidebar-foreground print:hidden lg:block">
        {sidebar}
      </aside>
      {mobileOpen && (
        <div className="fixed inset-0 z-50 lg:hidden print:hidden">
          <button type="button" className="absolute inset-0 bg-black/60" aria-label="Close navigation" onClick={() => setMobileOpen(false)} />
          <aside className="relative z-10 flex h-full w-[min(20rem,88vw)] flex-col overflow-hidden border-r border-sidebar-border bg-sidebar text-sidebar-foreground">
            <div className="flex justify-end p-3">
              <Button type="button" variant="ghost" size="icon" onClick={() => setMobileOpen(false)} aria-label="Close menu">
                <X className="size-5" />
              </Button>
            </div>
            <div className="min-h-0 flex-1 overflow-y-auto">{sidebar}</div>
          </aside>
        </div>
      )}
      <div className="min-w-0">
        <header className="sticky top-0 z-30 flex items-center justify-between border-b border-border bg-secondary px-4 py-3 print:hidden lg:px-8">
          <div className="flex items-center gap-2">
            <Button type="button" variant="outline" size="icon" className="lg:hidden" onClick={() => setMobileOpen(true)} aria-label="Open menu">
              <Menu className="size-5" />
            </Button>
            <Button
              type="button"
              variant="ghost"
              size="icon"
              className="hidden lg:inline-flex"
              onClick={() => setCollapsed((current) => !current)}
              aria-label={collapsed ? 'Expand navigation' : 'Collapse navigation'}
            >
              {collapsed ? <PanelLeftOpen className="size-4" /> : <PanelLeftClose className="size-4" />}
            </Button>
            <Link to="/admin" aria-label="Go to Home" className="rounded-md lg:hidden">
              <BrandLogo compact className="h-8 w-auto rounded-md" />
            </Link>
            <p className="hidden text-sm text-muted-foreground lg:block">{user?.userName}</p>
          </div>
          <p className="text-sm text-muted-foreground lg:hidden">{user?.userName}</p>
        </header>
        <main className="safe-bottom px-4 py-5 lg:px-8 lg:pb-8">
          <Outlet />
        </main>
      </div>
      <nav className="fixed inset-x-0 bottom-0 z-30 border-t border-border bg-secondary pb-[env(safe-area-inset-bottom)] print:hidden lg:hidden">
        <div className="grid grid-cols-5">
          {bottomLinks.map((link) => {
            const Icon = link.icon
            return (
              <NavLink
                key={link.to}
                to={link.to}
                end={link.to === '/admin' || link.to === '/admin/attendance'}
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
          <button
            type="button"
            className="flex min-h-14 flex-col items-center justify-center gap-1 px-1 text-xs text-muted-foreground"
            onClick={() => setMobileOpen(true)}
            aria-label="Open more admin sections"
          >
            <MoreHorizontal className="size-5" />
            More
          </button>
        </div>
      </nav>
    </div>
  )
}
