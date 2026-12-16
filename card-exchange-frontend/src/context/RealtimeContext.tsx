import { createContext, useContext, useState, useEffect, useCallback, useRef } from 'react';
import type { ReactNode } from 'react';
import { HubConnectionBuilder, HubConnection, LogLevel, HttpTransportType } from '@microsoft/signalr';
import { useAuth } from './AuthContext';
import { messages, notifications } from '../api';

interface RealtimeContextValue {
  chatUnread: number;
  notifUnread: number;
  setChatUnread: React.Dispatch<React.SetStateAction<number>>;
  setNotifUnread: React.Dispatch<React.SetStateAction<number>>;
  refreshChatCount: () => Promise<void>;
  refreshNotifCount: () => Promise<void>;
  /** Avvisa (callback) a ogni modifica ai tavoli del negozio; restituisce la funzione per smettere di ascoltare. */
  watchStoreTables: (storeId: number, onChange: () => void) => () => void;
}

const RealtimeContext = createContext<RealtimeContextValue>({
  chatUnread: 0,
  notifUnread: 0,
  setChatUnread: () => {},
  setNotifUnread: () => {},
  refreshChatCount: async () => {},
  refreshNotifCount: async () => {},
  watchStoreTables: () => () => {},
});

export function useRealtime() {
  return useContext(RealtimeContext);
}

const POLL_FALLBACK_MS = 60_000;

export function RealtimeProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const [chatUnread, setChatUnread] = useState(0);
  const [notifUnread, setNotifUnread] = useState(0);
  const notifHubRef = useRef<HubConnection | null>(null);
  const chatHubRef = useRef<HubConnection | null>(null);

  const getToken = useCallback(() => localStorage.getItem('token') || '', []);
  // Pagine dei tavoli aperte: negozio → funzioni da chiamare quando cambia qualcosa
  const tableWatchers = useRef(new Map<number, Set<() => void>>());

  const watchStoreTables = useCallback((storeId: number, onChange: () => void) => {
    const set = tableWatchers.current.get(storeId) ?? new Set<() => void>();
    const first = set.size === 0;
    set.add(onChange);
    tableWatchers.current.set(storeId, set);
    const conn = notifHubRef.current;
    if (first && conn?.state === 'Connected') conn.invoke('WatchStoreTables', storeId).catch(() => {});
    return () => {
      set.delete(onChange);
      if (set.size === 0) {
        tableWatchers.current.delete(storeId);
        const c = notifHubRef.current;
        if (c?.state === 'Connected') c.invoke('UnwatchStoreTables', storeId).catch(() => {});
      }
    };
  }, []);

  const refreshChatCount = useCallback(async () => {
    try {
      const { data } = await messages.getUnreadCount();
      setChatUnread(data?.unreadCount ?? 0);
    } catch { /* errore non bloccante: si riprova al prossimo aggiornamento */ }
  }, []);

  const refreshNotifCount = useCallback(async () => {
    try {
      const { data } = await notifications.getUnreadCount();
      setNotifUnread(data?.unreadCount ?? (data as any)?.UnreadCount ?? 0);
    } catch { /* errore non bloccante: si riprova al prossimo aggiornamento */ }
  }, []);

  // Initial fetch + slow polling fallback
  useEffect(() => {
    if (!user) {
      setChatUnread(0);
      setNotifUnread(0);
      return;
    }
    refreshChatCount();
    refreshNotifCount();
    const id = setInterval(() => {
      refreshChatCount();
      refreshNotifCount();
    }, POLL_FALLBACK_MS);
    return () => clearInterval(id);
  }, [user, refreshChatCount, refreshNotifCount]);

  // Notification hub — real-time
  useEffect(() => {
    if (!user) return;
    const baseUrl = import.meta.env.VITE_API_URL || '';
    const conn = new HubConnectionBuilder()
      .withUrl(`${baseUrl}/hubs/notifications`, {
        accessTokenFactory: () => getToken(),
        transport: HttpTransportType.WebSockets | HttpTransportType.ServerSentEvents | HttpTransportType.LongPolling,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Critical) // gli errori di avvio sono già gestiti sotto (con ripiego sul polling)
      .build();

    conn.on('ReceiveNotification', () => {
      refreshNotifCount();
    });

    conn.on('StoreTablesChanged', (storeId: number) => {
      tableWatchers.current.get(storeId)?.forEach((f) => f());
    });

    // Dopo la connessione (o una riconnessione) si torna ad ascoltare i tavoli delle pagine aperte
    const rewatch = () => {
      tableWatchers.current.forEach((_, storeId) => { conn.invoke('WatchStoreTables', storeId).catch(() => {}); });
    };

    conn.onreconnected(() => {
      refreshNotifCount();
      refreshChatCount();
      rewatch();
      tableWatchers.current.forEach((fs) => fs.forEach((f) => f()));
    });

    conn.start().then(rewatch).catch((err) =>
      console.warn('Notification hub failed, falling back to polling:', err)
    );
    notifHubRef.current = conn;

    return () => {
      conn.stop().catch(() => {});
      notifHubRef.current = null;
    };
  }, [user, getToken, refreshNotifCount, refreshChatCount]);

  // Chat hub — real-time badge updates
  useEffect(() => {
    if (!user) return;
    const baseUrl = import.meta.env.VITE_API_URL || '';
    const conn = new HubConnectionBuilder()
      .withUrl(`${baseUrl}/hubs/chat`, {
        accessTokenFactory: () => getToken(),
        transport: HttpTransportType.WebSockets | HttpTransportType.ServerSentEvents | HttpTransportType.LongPolling,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Critical) // gli errori di avvio sono già gestiti sotto (con ripiego sul polling)
      .build();

    conn.on('NewMessageAlert', () => {
      refreshChatCount();
    });

    conn.on('ReceiveMessage', () => {
      refreshChatCount();
    });

    conn.on('MessagesRead', () => {
      refreshChatCount();
    });

    conn.onreconnected(() => {
      refreshChatCount();
    });

    conn.start().catch((err) =>
      console.warn('Chat hub failed, falling back to polling:', err)
    );
    chatHubRef.current = conn;

    return () => {
      conn.stop().catch(() => {});
      chatHubRef.current = null;
    };
  }, [user, getToken, refreshChatCount]);

  return (
    <RealtimeContext.Provider
      value={{
        chatUnread,
        notifUnread,
        setChatUnread,
        setNotifUnread,
        refreshChatCount,
        refreshNotifCount,
        watchStoreTables,
      }}
    >
      {children}
    </RealtimeContext.Provider>
  );
}
