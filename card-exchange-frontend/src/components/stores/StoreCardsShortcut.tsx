import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ChevronRight, Heart, ShoppingBag } from 'lucide-react';
import { reservations } from '../../api';

/**
 * In cima alla scheda del negozio: quante carte ha e quante di quelle che cerchi (wishlist).
 * Un tocco porta alla collezione del negozio, già filtrata se ci sono carte che cerchi.
 */
export default function StoreCardsShortcut({ storeId, onOpen }: { storeId: number; onOpen: (wantedOnly: boolean) => void }) {
  const { t } = useTranslation('reservations');
  const [counts, setCounts] = useState<{ all: number; wanted: number } | null>(null);

  useEffect(() => {
    let cancelled = false;
    reservations.storeCards(storeId, { page: 1, pageSize: 1 })
      .then(({ data }) => { if (!cancelled) setCounts({ all: data.allCount, wanted: data.wantedCount }); })
      .catch(() => { if (!cancelled) setCounts(null); });
    return () => { cancelled = true; };
  }, [storeId]);

  if (!counts || counts.all === 0) return null;

  return (
    <div className="space-y-2">
      {counts.wanted > 0 && (
        <button type="button" onClick={() => onOpen(true)}
          className="w-full flex items-center gap-3 p-3 rounded-xl bg-primary/10 border border-primary/40 text-left hover:bg-primary/15">
          <span className="w-9 h-9 rounded-full bg-primary text-on-primary flex items-center justify-center shrink-0"><Heart size={17} className="fill-current" /></span>
          <span className="flex-1 min-w-0">
            <strong className="block text-sm text-text">{t('shortcut.wanted', { count: counts.wanted })}</strong>
            <span className="block text-xs text-text-secondary">{t('shortcut.wantedHint')}</span>
          </span>
          <ChevronRight size={18} className="text-primary shrink-0" />
        </button>
      )}
      <button type="button" onClick={() => onOpen(false)}
        className="w-full flex items-center gap-3 p-3 rounded-xl bg-surface-card border border-border text-left hover:border-primary/40">
        <ShoppingBag size={18} className="text-primary shrink-0" />
        <span className="flex-1 text-sm font-semibold text-text">{t('shortcut.all', { count: counts.all })}</span>
        <ChevronRight size={18} className="text-text-muted shrink-0" />
      </button>
    </div>
  );
}
