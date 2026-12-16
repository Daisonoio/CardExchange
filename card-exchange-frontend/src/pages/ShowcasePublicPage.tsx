import { useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { BellRing, Loader2, MapPin, ShoppingBag, Store as StoreIcon } from 'lucide-react';
import { storeShowcase } from '../api';
import type { PublicShowcase } from '../types';
import { conditionLabel } from '../types';
import { useAuth } from '../context/AuthContext';
import { useFormat } from '../i18n/format';
import BrandLogo from '../components/brand/BrandLogo';
import LegalLinks from '../components/layout/LegalLinks';
import PriceNotice from '../components/legal/PriceNotice';

/**
 * Vetrina pubblica di un negozio (o di un venditore): /vetrina/:slug, senza accesso.
 * "Prenota e ritira" porta alla prenotazione su CardExchange passando da /vetrina/:slug/prenota/:cardId.
 * ?anteprima=1: anteprima del titolare, non conta come visualizzazione.
 */
export default function ShowcasePublicPage() {
  const { t } = useTranslation('showcase');
  const { slug = '' } = useParams<{ slug: string }>();
  const [params] = useSearchParams();
  const preview = params.get('anteprima') === '1';
  const { isAuthenticated } = useAuth();
  const { euro } = useFormat();
  const [data, setData] = useState<PublicShowcase | null | undefined>(undefined);

  useEffect(() => {
    storeShowcase.publicView(slug, !preview).then(({ data }) => setData(data)).catch(() => setData(null));
  }, [slug, preview]);

  return (
    <div className="min-h-screen" style={{ background: 'radial-gradient(120% 60% at 50% 0%, #1b2d52 0%, #0b1424 60%)' }}>
      <header className="max-w-5xl mx-auto px-4 py-4 flex items-center justify-between gap-3">
        <Link to="/" aria-label="CardExchange"><BrandLogo layout="horizontal" theme="dark" height={34} title="" /></Link>
        {!isAuthenticated && (
          <div className="flex items-center gap-3 text-sm font-semibold">
            <Link to="/login" className="text-white/80 hover:text-white">{t('public.login')}</Link>
            <Link to="/register" className="px-3 py-1.5 rounded-full bg-primary text-on-primary">{t('public.register')}</Link>
          </div>
        )}
      </header>

      <main className="max-w-5xl mx-auto px-4 pb-12">
        {data === undefined && <div className="flex justify-center py-20"><Loader2 className="animate-spin text-primary" /></div>}
        {data === null && (
          <div className="py-20 text-center text-white/80">
            <p className="text-lg font-semibold">{t('public.notFound')}</p>
            <Link to="/" className="mt-3 inline-block text-primary font-semibold">{t('public.discover')}</Link>
          </div>
        )}
        {data && (
          <>
            {preview && <p className="mb-3 text-xs px-3 py-2 rounded-xl bg-amber-400/15 text-amber-300">{t('public.preview')}</p>}
            <section className="mb-5">
              <p className="text-xs uppercase tracking-wide text-primary font-semibold flex items-center gap-1.5">
                <StoreIcon size={14} /> {data.kind === 'store' ? t('public.storeShowcase') : t('public.sellerShowcase')}
              </p>
              <h1 className="mt-1 text-2xl font-bold text-white">{data.displayName}</h1>
              {data.storeCity && (
                <p className="text-sm text-white/70 flex items-center gap-1"><MapPin size={14} /> {data.storeName === data.displayName ? data.storeCity : `${data.storeName} · ${data.storeCity}`}</p>
              )}
              {data.sellerUsername && <p className="text-sm text-white/70">@{data.sellerUsername}</p>}
              {data.bio && <p className="mt-2 text-sm text-white/80 whitespace-pre-line max-w-2xl">{data.bio}</p>}
              {data.kind === 'store' && <p className="mt-3 text-sm text-white/80 max-w-2xl">{t('public.how')}</p>}
            </section>

            {data.showsLatest && data.cards.length > 0 && <p className="mb-2 text-xs text-white/60">{t('public.latest')}</p>}
            {data.cards.length === 0
              ? <p className="py-10 text-center text-white/70">{t('public.empty')}</p>
              : (
                <ul className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-5 gap-3">
                  {data.cards.map((c) => {
                    const target = data.kind === 'store' && data.acceptsReservations
                      ? `/vetrina/${data.slug}/prenota/${c.id}`
                      : `/vetrina/${data.slug}/prenota`;
                    return (
                      <li key={c.id}>
                        <Link to={target} className="h-full flex flex-col p-2 rounded-2xl bg-surface-card border border-border hover:border-primary/50">
                          {c.imageUrl
                            ? <img src={c.imageUrl} alt="" loading="lazy" className="w-full aspect-[63/88] object-cover rounded-xl bg-surface-dark" />
                            : <div className="w-full aspect-[63/88] rounded-xl bg-surface-dark" />}
                          <p className="mt-2 text-sm font-semibold text-text line-clamp-1">{c.name}</p>
                          <p className="text-[11px] text-text-muted line-clamp-1">{[c.setName, conditionLabel(c.condition), c.language?.toUpperCase()].filter(Boolean).join(' · ')}</p>
                          {c.priceEur != null && <p className="text-sm font-bold text-accent mt-0.5">{euro(c.priceEur)}</p>}
                          <span className="mt-auto pt-2">
                            <span className="flex items-center justify-center gap-1.5 py-1.5 rounded-full bg-primary text-on-primary text-xs font-semibold">
                              <ShoppingBag size={13} /> {data.kind === 'store' && data.acceptsReservations ? t('public.reserve') : t('public.view')}
                            </span>
                          </span>
                        </Link>
                      </li>
                    );
                  })}
                </ul>
              )}

            {data.kind === 'store' && <div className="mt-5"><PriceNotice /></div>}

            <div className="mt-5 flex flex-wrap gap-3 text-sm">
              <Link to={`/vetrina/${data.slug}/prenota`} className="px-4 py-2 rounded-xl bg-surface-card border border-border text-text font-semibold hover:border-primary/50">
                {data.kind === 'store' ? t('public.allCards', { count: data.totalAvailable }) : t('public.sellerAll', { count: data.totalAvailable })}
              </Link>
              {data.kind === 'store' && (
                <Link to={`/vetrina/${data.slug}/prenota`} className="px-4 py-2 rounded-xl bg-surface-card border border-border text-text font-semibold hover:border-primary/50 inline-flex items-center gap-1.5">
                  <BellRing size={15} className="text-primary" /> {t('public.notify')}
                </Link>
              )}
            </div>
            <p className="mt-6 text-xs text-white/50">{t('public.footer')}</p>
          </>
        )}
        <LegalLinks light />
      </main>
    </div>
  );
}
