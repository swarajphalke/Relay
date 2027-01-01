import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Moon, Sun } from 'lucide-react';
import { toast } from 'sonner';
import { useAuth } from '../contexts/AuthContext';
import { useTheme } from '../contexts/ThemeContext';
import { extractApiError, cn } from '../lib/utils';
import { InfoTip } from '../components/ui/InfoTip';
import { RelayLogo } from '../components/ui/RelayLogo';

const loginSchema = z.object({
  email: z.string().email('Enter a valid email address'),
  password: z.string().min(1, 'Password is required'),
});

const registerSchema = z.object({
  organizationName: z.string().min(2, 'Workspace name must be at least 2 characters').max(120),
  fullName: z.string().min(2, 'Full name is required').max(120),
  email: z.string().email('Enter a valid email address'),
  password: z
    .string()
    .min(8, 'Password must be at least 8 characters')
    .regex(/[A-Z]/, 'Must include an uppercase letter')
    .regex(/[a-z]/, 'Must include a lowercase letter')
    .regex(/[0-9]/, 'Must include a number'),
});

type LoginValues = z.infer<typeof loginSchema>;
type RegisterValues = z.infer<typeof registerSchema>;

interface DemoGroup {
  org: string;
  accounts: Array<{ label: string; email: string }>;
}

const DEMO_GROUPS: DemoGroup[] = [
  {
    org: 'Acme Cloud',
    accounts: [
      { label: 'Admin', email: 'admin@acme.demo' },
      { label: 'Agent', email: 'agent@acme.demo' },
      { label: 'Customer', email: 'customer@acme.demo' },
    ],
  },
  {
    org: 'Northstar Logistics',
    accounts: [
      { label: 'Admin', email: 'admin@northstar.demo' },
      { label: 'Agent', email: 'agent@northstar.demo' },
      { label: 'Customer', email: 'customer@northstar.demo' },
    ],
  },
];

