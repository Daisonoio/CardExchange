import { useState, useCallback, useRef } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Bell, Check, CheckCheck, Trash2, Settings, X } from 'lucide-react';
import { notifications } from '../../api';
import type { Notification } from '../../types';
import { getNotificationConfig } from './notificationRegistry';
import { usePolling } from '../../hooks/usePolling';
import { useSignalR } from '../../hooks/useSignalR';
import NotificationPreferences from './NotificationPreferences';
import BottomSheet from '../ui/BottomSheet';
import { useFormat } from '../../i18n/format';

const POLL_INTERVAL = 10_000;

interface NotificationCenterProps {
  open: boolean;
  onClose: () => void;
  onUnreadCountChange?: (count: number) => void;
  /** 'sheet' (default): mobile bottom-sheet / desktop modal. 'panel': desktop dropdown. */
  variant?: 'sheet' | 'panel';
}

function getNavigationTarget(notification: Notification): string | null {
  const { referenceType, referenceId } = notification;
  if (referenceType === 'PriceSpike') return '/collection';
  if (referenceType === 'Monitoring') return '/admin/monitoring';
  if (referenceType === 'Referral') return '/profile';
  if (referenceType === 'Reservation') return '/reservations';
  if (referenceType === 'BuyOffer' || referenceType === 'BuyOrders') return '/sell';
  if (!referenceId) return null;
  switch (referenceType) {
    case 'TradeOffer': return '/trades';
    case 'Card': return '/collection';
    case 'WishlistItem': return '/wishlist';
    case 'Conversation': return `/chat?conversationId=${referenceId}`;
    case 'Broadcast': return `/live/${referenceId}`;
    case 'Follower': return `/collection/${referenceId}`;
    case 'Store': return `/stores/${referenceId}`;
    case 'StoreReport': return `/stores/${referenceId}/results`;
    case 'StoreTables': return `/stores/${referenceId}/tables`;
    case 'StoreDemand': return `/stores/${referenceId}/demand`;
    case 'StoreShowcase': return `/stores/${referenceId}/vetrina`;
    case 'StoreCollection': return '/collection';
    case 'Event': return `/events/${referenceId}`;
    case 'StoreReservations': return `/stores/${referenceId}/reservations`;
    case 'StoreBuyList': return `/stores/${referenceId}/buylist`;
    case 'StoreEarnings': return `/stores/${referenceId}/earnings`;
    default: return null;
  }
}

