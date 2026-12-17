import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { useEntitlements } from '../hooks/useEntitlements';
import {
  Star, ArrowLeftRight, MessageCircle, MapPin, LogOut,
  ChevronRight, Pencil, Library, Heart, Trophy, Ban, ShieldCheck, Crown, Receipt, BarChart3, Search, Sparkles, QrCode, Activity, Gauge, ShoppingBag, Tag, Stamp, Megaphone, Store, Users, TrendingUp, Scale, Dices, } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import ReviewsSheet from '../components/users/ReviewsSheet';
import BlockedUsersSheet from '../components/users/BlockedUsersSheet';
import { hasPermission, hasRole } from '../utils/permissions';
import PushToggle from '../components/notifications/PushToggle';
import { HomeStoreCard } from '../components/stores/HomeStore';
import LanguageSwitcher from '../components/ui/LanguageSwitcher';
import InviteCard from '../components/users/InviteCard';
import { useMyStoreId } from '../hooks/useMyStore';

export default function ProfilePage() {
  const { t } = useTranslation('profile');
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const [showReviews, setShowReviews] = useState(false);
  const [showBlocked, setShowBlocked] = useState(false);
  const { paidPlans, has } = useEntitlements();
  // Titolare di un negozio verificato: accesso diretto alla sua scheda
  const myStoreId = useMyStoreId();

  if (!user) return null;

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  const initials = `${user.firstName?.[0] ?? ''}${user.lastName?.[0] ?? ''}`.toUpperCase();

  type MenuItem = { label: string; icon: typeof Star; to: string | null; action?: () => void };
  const isAdmin = hasRole('Admin', 'SuperAdmin');
  // Voci raggruppate per obiettivo: un gruppo vuoto non si mostra
  const menuGroups: { title: string; items: MenuItem[] }[] = [
    {
      title: t('menuGroups.cards'),
      items: [
        { label: t('menu.myCards'), icon: Library, to: '/collection' },
        { label: t('menu.wishlist'), icon: Heart, to: '/wishlist' },
        ...(paidPlans || has('Statistics') ? [{ label: t('menu.stats'), icon: BarChart3, to: '/stats' }] : []),
        ...(paidPlans || has('AdvancedSearch') ? [{ label: t('menu.advancedSearch'), icon: Search, to: '/search' }] : []),
      ],
    },
    {
      title: t('menuGroups.stores'),
      items: [
        { label: t('menu.myTrades'), icon: ArrowLeftRight, to: '/trades' },
        { label: t('reservations:menu'), icon: ShoppingBag, to: '/reservations' },
        { label: t('tables:mine.menu'), icon: Dices, to: '/tables' },
        { label: t('loyalty:menu'), icon: Stamp, to: '/loyalty' },
        { label: t('buylist:menu'), icon: Tag, to: '/sell' },
      ],
    },
    {
      title: t('menuGroups.business'),
      items: [
        ...(myStoreId ? [{ label: t('menu.myStore'), icon: Store, to: `/stores/${myStoreId}` }] : []),
        // Vetrina: solo per il profilo Venditore (o con i piani accesi, dove si può acquistare)
        ...(paidPlans || has('SellerShowcase') ? [{ label: t('showcase:menu'), icon: Store, to: '/showcase' }] : []),
        ...(paidPlans ? [{ label: t('promotions:menu'), icon: Megaphone, to: '/promotions' }] : []),
        ...(paidPlans ? [{ label: t('menu.myPlan'), icon: Crown, to: '/premium' }] : []),
      ],
    },
    {
      title: t('menuGroups.profile'),
      items: [
        { label: t('menu.results'), icon: TrendingUp, to: '/results' },
        { label: t('menu.editProfile'), icon: Pencil, to: '/profile/edit' },
        { label: t('qr:me.menu'), icon: QrCode, to: '/qr/me' },
        { label: t('menu.reviews'), icon: Trophy, to: null, action: () => setShowReviews(true) },
        { label: t('menu.blockedUsers'), icon: Ban, to: null, action: () => setShowBlocked(true) },
        { label: t('legal:account.menu'), icon: ShieldCheck, to: '/profile/privacy' },
        { label: t('menu.newDesignPreview'), icon: Sparkles, to: '/preview' },
      ],
    },
    {
      title: t('menuGroups.admin'),
      items: [
        ...(hasPermission('ADMIN.REPORTS.MANAGE') ? [{ label: t('menu.moderation'), icon: ShieldCheck, to: '/moderation' }] : []),
        ...(isAdmin ? [
          { label: t('admin:users.menu'), icon: Users, to: '/admin/users' },
          { label: t('admin:features.menu'), icon: Gauge, to: '/admin/features' },
          { label: t('admin:metrics.menu'), icon: Gauge, to: '/admin/metrics' },
          { label: t('admin:legal.menu'), icon: Scale, to: '/admin/legal' },
          { label: t('admin:monitoring.menu'), icon: Activity, to: '/admin/monitoring' },
          { label: t('menu.subscriptions'), icon: Receipt, to: '/admin/billing' },
          { label: t('promotions:admin.menu'), icon: Megaphone, to: '/admin/sponsors' },
        ] : []),
      ],
    },
  ].filter((g) => g.items.length > 0);

  return (
    <div className="max-w-lg mx-auto">
      {/* User identity */}
      <div className="flex items-center gap-4 mb-6 px-1">
        <div
          className="w-16 h-16 rounded-full flex items-center justify-center shrink-0 text-xl font-bold overflow-hidden"
          style={{ background: '#1b2a45', color: '#f5b82e', boxShadow: '0 0 0 2px #f5b82e' }}
        >
          {user.avatarUrl ? (
            <img src={user.avatarUrl} alt={user.username} className="w-full h-full object-cover" />
          ) : (
            <span>{initials}</span>
          )}
        </div>
        <div className="min-w-0">
          <h2 className="text-xl font-bold text-text">{user.firstName} {user.lastName}</h2>
          <p className="text-sm text-text-secondary">@{user.username}</p>
          {user.location && (
            <p className="text-xs text-text-muted flex items-center gap-1 mt-0.5">
              <MapPin size={11} />
              {user.location.city}, {user.location.country}
            </p>
          )}
        </div>
      </div>

      {/* Stats row */}
      <div className="grid grid-cols-3 gap-3 mb-6">
        {[
          { icon: Star, value: (user.reputationScore ?? 0).toFixed(1), label: t('stats.reputation'), color: '#f5b82e' },
          { icon: ArrowLeftRight, value: user.totalTradesCompleted ?? 0, label: t('stats.trades'), color: '#9cc2ff' },
          { icon: MessageCircle, value: user.totalReviewsReceived ?? 0, label: t('stats.reviews'), color: '#7fd1a8' },
        ].map(({ icon: Icon, value, label, color }) => (
          <div key={label} className="bg-surface-card rounded-2xl p-3 text-center shadow-sm border border-border/50">
            <div className="flex items-center justify-center gap-1 mb-0.5" style={{ color }}>
              <Icon size={14} />
              <span className="text-lg font-bold text-text">{value}</span>
            </div>
            <p className="text-[11px] text-text-muted">{label}</p>
          </div>
        ))}
      </div>

      <HomeStoreCard />

      {/* Menu: gruppi per obiettivo */}
      {menuGroups.map((group) => (
      <section key={group.title} className="mb-4">
      <h2 className="px-1 mb-1.5 text-xs font-semibold uppercase tracking-wide text-text-muted">{group.title}</h2>
      <div className="bg-surface-card rounded-2xl shadow-sm border border-border/50 overflow-hidden">
        {group.items.map(({ label, icon: Icon, to, action }, idx) => (
          <button
            key={label}
            onClick={() => (action ? action() : to && navigate(to))}
            className={`w-full flex items-center gap-3 px-4 py-3.5 transition-colors text-left hover:bg-surface-dark ${
              idx < group.items.length - 1 ? 'border-b border-border/50' : ''
            }`}
          >
            <span
              className="w-9 h-9 rounded-full border-2 border-border flex items-center justify-center shrink-0"
              style={{ color: '#9cc2ff' }}
            >
              <Icon size={16} />
            </span>
            <span className="flex-1 text-sm font-medium text-text">{label}</span>
            <ChevronRight size={16} className="text-text-muted" />
          </button>
        ))}
      </div>
      </section>
      ))}

      {/* Impostazioni e inviti, dopo le voci del menu */}
      <LanguageSwitcher />
      <PushToggle />
      <InviteCard />

      {/* Logout */}
      <div className="bg-surface-card rounded-2xl shadow-sm border border-border/50 overflow-hidden mb-6">
        <button
          onClick={handleLogout}
          className="w-full flex items-center gap-3 px-4 py-4 hover:bg-red-50 transition-colors text-left"
        >
          <span className="w-9 h-9 rounded-full border-2 border-danger/40 flex items-center justify-center shrink-0 text-danger">
            <LogOut size={16} />
          </span>
          <span className="flex-1 text-sm font-medium text-danger">{t('logout')}</span>
          <ChevronRight size={16} className="text-danger/40" />
        </button>
      </div>
      <ReviewsSheet userId={user.id} open={showReviews} onClose={() => setShowReviews(false)} />
      <BlockedUsersSheet open={showBlocked} onClose={() => setShowBlocked(false)} />
    </div>
  );
}
