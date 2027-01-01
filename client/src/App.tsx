import { Navigate, Route, Routes } from 'react-router-dom';
import { useAuth } from './contexts/AuthContext';
import { AppShell } from './components/AppShell';
import { AuthPage } from './pages/AuthPage';
import { TicketsPage } from './pages/TicketsPage';
import { TicketDetailPage } from './pages/TicketDetailPage';
import { DashboardPage } from './pages/DashboardPage';
import { TeamPage } from './pages/TeamPage';
import { SlaPoliciesPage } from './pages/SlaPoliciesPage';

function LoadingScreen() {
  return (
    <div className="h-full flex items-center justify-center bg-[#FAFAFA] dark:bg-[#0A0A0A]">
      <div className="flex items-center gap-2.5 text-[13px] text-[#6B7280] dark:text-[#737373]">
        <span className="h-2 w-2 rounded-full bg-[#2563EB] animate-pulse" />
        Loading Relay...
      </div>
    </div>
  );
}

function ProtectedRoute({ children, staffOnly = false }: { children: React.ReactNode; staffOnly?: boolean }) {
  const { isAuthenticated, isLoading, user } = useAuth();
  if (isLoading) return <LoadingScreen />;
  if (!isAuthenticated) return <Navigate to="/login" replace />;
  if (staffOnly && user?.role === 'Customer') return <Navigate to="/inbox" replace />;
  return <>{children}</>;
}

export function App() {
  const { isAuthenticated, isLoading } = useAuth();

  if (isLoading) return <LoadingScreen />;

  return (
    <Routes>
      <Route
        path="/login"
        element={isAuthenticated ? <Navigate to="/inbox" replace /> : <AuthPage />}
      />

      <Route
        path="/"
        element={
          <ProtectedRoute>
            <AppShell />
          </ProtectedRoute>
        }
      >
        <Route index element={<Navigate to="/inbox" replace />} />
        <Route path="inbox" element={<TicketsPage mode="inbox" />} />
        <Route path="tickets" element={<TicketsPage mode="all" />} />
        <Route path="tickets/:id" element={<TicketDetailPage />} />
        <Route
          path="dashboard"
          element={
            <ProtectedRoute staffOnly>
              <DashboardPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="team"
          element={
            <ProtectedRoute staffOnly>
              <TeamPage />
            </ProtectedRoute>
          }
        />
        <Route path="sla-policies" element={<SlaPoliciesPage />} />
      </Route>

      <Route path="*" element={<Navigate to={isAuthenticated ? '/inbox' : '/login'} replace />} />
    </Routes>
  );
}

export default App;