export default function NotificationCenter({
  open,
  onClose,
  onUnreadCountChange,
  variant = 'sheet',
}: NotificationCenterProps) {
  const { t } = useTranslation('notifications');
  const { date } = useFormat();
  const navigate = useNavigate();
  const [items, setItems] = useState<Notification[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [showPreferences, setShowPreferences] = useState(false);
  const hasDoneInitialLoad = useRef(false);

  const loadNotifications = useCallback(async () => {
    if (!hasDoneInitialLoad.current) setIsLoading(true);
    try {
      const { data } = await notifications.getAll({ pageSize: 50 });
      const list = data?.notifications ?? (data as any)?.Notifications ?? [];
      setItems(Array.isArray(list) ? list : []);
      const unread = list.filter((n: Notification) => !n.isRead).length;
      onUnreadCountChange?.(unread);
    } catch (err) {
      console.error('Errore caricamento notifiche:', err);
    } finally {
      setIsLoading(false);
      hasDoneInitialLoad.current = true;
    }
  }, [onUnreadCountChange]);

  usePolling(loadNotifications, {
    enabled: open,
    intervalMs: POLL_INTERVAL,
    onVisibilityChange: true,
  });

  useSignalR(open, (incoming: any) => {
    const newNotif: Notification = {
      id: incoming.id ?? incoming.Id,
      type: incoming.type ?? incoming.Type,
      title: incoming.title ?? incoming.Title,
      body: incoming.body ?? incoming.Body,
      isRead: false,
      referenceId: incoming.referenceId ?? incoming.ReferenceId,
      referenceType: incoming.referenceType ?? incoming.ReferenceType,
      createdAt: incoming.createdAt ?? incoming.CreatedAt ?? new Date().toISOString(),
    };
    setItems((prev) => [newNotif, ...prev.filter((n) => n.id !== newNotif.id)]);
    onUnreadCountChange?.(items.filter((n) => !n.isRead).length + 1);
  });

  const handleMarkAsRead = async (id: number) => {
    try {
      await notifications.markAsRead(id);
      setItems((prev) => {
        const updated = prev.map((n) => n.id === id ? { ...n, isRead: true } : n);
        onUnreadCountChange?.(updated.filter((n) => !n.isRead).length);
        return updated;
      });
    } catch { /* errore non bloccante: si riprova al prossimo aggiornamento */ }
  };

  const handleMarkAllRead = async () => {
    try {
      await notifications.markAllAsRead();
      setItems((prev) => prev.map((n) => ({ ...n, isRead: true })));
      onUnreadCountChange?.(0);
    } catch { /* errore non bloccante: si riprova al prossimo aggiornamento */ }
  };

  const handleDelete = async (id: number) => {
    try {
      await notifications.delete(id);
      setItems((prev) => {
        const updated = prev.filter((n) => n.id !== id);
        onUnreadCountChange?.(updated.filter((n) => !n.isRead).length);
        return updated;
      });
    } catch { /* errore non bloccante: si riprova al prossimo aggiornamento */ }
  };

  const handleNotificationClick = async (notification: Notification) => {
    if (!notification.isRead) await handleMarkAsRead(notification.id);
    const target = getNavigationTarget(notification);
    if (target) {
      onClose();
      navigate(target);
    }
  };

  const unreadCount = items.filter((n) => !n.isRead).length;

  const listContent = (
    <div className="space-y-2">
      <div className="flex items-center justify-between mb-2">
        {unreadCount > 0 && (
          <span className="text-xs text-text-muted">{t('center.unread', { count: unreadCount })}</span>
        )}
        <div className="flex items-center gap-2 ml-auto">
          {unreadCount > 0 && (
            <button
              onClick={handleMarkAllRead}
              className="text-xs text-primary font-medium hover:underline flex items-center gap-1"
            >
              <CheckCheck size={12} /> {t('center.markAll')}
            </button>
          )}
          <button
            onClick={() => setShowPreferences(true)}
            className="p-1.5 rounded-lg text-text-muted hover:bg-gray-100 hover:text-text"
            title={t('preferences.title')}
          >
            <Settings size={14} />
          </button>
        </div>
      </div>

      {isLoading ? (
        <div className="space-y-2">
          {[...Array(3)].map((_, i) => (
            <div key={i} className="h-16 bg-gray-100 rounded-xl animate-pulse" />
          ))}
        </div>
      ) : items.length === 0 ? (
        <div className="text-center py-8">
          <Bell size={32} className="mx-auto text-text-muted mb-2" />
          <p className="text-sm text-text-muted">{t('center.empty')}</p>
        </div>
      ) : (
        items.map((notification) => {
          const cfg = getNotificationConfig(notification.type);
          const Icon = cfg.icon;
          const hasTarget = !!getNavigationTarget(notification);

          return (
            <div
              key={notification.id}
              onClick={() => handleNotificationClick(notification)}
              className={`flex items-start gap-3 p-3 rounded-xl border transition-colors ${
                hasTarget ? 'cursor-pointer hover:border-primary/40' : ''
              } ${
                notification.isRead
                  ? 'bg-surface-card border-border/30'
                  : 'bg-blue-50/40 border-primary/20'
              }`}
            >
              <div className={`w-8 h-8 rounded-full flex items-center justify-center shrink-0 ${cfg.color}`}>
                <Icon size={14} />
              </div>
              <div className="flex-1 min-w-0">
                <p className={`text-xs font-semibold truncate ${notification.isRead ? 'text-text-secondary' : 'text-text'}`}>
                  {notification.title}
                </p>
                {notification.body && (
                  <p className="text-[11px] text-text-muted mt-0.5 line-clamp-2">{notification.body}</p>
                )}
                <p className="text-[10px] text-text-muted mt-1">
                  {date(notification.createdAt, {
                    day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit',
                  })}
                </p>
              </div>
              <div className="flex flex-col gap-1 shrink-0" onClick={(e) => e.stopPropagation()}>
                {!notification.isRead && (
                  <button
                    onClick={() => handleMarkAsRead(notification.id)}
                    className="p-1 rounded text-primary hover:bg-primary/10"
                    title={t('center.markRead')}
                  >
                    <Check size={12} />
                  </button>
                )}
                <button
                  onClick={() => handleDelete(notification.id)}
                  className="p-1 rounded text-text-muted hover:bg-red-50 hover:text-red-500"
                  title={t('center.delete')}
                >
                  <Trash2 size={12} />
                </button>
              </div>
            </div>
          );
        })
      )}
    </div>
  );

  return (
    <>
      {variant === 'panel' ? (
        open ? (
          <>
            {/* Invisible overlay to catch outside clicks */}
            <div className="fixed inset-0 z-[59]" onClick={onClose} />
            {/* Dropdown panel */}
            <div
              className="fixed top-16 right-4 w-96 bg-surface-card rounded-2xl shadow-2xl border border-border z-[60] flex flex-col overflow-hidden"
              style={{ maxHeight: 'calc(100vh - 5rem)' }}
              onClick={(e) => e.stopPropagation()}
            >
              <div className="flex items-center justify-between px-4 py-3 border-b border-border/50 shrink-0">
                <h2 className="text-base font-bold text-text">{t('center.title')}</h2>
                <button
                  onClick={onClose}
                  className="w-7 h-7 rounded-full flex items-center justify-center hover:bg-surface-dark transition-colors"
                >
                  <X size={16} className="text-text-muted" />
                </button>
              </div>
              <div className="flex-1 overflow-y-auto p-4">
                {listContent}
              </div>
            </div>
          </>
        ) : null
      ) : (
        <BottomSheet open={open} onClose={onClose} title={t('center.title')}>
          {listContent}
        </BottomSheet>
      )}

      <NotificationPreferences
        open={showPreferences}
        onClose={() => setShowPreferences(false)}
      />
    </>
  );
}
