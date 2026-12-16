import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Loader2, MapPin, ShoppingBag } from 'lucide-react';
import { storeShowcase } from '../api';
import type { PublicShowcase, ShowcaseCardItem } from '../types';
import { useAuth } from '../context/AuthContext';
import { useFormat } from '../i18n/format';
import { saveStoreSlug } from '../utils/storeAttribution';
import { saveReturnTo } from '../utils/returnTo';
import AuthShell from '../components/layout/AuthShell';
import GoogleSignIn from '../components/auth/GoogleSignIn';

/**
 * Passaggio dalla vetrina a CardExchange: /vetrina/:slug/prenota/:cardId (senza carta: la scheda del negozio).
 * Conta il clic, lega un'eventuale iscrizione al negozio (fonte "vetrina") e, dopo l'accesso, riporta alla prenotazione.
 */
export default function ShowcaseReservePage() {
  const { t } = useTranslation('showcase');
  const { slug = '', cardId } = useParams<{ slug: string; cardId?: string }>();
  const { isAuthenticated, isLoading } = useAuth();
  const navigate = useNavigate();
  const { euro } = useFormat();
  const [data, setData] = useState<PublicShowcase | null | undefined>(undefined);
  const [target, setTarget] = useState<string | null>(null);

  useEffect(() => {
    storeShowcase.publicView(slug, false).then(({ data }) => {
      setData(data);
      if (cardId) storeShowcase.click(slug).catch(() => {});
      let path: string;
      if (data.kind === 'store' && data.storeId) {
        path = cardId ? `/stores/${data.storeId}?prenota=${encodeURIComponent(cardId)}&vetrina=1` : `/stores/${data.storeId}`;
        if (data.storeSlug) saveStoreSlug(data.storeSlug, 'showcase');
      } else {
        path = `/v/${data.slug}`;
      }
      saveReturnTo(path);
      setTarget(path);
    }).catch(() => setData(null));
  }, [slug, cardId]);

  useEffect(() => {
    if (!isLoading && isAuthenticated && target) navigate(target, { replace: true });
  }, [isLoading, isAuthenticated, target, navigate]);

  if (data === undefined || (isAuthenticated && target)) {
    return <div className="min-h-screen flex items-center justify-center bg-surface-dark"><Loader2 className="animate-spin text-primary" /></div>;
  }
  if (data === null) {
    return (
      <AuthShell subtitle={t('public.notFound')}>
        <Link to="/" className="block w-full py-3 rounded-xl bg-primary text-on-primary font-semibold text-center">{t('public.discover')}</Link>
      </AuthShell>
    );
  }

  const card: ShowcaseCardItem | undefined = data.cards.find((c) => String(c.id) === cardId);
  return (
    <AuthShell subtitle={cardId ? t('gate.subtitleCard') : t('gate.subtitle')}>
      <div className="space-y-4">
        {card && (
          <div className="flex gap-3 p-3 rounded-xl bg-surface-dark">
            {card.imageUrl && <img src={card.imageUrl} alt="" className="w-14 h-[78px] rounded-lg object-cover" />}
            <div className="min-w-0">
              <p className="text-sm font-semibold text-text">{card.name}</p>
              <p className="text-xs text-text-muted">{card.setName}</p>
              {card.priceEur != null && <p className="text-sm font-bold text-accent">{euro(card.priceEur)}</p>}
            </div>
          </div>
        )}
        <p className="text-sm text-text-secondary flex items-start gap-1.5">
          <MapPin size={15} className="mt-0.5 shrink-0 text-primary" />
          <span>{data.kind === 'store' ? t('gate.store', { store: data.storeName, city: data.storeCity }) : t('gate.seller', { username: data.sellerUsername })}</span>
        </p>
        <p className="text-sm text-text">{t('gate.why')}</p>
        <Link to="/register" className="flex items-center justify-center gap-2 w-full py-3 rounded-xl bg-primary text-on-primary font-semibold">
          <ShoppingBag size={16} /> {t('gate.register')}
        </Link>
        <GoogleSignIn />
        <p className="text-center text-sm text-text-secondary">
          {t('gate.haveAccount')} <Link to="/login" className="text-primary font-semibold hover:underline">{t('gate.login')}</Link>
        </p>
        <Link to={`/vetrina/${data.slug}`} className="block text-center text-xs text-text-muted hover:underline">{t('gate.back')}</Link>
      </div>
    </AuthShell>
  );
}