export function AuthPage() {
  const { login, register: registerWorkspace } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const navigate = useNavigate();

  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [busyEmail, setBusyEmail] = useState<string | null>(null);

  const loginForm = useForm<LoginValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  const registerForm = useForm<RegisterValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: { organizationName: '', fullName: '', email: '', password: '' },
  });

  const handleLogin = async (values: LoginValues) => {
    try {
      await login(values);
      navigate('/inbox', { replace: true });
    } catch (err) {
      toast.error(extractApiError(err).message);
    }
  };

  const handleRegister = async (values: RegisterValues) => {
    try {
      await registerWorkspace(values);
      toast.success('Workspace created');
      navigate('/inbox', { replace: true });
    } catch (err) {
      toast.error(extractApiError(err).message);
    }
  };

  const handleDemoLogin = async (email: string) => {
    setBusyEmail(email);
    try {
      await login({ email, password: 'Password123!' });
      navigate('/inbox', { replace: true });
    } catch (err) {
      toast.error(extractApiError(err).message);
    } finally {
      setBusyEmail(null);
    }
  };

  return (
    <div className="min-h-full auth-grid-bg flex flex-col items-center justify-center px-4 py-10 relative">
      <button
        type="button"
        onClick={toggleTheme}
        className="absolute top-4 right-4 h-8 w-8 rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] flex items-center justify-center text-[#4B5563] dark:text-[#A3A3A3] hover:bg-[#F3F4F6] dark:hover:bg-[#171717] transition-colors"
        aria-label="Toggle color theme"
      >
        {theme === 'dark' ? <Sun className="h-4 w-4" strokeWidth={1.5} /> : <Moon className="h-4 w-4" strokeWidth={1.5} />}
      </button>

      <div className="w-full max-w-[390px]">
        {/* Header */}
        <div className="mb-6 text-center">
          <RelayLogo className="h-10 w-10 mx-auto mb-3" />
          <h1 className="text-[18px] font-semibold tracking-tight text-[#111827] dark:text-[#F5F5F5]">
            Relay
          </h1>
          <p className="mt-1 text-[13px] text-[#6B7280] dark:text-[#737373]">
            Multi-tenant helpdesk &amp; SLA management workspace
          </p>
        </div>

        {/* Auth Card */}
        <div className="rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] p-6">
          <div className="flex items-center gap-1.5 mb-5">
            <div className="flex-1 flex rounded-md p-0.5 bg-[#F3F4F6] dark:bg-[#171717] border border-[#E5E7EB] dark:border-[#242424]">
              <button
                type="button"
                onClick={() => setMode('login')}
                className={cn(
                  'flex-1 h-7 text-[12px] font-medium rounded-[5px] transition-colors',
                  mode === 'login'
                    ? 'bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] border border-[#E5E7EB] dark:border-[#2A2A2A]'
                    : 'text-[#6B7280] dark:text-[#737373] border border-transparent',
                )}
              >
                Sign in
              </button>
              <button
                type="button"
                onClick={() => setMode('register')}
                className={cn(
                  'flex-1 h-7 text-[12px] font-medium rounded-[5px] transition-colors',
                  mode === 'register'
                    ? 'bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] border border-[#E5E7EB] dark:border-[#2A2A2A]'
                    : 'text-[#6B7280] dark:text-[#737373] border border-transparent',
                )}
              >
                Create workspace
              </button>
            </div>
            <InfoTip
              title="New isolated workspace"
              text="Create workspace sets up a brand-new company with default SLA rules and makes you its Admin. You can invite Agents and Customers afterwards."
              placement="left"
            />
          </div>

          {mode === 'login' ? (
            <form onSubmit={loginForm.handleSubmit(handleLogin)} className="space-y-3.5">
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Email
                </label>
                <input
                  type="email"
                  autoComplete="email"
                  placeholder="name@company.com"
                  {...loginForm.register('email')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] placeholder:text-[#9CA3AF] focus:border-[#2563EB] focus:outline-none"
                />
                {loginForm.formState.errors.email && (
                  <p className="mt-1 text-[12px] text-red-600">{loginForm.formState.errors.email.message}</p>
                )}
              </div>

              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Password
                </label>
                <input
                  type="password"
                  autoComplete="current-password"
                  placeholder="••••••••"
                  {...loginForm.register('password')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] placeholder:text-[#9CA3AF] focus:border-[#2563EB] focus:outline-none"
                />
                {loginForm.formState.errors.password && (
                  <p className="mt-1 text-[12px] text-red-600">{loginForm.formState.errors.password.message}</p>
                )}
              </div>

              <button
                type="submit"
                disabled={loginForm.formState.isSubmitting || busyEmail !== null}
                className="w-full h-9 rounded-md text-[13px] font-medium bg-[#111827] text-white hover:bg-[#1F2937] dark:bg-[#F5F5F5] dark:text-[#0A0A0A] dark:hover:bg-[#E5E5E5] disabled:opacity-50 transition-colors"
              >
                {loginForm.formState.isSubmitting ? 'Signing in...' : 'Sign in'}
              </button>
            </form>
          ) : (
            <form onSubmit={registerForm.handleSubmit(handleRegister)} className="space-y-3">
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Workspace name
                </label>
                <input
                  type="text"
                  placeholder="Sahyadri Tech"
                  {...registerForm.register('organizationName')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
                />
                {registerForm.formState.errors.organizationName && (
                  <p className="mt-1 text-[12px] text-red-600">{registerForm.formState.errors.organizationName.message}</p>
                )}
              </div>
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Full name
                </label>
                <input
                  type="text"
                  placeholder="Aarav Sharma"
                  {...registerForm.register('fullName')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
                />
                {registerForm.formState.errors.fullName && (
                  <p className="mt-1 text-[12px] text-red-600">{registerForm.formState.errors.fullName.message}</p>
                )}
              </div>
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Work email
                </label>
                <input
                  type="email"
                  placeholder="aarav@sahyadri.in"
                  {...registerForm.register('email')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
                />
                {registerForm.formState.errors.email && (
                  <p className="mt-1 text-[12px] text-red-600">{registerForm.formState.errors.email.message}</p>
                )}
              </div>
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Password
                </label>
                <input
                  type="password"
                  placeholder="Min 8 chars, upper, lower & number"
                  {...registerForm.register('password')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
                />
                {registerForm.formState.errors.password && (
                  <p className="mt-1 text-[12px] text-red-600">{registerForm.formState.errors.password.message}</p>
                )}
              </div>
              <button
                type="submit"
                disabled={registerForm.formState.isSubmitting}
                className="w-full h-9 rounded-md text-[13px] font-medium bg-[#111827] text-white hover:bg-[#1F2937] dark:bg-[#F5F5F5] dark:text-[#0A0A0A] dark:hover:bg-[#E5E5E5] disabled:opacity-50 transition-colors"
              >
                {registerForm.formState.isSubmitting ? 'Creating...' : 'Create workspace'}
              </button>
            </form>
          )}

          {/* One-click Demo Access */}
          {mode === 'login' && (
            <div className="mt-5 pt-4 border-t border-[#E5E7EB] dark:border-[#242424] space-y-3">
              <div className="flex items-center justify-between">
                <span className="inline-flex items-center gap-1.5 text-[11px] font-medium uppercase tracking-wider text-[#6B7280] dark:text-[#737373]">
                  Demo Workspaces
                  <InfoTip
                    variant="help"
                    title="Multi-tenant isolation"
                    text="Acme Cloud and Northstar Logistics are completely separate organizations. Switch between them to confirm zero data crosses over."
                    placement="top"
                  />
                </span>
                <span className="font-mono text-[10px] text-[#6B7280] dark:text-[#737373]">
                  Password123!
                </span>
              </div>

              {DEMO_GROUPS.map((group) => (
                <div key={group.org} className="space-y-1.5">
                  <p className="text-[12px] font-medium text-[#374151] dark:text-[#D4D4D4]">
                    {group.org}
                  </p>
                  <div className="grid grid-cols-3 gap-1.5">
                    {group.accounts.map((acc) => (
                      <button
                        key={acc.email}
                        type="button"
                        disabled={busyEmail !== null}
                        onClick={() => void handleDemoLogin(acc.email)}
                        className="h-8 rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#171717] text-[12px] font-medium text-[#374151] dark:text-[#D4D4D4] hover:border-[#2563EB] hover:text-[#2563EB] dark:hover:border-[#2563EB] dark:hover:text-blue-400 disabled:opacity-50 transition-colors"
                      >
                        {busyEmail === acc.email ? '...' : acc.label}
                      </button>
                    ))}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
