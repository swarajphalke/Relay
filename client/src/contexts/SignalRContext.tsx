import {
  createContext,
  useContext,
  useEffect,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { useNavigate } from 'react-router-dom';
import { useAuth } from './AuthContext';
import { getAccessToken, getApiUrl } from '../lib/api';
import type { SlaBreachEvent } from '../types/api';

interface SignalRContextValue {
  connection: HubConnection | null;
  status: 'connected' | 'connecting' | 'disconnected';
}

const SignalRContext = createContext<SignalRContextValue>({
  connection: null,
  status: 'disconnected',
});

export function SignalRProvider({ children }: { children: ReactNode }) {
  const { isAuthenticated, user } = useAuth();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [status, setStatus] = useState<'connected' | 'connecting' | 'disconnected'>('disconnected');
  const [connection, setConnection] = useState<HubConnection | null>(null);
  const connectionRef = useRef<HubConnection | null>(null);

  useEffect(() => {
    if (!isAuthenticated || !user) {
      if (connectionRef.current) {
        void connectionRef.current.stop();
        connectionRef.current = null;
      }
      setConnection(null);
      setStatus('disconnected');
      return;
    }

    const hub = new HubConnectionBuilder()
      .withUrl(getApiUrl('/hubs/tickets'), {
        accessTokenFactory: () => getAccessToken() ?? '',
        withCredentials: true,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    hub.onreconnecting(() => setStatus('connecting'));
    hub.onreconnected(() => setStatus('connected'));
    hub.onclose(() => setStatus('disconnected'));

    hub.on('TicketCreated', () => {
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
    });

    hub.on('TicketSummaryUpdated', (payload: { id: string }) => {
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
      void queryClient.invalidateQueries({ queryKey: ['ticket', payload.id] });
    });

    hub.on('SlaBreached', (event: SlaBreachEvent) => {
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
      void queryClient.invalidateQueries({ queryKey: ['ticket', event.ticketId] });

      toast.error(`SLA breached · ${event.ticketNumber}`, {
        description: event.title,
        action: {
          label: 'View',
          onClick: () => navigate(`/tickets/${event.ticketId}`),
        },
      });
    });

    connectionRef.current = hub;
    setConnection(hub);
    setStatus('connecting');

    let cancelled = false;
    hub
      .start()
      .then(() => {
        if (!cancelled && hub.state === HubConnectionState.Connected) {
          setStatus('connected');
        }
      })
      .catch(() => {
        if (!cancelled) setStatus('disconnected');
      });

    return () => {
      cancelled = true;
      setConnection(null);
      setStatus('disconnected');
      void hub.stop();
    };
  }, [isAuthenticated, user?.id, queryClient, navigate]);

  return (
    <SignalRContext.Provider value={{ connection, status }}>
      {children}
    </SignalRContext.Provider>
  );
}

export function useSignalR(): SignalRContextValue {
  return useContext(SignalRContext);
}
