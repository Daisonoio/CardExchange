import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AlertTriangle, CheckCircle2, Heart, Loader2, Search, ShoppingBag } from 'lucide-react';
import { reservations } from '../../api';
import type { Reservation, StoreCardItem } from '../../types';
import { conditionLabel } from '../../types';
import { useFormat } from '../../i18n/format';
import { apiErrorMessage } from '../../utils/apiError';
import BottomSheet from '../ui/BottomSheet';
import Button from '../ui/Button';
import PriceNotice from '../legal/PriceNotice';

/**
 * Carte disponibili nel negozio, con "Prenota e ritira" se il negozio accetta prenotazioni.
 * Filtri "Tutte" / "Che cerchi" (carte nella propria wishlist). Solo le carte del negozio: nessun confronto di prezzo.
 */
export default function StoreCardsSection({ storeId, isOwner, wantedOnly, onWantedOnlyChange, openCardId, fromShowcase = false }: {
  storeId: number;
  isOwner: boolean;
  wantedOnly: boolean;
  onWantedOnlyChange: (v: boolean) => void;
  /** Carta da aprire subito per la prenotazione (arrivo dalla vetrina del negozio) */
  openCardId?: number;
  /** La prenotazione parte dalla vetrina: conta nelle sue statistiche */
  fromShowcase?: boolean;
}) {
  const { t } = useTranslation('reservations');
  const { euro, dateTime } = useFormat();
  const [query, setQuery] = useState('');
  const [items, setItems] = useState<StoreCardItem[] | null>(null);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [accepts, setAccepts] = useState(false);
  const [selected, setSelected] = useState<StoreCardItem | null>(null);
  const [quantity, setQuantity] = useState(1);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState<Reservation | null>(null);
  // La prenotazione vale solo quando il negozio la accetta: si conferma di averlo letto prima di prenotare
  const [understood, setUnderstood] = useState(false);
  const [counts, setCounts] = useState<{ all: number; wanted: number }>({ all: 0, wanted: 0 });

  const load = useCallback((q: string, p: number) => {
    reservations.storeCards(storeId, { q: q || undefined, page: p, wanted: wantedOnly || undefined })
      .then(({ data }) => {
        setAccepts(data.acceptsReservations);
        setTotal(data.total);
        setCounts({ all: data.allCount, wanted: data.wantedCount });
        setItems((prev) => (p === 1 ? data.items : [...(prev ?? []), ...data.items]));
      })
      .catch(() => setItems([]));
  }, [storeId, wantedOnly]);

  useEffect(() => {
    const h = setTimeout(() => { setPage(1); load(query, 1); }, 300);
    return () => clearTimeout(h);
  }, [query, load]);

  const open = (card: StoreCardItem) => {
    setSelected(card);
    setQuantity(1);
    setError(null);
    setDone(null);
    setUnderstood(false);
  };

  // Dalla vetrina: si apre la prenotazione della carta scelta (se è ancora disponibile)
  useEffect(() => {
    if (!openCardId || isOwner) return;
    reservations.storeCards(storeId, { cardId: openCardId, pageSize: 1 })
      .then(({ data }) => {
        const card = data.items[0];
        if (!card) return;
        setSelected(card);
        setQuantity(1);
        setUnderstood(false);
        document.getElementById('store-cards')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      })
      .catch(() => {});
  }, [openCardId, isOwner, storeId]);

  const reserve = async () => {
    if (!selected) return;
    setBusy(true);
    setError(null);
    try {
      const { data } = await reservations.create(storeId, selected.id, quantity, fromShowcase && selected.id === openCardId);
      setDone(data);
      load(query, 1);
    } catch (err) {
      setError(apiErrorMessage(err, t('cards.empty')));
    } finally {
      setBusy(false);
    }
  };

  if (items !== null && counts.all === 0 && !query) return null;

  return (
    <section id="store-cards" className="scroll-mt-32 bg-surface-card rounded-2xl border border-border p-3 space-y-3">
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-sm font-semibold text-text flex items-center gap-1.5"><ShoppingBag size={16} className="text-primary" /> {t('cards.title')}</h2>
        {total > 0 && <span className="text-xs text-text-muted tabular-nums">{total}</span>}
      </div>
      {!isOwner && counts.wanted > 0 && (
        <div className="flex gap-2" role="tablist">
          {[{ key: false, label: t('cards.filterAll', { count: counts.all }) }, { key: true, label: t('cards.filterWanted', { count: counts.wanted }) }].map((f) => (
            <button key={String(f.key)} type="button" role="tab" aria-selected={wantedOnly === f.key} onClick={() => onWantedOnlyChange(f.key)}
              className={`px-3 py-1.5 rounded-full text-xs font-semibold border ${wantedOnly === f.key ? 'bg-primary text-on-primary border-primary' : 'bg-surface-card text-text-secondary border-border'}`}>
              {f.label}
            </button>
          ))}
        </div>
      )}
      {/* I prezzi sono giornalieri: un rialzo improvviso può non essere ancora visibile */}
      <PriceNotice />
      <label className="relative block">
        <span className="sr-only">{t('cards.search')}</span>
        <Search size={15} className="absolute left-3 top-1/2 -translate-y-1/2 text-text-muted" />
        <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder={t('cards.search')}
          className="w-full pl-8 pr-3 py-2 rounded-xl border border-border text-sm" />
      </label>
      {items === null ? (
        <div className="flex justify-center py-4"><Loader2 className="animate-spin text-primary" size={18} /></div>
      ) : items.length === 0 ? (
        <p className="text-sm text-text-muted">{t('cards.empty')}</p>
      ) : (
        <ul className="divide-y divide-border/60">
          {items.map((c) => (
            <li key={c.id} className="flex gap-3 py-2.5">
              {c.imageUrl
                ? <img src={c.imageUrl} alt="" loading="lazy" className="w-11 h-[62px] object-cover rounded-md bg-surface-dark shrink-0" onError={(e) => { e.currentTarget.style.visibility = 'hidden'; }} />
                : <div className="w-11 h-[62px] rounded-md bg-surface-dark shrink-0" />}
              <div className="flex-1 min-w-0">
                <p className="text-sm font-semibold text-text truncate">{c.name}</p>
                {c.inMyWishlist && (
                  <span className="inline-flex items-center gap-1 text-[10px] font-semibold px-1.5 py-0.5 rounded-full bg-primary/15 text-primary">
                    <Heart size={10} className="fill-current" /> {t('cards.inWishlist')}
                  </span>
                )}
                <p className="text-xs text-text-muted truncate">{[c.setName, conditionLabel(c.condition), c.language?.toUpperCase(), c.finish !== 'Normal' ? c.finish : null].filter(Boolean).join(' · ')}</p>
                <p className="text-xs text-text-secondary mt-0.5">
                  {c.priceEur != null && <strong className="text-text">{euro(c.priceEur)}</strong>}
                  {c.priceEur != null && ' · '}{t('cards.available', { count: c.available })}
                </p>
              </div>
              {accepts && !isOwner && (
                <button type="button" onClick={() => open(c)} className="self-center shrink-0 px-3 py-1.5 rounded-xl bg-primary text-on-primary text-xs font-semibold">
                  {t('cards.reserve')}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      {items !== null && items.length < total && (
        <button type="button" onClick={() => { const p = page + 1; setPage(p); load(query, p); }} className="w-full text-sm font-semibold text-primary">
          {t('cards.more')}
        </button>
      )}

      <BottomSheet open={selected !== null} onClose={() => setSelected(null)} title={done ? t('sheet.doneTitle') : t('sheet.title')}>
        {selected && (done ? (
          <div className="space-y-3 text-center">
            <CheckCircle2 size={32} className="mx-auto text-green-600" />
            <p role="status" className="text-sm p-3 rounded-xl bg-amber-50 text-amber-800 text-left">{t('sheet.donePending')}</p>
            <p className="text-sm text-text-secondary">{t('sheet.doneText')}</p>
            <p className="text-3xl font-mono font-bold tracking-[0.3em] text-text">{done.pickupCode}</p>
            <p className="text-xs text-text-secondary first-letter:uppercase">{t('until', { when: dateTime(done.expiresAt, { weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' }) })}</p>
            <Link to="/reservations" className="inline-block px-4 py-2 rounded-xl bg-primary text-on-primary text-sm font-semibold">{t('sheet.goToMine')}</Link>
          </div>
        ) : (
          <div className="space-y-3">
            <p className="text-sm font-semibold text-text">{selected.name}</p>
            <p className="text-sm text-text-secondary">
              {selected.priceEur != null ? <>{t('sheet.price')}: <strong className="text-text">{euro(selected.priceEur)}</strong></> : t('sheet.priceNone')}
            </p>
            {selected.available > 1 && (
              <label className="block text-xs font-semibold text-text-secondary">{t('sheet.quantity')}
                <input type="number" min={1} max={selected.available} value={quantity}
                  onChange={(e) => setQuantity(Math.min(selected.available, Math.max(1, Number(e.target.value) || 1)))}
                  className="mt-1 w-24 px-3 py-2 rounded-xl border border-border text-sm" />
              </label>
            )}
            <p className="text-xs text-text-muted">{t('sheet.howItWorks')}</p>
            <div role="note" className="p-3 rounded-xl border border-amber-300 bg-amber-50 text-amber-900 space-y-2">
              <p className="text-sm font-semibold flex items-center gap-1.5"><AlertTriangle size={16} className="shrink-0" /> {t('sheet.notValidTitle')}</p>
              <p className="text-xs">{t('sheet.notValidText')}</p>
              <PriceNotice textKey="reservation-price-notice" tone="plain" />
              <label className="flex items-start gap-2 text-xs font-semibold">
                <input type="checkbox" className="mt-0.5 w-4 h-4 accent-primary" checked={understood} onChange={(e) => setUnderstood(e.target.checked)} />
                {t('sheet.understood')}
              </label>
            </div>
            {error && <p role="alert" className="text-sm text-danger">{error}</p>}
            <Button className="w-full" isLoading={busy} disabled={!understood} onClick={reserve}>{t('sheet.confirm')}</Button>
          </div>
        ))}
      </BottomSheet>
    </section>
  );
}
