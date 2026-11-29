import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Home, Plus, Store as StoreIcon, X } from 'lucide-react';
import type { StoreFiller } from '../../types';
import BottomSheet from '../ui/BottomSheet';
import { useFormat } from '../../i18n/format';
import { tradeOffers } from '../../api';
import { apiErrorMessage } from '../../utils/apiError';

/**
 * "Completa lo scambio": chi offre meno vede le carte dei negozi vicini che l'altro cerca.
 * Le aggiunge alla proposta e le compra in negozio prima dell'incontro: l'app non vende nulla.
 */
export function StoreFillerSheet({ open, onClose, items, gapEur, otherUsername, onAdd }: {
  open: boolean;
  onClose: () => void;
  items: StoreFiller[];
  gapEur: number;
  otherUsername: string;
  onAdd: (item: StoreFiller) => void;
}) {
  const { t } = useTranslation('trades');
  const { euro } = useFormat();
  return (
    <BottomSheet open={open} onClose={onClose} title={t('storeFill.title')}>
      <div className="space-y-3">
        <p className="text-sm text-text-secondary">
          {t('storeFill.intro', { gap: euro(gapEur), username: `@${otherUsername}` })}
        </p>
        <ul className="space-y-2">
          {items.map((item) => (
            <li key={item.cardId} className="flex gap-3 p-2.5 rounded-xl border border-border bg-surface-raised">
              {item.imageUrl
                ? <img src={item.imageUrl} alt="" className="w-12 h-[67px] rounded-md object-cover shrink-0" />
                : <div className="w-12 h-[67px] rounded-md bg-gray-200 shrink-0" />}
              <div className="flex-1 min-w-0">
                <p className="text-sm font-semibold text-text truncate">{item.name}</p>
                <p className="text-[11px] text-text-muted truncate">{item.setName}{item.setName ? ' · ' : ''}{item.condition}</p>
                <p className="mt-0.5 text-xs text-text-secondary flex items-center gap-1 min-w-0">
                  {item.isMyHomeStore ? <Home size={12} className="text-primary shrink-0" /> : <StoreIcon size={12} className="text-primary shrink-0" />}
                  <span className="truncate">{item.storeName} · {t('storeFill.distance', { km: item.distanceKm })}</span>
                </p>
                <p className="text-xs">
                  {item.priceEur != null && <span className="font-bold text-text">{t('storeFill.storePrice', { price: euro(item.priceEur) })}</span>}
                  {item.marketValueEur != null && <span className="text-text-muted"> · {t('storeFill.value', { value: euro(item.marketValueEur) })}</span>}
                </p>
              </div>
              <button type="button" onClick={() => onAdd(item)}
                className="self-center shrink-0 inline-flex items-center gap-1 px-3 py-2 rounded-xl bg-primary text-on-primary text-xs font-semibold hover:bg-primary-light">
                <Plus size={14} /> {t('storeFill.add')}
              </button>
            </li>
          ))}
        </ul>
        <p className="text-[11px] text-text-muted">{t('storeFill.howItWorks', { username: `@${otherUsername}` })}</p>
        <button type="button" onClick={onClose} className="w-full py-2.5 rounded-xl border border-border text-sm font-semibold text-text-secondary hover:bg-surface-raised">
          {t('storeFill.noThanks')}
        </button>
      </div>
    </BottomSheet>
  );
}

/** Carta del negozio già aggiunta alla proposta. */
export function StoreFillerRow({ item, onRemove }: { item: StoreFiller; onRemove: () => void }) {
  const { t } = useTranslation('trades');
  const { euro } = useFormat();
  return (
    <div className="flex items-center gap-2.5 p-2 rounded-xl border border-primary/40 bg-primary/10">
      <StoreIcon size={18} className="text-primary shrink-0" />
      <div className="flex-1 min-w-0">
        <p className="text-sm font-semibold truncate">{item.name}</p>
        <p className="text-xs text-text-secondary truncate">
          {t('storeFill.youBuyAt', { store: item.storeName })}{item.priceEur != null ? ` · ${euro(item.priceEur)}` : ''}
        </p>
      </div>
      <button type="button" onClick={onRemove} aria-label={t('storeFill.remove')} className="p-1 rounded-lg text-text-muted hover:text-red-500 shrink-0">
        <X size={16} />
      </button>
    </div>
  );
}

