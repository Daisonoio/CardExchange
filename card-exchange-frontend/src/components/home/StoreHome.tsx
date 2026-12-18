import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ChevronRight, Compass, Loader2, MapPin, Store as StoreIcon } from 'lucide-react';
import { stores } from '../../api';
import type { Store } from '../../types';
import { useEntitlements } from '../../hooks/useEntitlements';
import StoreOwnerDashboard from '../stores/StoreOwnerDashboard';

/**
 * Home di chi ha un negozio verificato: non le carte della zona (il negozio non scambia con i vicini), ma il suo centro di lavoro.
 * Cosa c'è da fare oggi, l'avvio, il consiglio del momento e gli strumenti per portare clienti, vendere e capire i clienti.
 */
export default function StoreHome({ storeId }: { storeId: number }) {
  const { t } = useTranslation('home');
  const { paidPlans, has } = useEntitlements();
  const [store, setStore] = useState<Store | null>(null);
  const [attributions, setAttributions] = useState<{ total: number; last30Days: number; homeCustomers?: number | null } | null>(null);

  useEffect(() => {
    stores.get(storeId).then(({ data }) => setStore(data)).catch(() => setStore(null));
    stores.attributions(storeId).then(({ data }) => setAttributions(data)).catch(() => setAttributions(null));
  }, [storeId]);

  if (!store) return <div className="flex justify-center py-16"><Loader2 className="animate-spin text-primary" /></div>;

  return (
    <div className="max-w-2xl mx-auto space-y-4 pb-24">
      <Link to={`/stores/${store.id}`} className="flex items-center gap-3 p-4 rounded-2xl bg-surface-card border border-border hover:border-primary/40">
        <span className="w-11 h-11 rounded-xl bg-primary/15 text-primary grid place-items-center shrink-0"><StoreIcon size={22} /></span>
        <span className="min-w-0 flex-1">
          <span className="block text-xs text-text-muted">{t('store.greeting')}</span>
          <strong className="block text-lg text-text truncate">{store.name}</strong>
          <span className="text-xs text-text-secondary flex items-center gap-1"><MapPin size={12} /> {store.city}{store.province ? ` (${store.province})` : ''} · {t('store.openPage')}</span>
        </span>
        <ChevronRight size={18} className="text-text-muted shrink-0" />
      </Link>

      <StoreOwnerDashboard storeId={store.id} isFeatured={!!store.isFeatured} paidPlans={paidPlans} has={has} attributions={attributions} />

      <Link to="/explore" className="flex items-center gap-2 text-xs text-text-muted hover:underline">
        <Compass size={13} /> {t('store.explore')}
      </Link>
    </div>
  );
}
