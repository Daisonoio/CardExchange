import { useState } from 'react';
import { NavLink, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Compass, Library, Heart, Sparkles, ArrowLeftRight,
  UserCircle, LogOut, Bell, MessageSquare, MapPinned, Radio, Store,
} from 'lucide-react';
import { useMyStoreId } from '../../hooks/useMyStore';
import { useAuth } from '../../context/AuthContext';
import { useRealtime } from '../../context/RealtimeContext';
import NotificationCenter from '../notifications/NotificationCenter';
import BrandLogo from '../brand/BrandLogo';

const NAV_ITEMS = [
  { to: '/explore', icon: Compass, label: 'topBar.explore' },
  { to: '/collection', icon: Library, label: 'topBar.collection' },
  { to: '/wishlist', icon: Heart, label: 'topBar.wishlist' },
  { to: '/matchmaking', icon: Sparkles, label: 'topBar.matchmaking' },
  { to: '/local', icon: MapPinned, label: 'topBar.local' },
  { to: '/trades', icon: ArrowLeftRight, label: 'topBar.trades' },
  { to: '/profile', icon: UserCircle, label: 'topBar.profile' },
];

export default function TopBar() {
  const { t } = useTranslation('layout');
  const { user, logout } = useAuth();
  const { chatUnread, notifUnread, setNotifUnread } = useRealtime();
  const navigate = useNavigate();
  const [showNotif, setShowNotif] = useState(false);
  // Per i negozi "Match" diventa il collegamento alla scheda del proprio negozio (da lì statistiche, ordini, domanda locale)
  const myStoreId = useMyStoreId();
  const navItems = NAV_ITEMS.map((item) => item.to === '/matchmaking' && myStoreId
    ? { to: `/stores/${myStoreId}`, icon: Store, label: 'topBar.myStore' }
    : item);

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  return (
    <>
      <header className="hidden md:flex sticky top-0 z-50 items-center border-b border-border h-16" style={{ background: '#0e1830' }}>
        <div className="max-w-7xl mx-auto px-4 flex items-center justify-between w-full">
          <NavLink to="/home" className="flex items-center shrink-0" aria-label="CardExchange">
            <BrandLogo layout="horizontal" theme="dark" height={40} title="" />
          </NavLink>

          <nav className="flex items-center gap-1">
            {navItems.map(({ to, icon: Icon, label }) => (
              <NavLink
                key={to}
                to={to}
                className={({ isActive }) =>
                  `flex items-center gap-2 px-3 py-2 rounded-lg text-sm font-medium transition-colors ${
                    isActive
                      ? 'bg-primary/15 text-primary'
                      : 'text-white/60 hover:bg-white/10 hover:text-white'
                  }`
                }
              >
                <Icon size={18} />
                <span>{t(label)}</span>
              </NavLink>
            ))}
          </nav>

          <div className="flex items-center gap-1 shrink-0">
            {/* Seguiti e "Sono qui" */}
            <NavLink
              to="/following"
              className={({ isActive }) =>
                `relative p-2 rounded-lg transition-colors ${
                  isActive ? 'bg-primary/15 text-primary' : 'text-white/60 hover:bg-white/10 hover:text-white'
                }`
              }
              title={t('mobileHeader.following')}
              aria-label={t('mobileHeader.following')}
            >
              <Radio size={20} />
            </NavLink>

            {/* Chat icon */}
            <NavLink
              to="/chat"
              className={({ isActive }) =>
                `relative p-2 rounded-lg transition-colors ${
                  isActive
                    ? 'bg-primary/15 text-primary'
                    : 'text-white/60 hover:bg-white/10 hover:text-white'
                }`
              }
              title={t('topBar.chat')}
            >
              <MessageSquare size={20} />
              {chatUnread > 0 && (
                <span className="absolute -top-0.5 -right-0.5 min-w-[16px] h-4 bg-secondary text-on-primary text-[9px] font-bold rounded-full flex items-center justify-center px-1">
                  {chatUnread > 99 ? '99+' : chatUnread}
                </span>
              )}
            </NavLink>

            {/* Notifications bell */}
            <button
              onClick={() => setShowNotif((v) => !v)}
              className="relative p-2 rounded-lg text-white/60 hover:bg-white/10 hover:text-white transition-colors"
              title={t('topBar.notifications')}
            >
              <Bell size={20} />
              {notifUnread > 0 && (
                <span className="absolute -top-0.5 -right-0.5 min-w-[16px] h-4 bg-red-500 text-white text-[9px] font-bold rounded-full flex items-center justify-center px-1">
                  {notifUnread > 99 ? '99+' : notifUnread}
                </span>
              )}
            </button>

            {/* User + logout */}
            {user && (
              <span className="text-sm text-white/60 px-2">
                {user.username}
              </span>
            )}
            <button
              onClick={handleLogout}
              className="p-2 rounded-lg text-white/60 hover:text-white hover:bg-white/10 transition-colors"
              title={t('topBar.logout')}
            >
              <LogOut size={18} />
            </button>
          </div>
        </div>
      </header>

      {/* Desktop notification panel */}
      <NotificationCenter
        open={showNotif}
        onClose={() => setShowNotif(false)}
        onUnreadCountChange={setNotifUnread}
        variant="panel"
      />
    </>
  );
}