/**
 * Nel dettaglio dello scambio: le carte che chi propone compra in negozio per pareggiare.
 * A scambio accettato chi le compra può prenotarle ("Prenota e ritira") così il negozio le tiene da parte.
 */
export function TradeStoreCards({ offerId, items, buyerUsername, isBuyer, isAccepted }: {
  offerId: number;
  items: import('../../types').TradeOfferStoreCard[];
  buyerUsername: string;
  isBuyer: boolean;
  isAccepted: boolean;
}) {
  const { t } = useTranslation('trades');
  const { euro } = useFormat();
  const [reserved, setReserved] = useState<Record<number, { code: string }>>({});
  const [busy, setBusy] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  if (items.length === 0) return null;

  const reserve = async (itemId: number) => {
    setBusy(itemId);
    setError(null);
    try {
      const { data } = await tradeOffers.reserveStoreCard(offerId, itemId);
      setReserved((r) => ({ ...r, [itemId]: { code: data.pickupCode } }));
    } catch (err) {
      setError(apiErrorMessage(err, t('storeFill.reserveError')));
    } finally {
      setBusy(null);
    }
  };

  return (
    <div>
      <p className="text-xs font-semibold text-text-secondary mb-1.5 uppercase">{t('storeFill.detailTitle', { n: items.length })}</p>
      <div className="space-y-1">
        {items.map((item) => {
          const justReserved = reserved[item.id];
          const isReserved = !!justReserved || (item.reservationStatus === 'Pending' || item.reservationStatus === 'Confirmed');
          const pickedUp = item.reservationStatus === 'PickedUp';
          return (
            <div key={item.id} className="p-2 rounded-lg border border-primary/30 bg-primary/10 space-y-1.5">
              <div className="flex items-center gap-2">
                <StoreIcon size={14} className="text-primary shrink-0" />
                <div className="flex-1 min-w-0">
                  <p className="text-xs font-semibold truncate">{item.cardName}</p>
                  <p className="text-[10px] text-text-muted truncate">
                    {item.cardSetName} · {item.condition} · {item.storeName}, {item.storeCity}
                    {item.priceEur != null && <> · {euro(item.priceEur)}</>}
                  </p>
                </div>
              </div>
              <p className="text-[11px] text-text-secondary">
                {isBuyer ? t('storeFill.detailYouBuy', { store: item.storeName }) : t('storeFill.detailTheyBuy', { username: `@${buyerUsername}`, store: item.storeName })}
              </p>
              {!item.stillAvailable && !isReserved && !pickedUp && (
                <p className="text-[11px] font-semibold text-red-700">{t('storeFill.notAvailable')}</p>
              )}
              {isBuyer && isAccepted && (
                pickedUp ? <p className="text-[11px] font-semibold text-green-700">{t('storeFill.pickedUp')}</p>
                : isReserved ? (
                  <p className="text-[11px] font-semibold text-green-700">
                    {t('storeFill.reserved')}{justReserved ? ` · ${t('storeFill.pickupCode', { code: justReserved.code })}` : ''}{' '}
                    <Link to="/reservations" className="underline">{t('storeFill.seeReservations')}</Link>
                  </p>
                ) : item.stillAvailable && (
                  <button type="button" onClick={() => reserve(item.id)} disabled={busy === item.id}
                    className="w-full py-2 rounded-lg bg-primary text-on-primary text-xs font-semibold hover:bg-primary-light disabled:opacity-60">
                    {busy === item.id ? t('storeFill.reserving') : t('storeFill.reserve', { store: item.storeName })}
                  </button>
                )
              )}
            </div>
          );
        })}
      </div>
      {error && <p className="mt-1 text-[11px] text-danger">{error}</p>}
    </div>
  );
}
