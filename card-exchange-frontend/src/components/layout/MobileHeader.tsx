import { useState, useEffect } from 'react';
import { useLocation, NavLink, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Menu, X, Bell, MessageSquare, Sparkles, Radio,
  ArrowLeftRight, LogOut, MapPinned, Store,
} from 'lucide-react';
import { useMyStoreId } from '../../hooks/useMyStore';
import { useAuth } from '../../context/AuthContext';
import { useRealtime } from '../../context/RealtimeContext';
import NotificationCenter from '../notifications/NotificationCenter';
import BrandLogo from '../brand/BrandLogo';

// Chiavi del namespace "layout"
const PAGE_TITLES: Record<string, string> = {
  '/home': 'pageTitles.home',
  '/explore': 'pageTitles.explore',
  '/collection': 'pageTitles.collection',
  '/wishlist': 'pageTitles.wishlist',
  '/profile': 'pageTitles.profile',
  '/trades': 'pageTitles.trades',
  '/matchmaking': 'pageTitles.matchmaking',
  '/chat': 'pageTitles.chat',
  '/local': 'pageTitles.local',
  '/profile/edit': 'pageTitles.editProfile',
  '/following': 'pageTitles.following',
  '/live/new': 'pageTitles.liveNew',
};

const SIDEBAR_LINKS = [
  { to: '/trades', icon: ArrowLeftRight, label: 'mobileHeader.trades' },
  { to: '/matchmaking', icon: Sparkles, label: 'mobileHeader.matchmaking' },
  { to: '/chat', icon: MessageSquare, label: 'mobileHeader.chat' },
  { to: '/local', icon: MapPinned, label: 'mobileHeader.local' },
  { to: '/following', icon: Radio, label: 'mobileHeader.following' },
];

export default function MobileHeader() {
  const { t } = useTranslation('layout');
  const { user, logout } = useAuth();
  const { chatUnread, notifUnread, setNotifUnread } = useRealtime();
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [showNotif, setShowNotif] = useState(false);
  const location = useLocation();
  const navigate = useNavigate();
  // Per i negozi "Match" diventa il collegamento alla scheda del proprio negozio (da lì statistiche, ordini, domanda locale)
  const myStoreId = useMyStoreId();
  const sidebarLinks = SIDEBAR_LINKS.map((item) => item.to === '/matchmaking' && myStoreId
    ? { to: `/stores/${myStoreId}`, icon: Store, label: 'mobileHeader.myStore' }
    : item);

  useEffect(() => {
    setDrawerOpen(false);
  }, [location.pathname]);

  const titleKey = PAGE_TITLES[location.pathname];
  const title = titleKey ? t(titleKey) : 'CardExchange';
  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  return (
    <>
      {/* Header bar */}
      <header
        className="fixed top-0 left-0 right-0 z-50 h-14 flex items-center justify-between px-4 md:hidden"
        style={{ background: '#0e1830', borderBottom: '1px solid #1e2b46' }}
      >
        {/* Hamburger with badge */}
        <button
          onClick={() => setDrawerOpen(true)}
          className="w-9 h-9 flex items-center justify-center rounded-lg text-text relative"
          aria-label={t('mobileHeader.menu')}
        >
          <Menu size={22} />
          {chatUnread > 0 && (
            <span
              className="absolute -top-0.5 -right-0.5 min-w-[16px] h-4 text-white text-[9px] font-bold rounded-full flex items-center justify-center px-1"
              style={{ background: '#ff5a5f' }}
            >
              {chatUnread > 99 ? '99+' : chatUnread}
            </span>
          )}
        </button>

        <div className="flex items-center gap-2 font-bold text-lg text-text">
          {titleKey && location.pathname !== '/home' ? (
            <>
              <BrandLogo layout="mark" theme="dark" height={32} title="" />
              <span>{title}</span>
            </>
          ) : (
            // Home e pagine senza titolo: logo completo
            <BrandLogo layout="horizontal" theme="dark" height={36} />
          )}
        </div>

        <button
          onClick={() => setShowNotif(true)}
          className="w-9 h-9 flex items-center justify-center rounded-lg relative"
          style={{ color: '#eaf0fa' }}
          aria-label={t('mobileHeader.notifications')}
        >
          <Bell size={20} />
          {notifUnread > 0 && (
            <span
              className="absolute -top-0.5 -right-0.5 min-w-[16px] h-4 text-white text-[9px] font-bold rounded-full flex items-center justify-center px-1"
              style={{ background: '#ff5a5f' }}
            >
              {notifUnread > 99 ? '99+' : notifUnread}
            </span>
          )}
        </button>
      </header>

      {/* Overlay */}
      {drawerOpen && (
        <div
          className="fixed inset-0 z-50 bg-black/40 md:hidden"
          onClick={() => setDrawerOpen(false)}
        />
      )}

      {/* Sidebar drawer */}
      <aside
        className="fixed top-0 left-0 h-full w-72 z-50 flex flex-col md:hidden transition-transform duration-300"
        style={{
          background: '#0e1830',
          borderRight: '1px solid #1e2b46',
          transform: drawerOpen ? 'translateX(0)' : 'translateX(-100%)',
        }}
      >
        {/* Drawer header */}
        <div className="flex items-center justify-between px-5 pt-10 pb-6 border-b border-white/10">
          <BrandLogo layout="horizontal" theme="dark" height={36} />
          <button
            onClick={() => setDrawerOpen(false)}
            className="text-white/60 hover:text-white transition-colors"
          >
            <X size={20} />
          </button>
        </div>

        {/* User info */}
        {user && (
          <div className="px-5 py-4 border-b border-white/10">
            <div className="w-12 h-12 rounded-full flex items-center justify-center mb-2 text-sm font-bold" style={{ background: '#f5b82e', color: '#1b1405' }}>
              {user.firstName?.[0]}{user.lastName?.[0]}
            </div>
            <p className="text-white font-semibold">{user.firstName} {user.lastName}</p>
            <p className="text-white/50 text-sm">@{user.username}</p>
          </div>
        )}

        {/* Nav links */}
        <nav className="flex-1 px-3 py-4 space-y-1 overflow-y-auto">
          {sidebarLinks.map(({ to, icon: Icon, label }) => (
            <NavLink
              key={to}
              to={to}
              className={({ isActive }) =>
                `flex items-center gap-3 px-4 py-3 rounded-xl text-sm font-medium transition-colors ${
                  isActive
                    ? 'bg-primary/15 text-primary'
                    : 'text-white/60 hover:bg-white/10 hover:text-white'
                }`
              }
            >
              <Icon size={18} />
              <span>{t(label)}</span>
              {to === '/chat' && chatUnread > 0 && (
                <span className="ml-auto min-w-[20px] h-5 bg-secondary text-on-primary text-[10px] font-bold rounded-full flex items-center justify-center px-1">
                  {chatUnread}
                </span>
              )}
            </NavLink>
          ))}
        </nav>

        {/* Logout */}
        <div className="px-3 pb-6 border-t border-white/10 pt-4">
          <button
            onClick={handleLogout}
            className="flex items-center gap-3 px-4 py-3 rounded-xl text-sm font-medium text-white/60 hover:text-white hover:bg-white/10 transition-colors w-full"
          >
            <LogOut size={18} />
            <span>{t('mobileHeader.logout')}</span>
          </button>
        </div>
      </aside>

      <NotificationCenter
        open={showNotif}
        onClose={() => setShowNotif(false)}
        onUnreadCountChange={setNotifUnread}
      />
    </>
  );
}
