import { useEffect, useRef, useState } from 'react';
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import {
  BarChart3,
  Inbox,
  Layers,
  LogOut,
  Menu,
  Moon,
  Plus,
  Search,
  ShieldCheck,
  Sun,
  Users,
  X,
} from 'lucide-react';
import { useAuth } from '../contexts/AuthContext';
import { useTheme } from '../contexts/ThemeContext';
import { useSignalR } from '../contexts/SignalRContext';
import { cn } from '../lib/utils';
import { InitialsAvatar } from './ui/Primitives';
import { InfoTip } from './ui/InfoTip';
import { RelayLogo } from './ui/RelayLogo';
import { NewTicketModal } from './NewTicketModal';

interface NavItem {
  to: string;
  label: string;
  icon: typeof Inbox;
  end?: boolean;
  staffOnly?: boolean;
}

const NAV_ITEMS: NavItem[] = [
  { to: '/inbox', label: 'Inbox', icon: Inbox },
  { to: '/tickets', label: 'All Tickets', icon: Layers, end: true },
  { to: '/dashboard', label: 'Dashboard', icon: BarChart3, staffOnly: true },
  { to: '/team', label: 'Team', icon: Users, staffOnly: true },
  { to: '/sla-policies', label: 'SLA Policies', icon: ShieldCheck },
];

function getPageTitle(pathname: string): string {
  if (pathname.startsWith('/inbox')) return 'Inbox';
  if (pathname.startsWith('/tickets/')) return 'Ticket';
  if (pathname.startsWith('/tickets')) return 'All Tickets';
  if (pathname.startsWith('/dashboard')) return 'Dashboard';
  if (pathname.startsWith('/team')) return 'Team';
  if (pathname.startsWith('/sla-policies')) return 'SLA Policies';
  return 'Workspace';
}

