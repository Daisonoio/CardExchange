import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft } from 'lucide-react';
import BrandLogo from '../components/brand/BrandLogo';
import NotificationsGuide from '../components/notifications/NotificationsGuide';
import BackButton from '../components/ui/BackButton';

/** Guida pubblica alle notifiche (anche senza account): i negozi possono condividerne il link. */
export default function NotificationsGuidePage() {
  const { t } = useTranslation('notifications');
  return (
    <div className="min-h-screen bg-surface-dark">
      <header className="bg-surface-card border-b border-border">
        <div className="max-w-2xl mx-auto px-4 h-14 flex items-center justify-between gap-3">
          <BackButton fallback={'/'} className="inline-flex items-center gap-1.5 text-sm font-semibold text-primary">
            <ArrowLeft size={16} /> {t('guide.back')}
          </BackButton>
          <Link to="/" aria-label="CardExchange"><BrandLogo layout="horizontal" theme="dark" height={28} title="" /></Link>
        </div>
      </header>
      <main className="max-w-2xl mx-auto px-4 py-6 space-y-4">
        <h1 className="text-2xl font-extrabold text-text">{t('guide.title')}</h1>
        <NotificationsGuide showAll />
        <Link to="/home" className="inline-block px-4 py-2 rounded-xl bg-primary text-on-primary text-sm font-semibold">{t('guide.openApp')}</Link>
      </main>
    </div>
  );
}