export function AppShell() {
  const { user, logout } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const { status: realtimeStatus } = useSignalR();
  const location = useLocation();
  const navigate = useNavigate();

  const [mobileOpen, setMobileOpen] = useState(false);
  const [newTicketOpen, setNewTicketOpen] = useState(false);
  const [searchValue, setSearchValue] = useState('');
  const searchRef = useRef<HTMLInputElement>(null);

  const isStaff = user?.role === 'Admin' || user?.role === 'Agent';
  const visibleNav = NAV_ITEMS.filter((item) => !item.staffOnly || isStaff);

  useEffect(() => {
    setMobileOpen(false);
  }, [location.pathname]);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      const target = e.target as HTMLElement | null;
      const isEditing =
        target &&
        (target.tagName === 'INPUT' ||
          target.tagName === 'TEXTAREA' ||
          target.tagName === 'SELECT' ||
          target.isContentEditable);

      if (e.key === '/' && !isEditing && !e.ctrlKey && !e.metaKey && !e.altKey) {
        e.preventDefault();
        searchRef.current?.focus();
      }
      if (e.key === 'Escape' && mobileOpen) {
        setMobileOpen(false);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [mobileOpen]);

  const handleGlobalSearch = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = searchValue.trim();
    navigate(trimmed ? `/tickets?search=${encodeURIComponent(trimmed)}` : '/tickets');
  };

  const sidebarContent = (
    <div className="flex h-full flex-col bg-[#FAFAFA] dark:bg-[#0D0D0D] border-r border-[#E5E7EB] dark:border-[#242424]">
      {/* Brand / Org */}
      <div className="h-12 px-3.5 flex items-center justify-between border-b border-[#E5E7EB] dark:border-[#242424]">
        <div className="flex items-center gap-2 min-w-0">
          <RelayLogo className="h-6 w-6" />
          <div className="min-w-0">
            <p className="text-[13px] font-semibold leading-tight text-[#111827] dark:text-[#F5F5F5] truncate">
              {user?.organizationName ?? 'Relay'}
            </p>
            <p className="text-[11px] leading-tight text-[#6B7280] dark:text-[#737373] truncate">
              Relay · {user?.role}
            </p>
          </div>
        </div>
        <button
          type="button"
          onClick={() => setMobileOpen(false)}
          className="lg:hidden p-1 rounded-md text-[#6B7280] hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
          aria-label="Close navigation"
        >
          <X className="h-4 w-4" strokeWidth={1.5} />
        </button>
      </div>

      {/* Navigation */}
      <nav className="flex-1 px-2.5 py-3 space-y-0.5 overflow-y-auto" aria-label="Main navigation">
        {visibleNav.map((item) => {
          const Icon = item.icon;
          return (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              className={({ isActive }) =>
                cn(
                  'flex items-center gap-2.5 px-2.5 h-8 rounded-md text-[13px] font-medium transition-colors duration-150',
                  isActive
                    ? 'bg-[#FFFFFF] dark:bg-[#171717] text-[#111827] dark:text-[#F5F5F5] border border-[#E5E7EB] dark:border-[#2A2A2A]'
                    : 'text-[#4B5563] dark:text-[#A3A3A3] border border-transparent hover:bg-[#F3F4F6] dark:hover:bg-[#171717] hover:text-[#111827] dark:hover:text-[#F5F5F5]',
                )
              }
            >
              <Icon className="h-4 w-4 shrink-0" strokeWidth={1.5} />
              <span className="truncate">{item.label}</span>
            </NavLink>
          );
        })}
      </nav>

      {/* Footer Controls */}
      <div className="p-2.5 border-t border-[#E5E7EB] dark:border-[#242424] space-y-2">
        <div className="flex items-center justify-between px-2 py-1 text-[11px] text-[#6B7280] dark:text-[#737373]">
          <span className="inline-flex items-center gap-1.5">
            <span
              className={cn(
                'h-1.5 w-1.5 rounded-full',
                realtimeStatus === 'connected'
                  ? 'bg-emerald-600'
                  : realtimeStatus === 'connecting'
                    ? 'bg-amber-600'
                    : 'bg-neutral-400',
              )}
            />
            {realtimeStatus === 'connected'
              ? 'Live updates on'
              : realtimeStatus === 'connecting'
                ? 'Connecting...'
                : 'Realtime offline'}
            <InfoTip
              title="Real-time sync"
              text="Powered by SignalR. New tickets, replies, viewer presence, typing indicators, and SLA breach alerts update live without refreshing."
              placement="right"
            />
          </span>
          <button
            type="button"
            onClick={toggleTheme}
            className="p-1 rounded-md hover:bg-[#F3F4F6] dark:hover:bg-[#171717] text-[#4B5563] dark:text-[#A3A3A3] transition-colors"
            title={theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
            aria-label="Toggle color theme"
          >
            {theme === 'dark' ? (
              <Sun className="h-3.5 w-3.5" strokeWidth={1.5} />
            ) : (
              <Moon className="h-3.5 w-3.5" strokeWidth={1.5} />
            )}
          </button>
        </div>

        <div className="flex items-center justify-between gap-2 px-2 py-1.5 rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111]">
          <div className="flex items-center gap-2 min-w-0">
            <InitialsAvatar name={user?.fullName ?? 'U'} size="sm" />
            <div className="min-w-0">
              <p className="text-[12px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate leading-tight">
                {user?.fullName}
              </p>
              <p className="text-[11px] text-[#6B7280] dark:text-[#737373] truncate leading-tight">
                {user?.email}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={() => void logout()}
            className="p-1 rounded-md text-[#6B7280] hover:text-red-600 hover:bg-[#F3F4F6] dark:hover:bg-[#171717] transition-colors shrink-0"
            title="Sign out"
            aria-label="Sign out"
          >
            <LogOut className="h-3.5 w-3.5" strokeWidth={1.5} />
          </button>
        </div>
      </div>
    </div>
  );

  return (
    <div className="h-full flex bg-[#FAFAFA] dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5]">
      {/* Desktop Sidebar */}
      <aside className="hidden lg:block w-[220px] shrink-0 h-full">{sidebarContent}</aside>

      {/* Mobile Drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-40 flex lg:hidden">
          <div className="fixed inset-0 bg-black/40" onClick={() => setMobileOpen(false)} />
          <aside className="relative w-[220px] max-w-[80vw] h-full z-50">{sidebarContent}</aside>
        </div>
      )}

      {/* Main Column */}
      <div className="flex-1 min-w-0 flex flex-col h-full">
        {/* Top Bar (48px) */}
        <header className="h-12 shrink-0 px-4 flex items-center justify-between gap-3 border-b border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111]">
          <div className="flex items-center gap-2.5 min-w-0">
            <button
              type="button"
              onClick={() => setMobileOpen(true)}
              className="lg:hidden p-1.5 -ml-1 rounded-md text-[#4B5563] dark:text-[#A3A3A3] hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
              aria-label="Open navigation"
            >
              <Menu className="h-4 w-4" strokeWidth={1.5} />
            </button>
            <h1 className="text-[14px] font-semibold tracking-tight text-[#111827] dark:text-[#F5F5F5] truncate">
              {getPageTitle(location.pathname)}
            </h1>
          </div>

          <div className="flex items-center gap-2.5">
            <form onSubmit={handleGlobalSearch} className="hidden sm:flex items-center relative">
              <Search className="h-3.5 w-3.5 text-[#6B7280] dark:text-[#737373] absolute left-2.5 pointer-events-none" strokeWidth={1.5} />
              <input
                ref={searchRef}
                type="search"
                value={searchValue}
                onChange={(e) => setSearchValue(e.target.value)}
                placeholder="Search tickets..."
                className="h-8 w-52 md:w-64 pl-8 pr-7 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] placeholder:text-[#9CA3AF] dark:placeholder:text-[#525252] focus:border-[#2563EB] focus:outline-none focus:bg-white dark:focus:bg-[#111111] transition-colors"
              />
              <kbd className="absolute right-2 px-1 py-0.5 text-[10px] font-mono text-[#6B7280] dark:text-[#737373] border border-[#E5E7EB] dark:border-[#2A2A2A] rounded bg-white dark:bg-[#171717] pointer-events-none">
                /
              </kbd>
            </form>

            <button
              type="button"
              onClick={() => setNewTicketOpen(true)}
              className="inline-flex items-center gap-1.5 h-8 px-3 rounded-md text-[12px] font-medium bg-[#111827] text-white hover:bg-[#1F2937] dark:bg-[#F5F5F5] dark:text-[#0A0A0A] dark:hover:bg-[#E5E5E5] transition-colors whitespace-nowrap"
            >
              <Plus className="h-3.5 w-3.5" strokeWidth={1.75} />
              <span>New Ticket</span>
            </button>
          </div>
        </header>

        {/* Scrollable Content */}
        <main className="flex-1 min-h-0 overflow-y-auto">
          <Outlet />
        </main>
      </div>

      <NewTicketModal
        open={newTicketOpen}
        onClose={() => setNewTicketOpen(false)}
        onCreated={(ticket) => navigate(`/tickets/${ticket.id}`)}
      />
    </div>
  );
}
