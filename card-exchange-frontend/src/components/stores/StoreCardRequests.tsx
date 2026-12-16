import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { BellRing, Loader2, Plus, X } from 'lucide-react';
import { cardRequests } from '../../api';
import type { GameCard, StoreCardRequest } from '../../types';
import { useGame } from '../../context/GameContext';
import { apiErrorMessage } from '../../utils/apiError';
import GameCardSearch, { importPickedCard } from '../cards/GameCardSearch';
import BottomSheet from '../ui/BottomSheet';
import Button from '../ui/Button';

/**
 * "Avvisami quando arriva" nella scheda di un negozio: si chiede una carta che il negozio oggi non ha,
 * e arriva una notifica quando la rende disponibile. Il negozio non sa chi l'ha chiesta.
 */
export default function StoreCardRequests({ storeId, storeName }: { storeId: number; storeName: string }) {
  const { t } = useTranslation('stores');
  const { selectedGame } = useGame();
  const [items, setItems] = useState<StoreCardRequest[]>([]);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const load = useCallback(() => {
    cardRequests.mine(storeId).then(({ data }) => setItems(data)).catch(() => setItems([]));
  }, [storeId]);
  useEffect(() => { load(); }, [load]);

  const request = async (card: GameCard) => {
    setBusy(true);
    setError(null);
    try {
      const cardInfoId = await importPickedCard(card, selectedGame);
      const { data } = await cardRequests.create(storeId, cardInfoId);
      setItems((prev) => [data, ...prev.filter((r) => r.id !== data.id)]);
      setNotice(t('cardRequests.added', { name: data.cardName ?? card.name, store: storeName }));
      setOpen(false);
    } catch (err) {
      setError(apiErrorMessage(err, t('cardRequests.failed')));
    } finally {
      setBusy(false);
    }
  };

  const cancel = async (r: StoreCardRequest) => {
    await cardRequests.cancel(r.id).catch(() => {});
    setItems((prev) => prev.filter((x) => x.id !== r.id));
  };

  return (
    <section className="p-4 rounded-2xl bg-surface-card border border-border space-y-3">
      <div className="flex items-start gap-3">
        <BellRing size={18} className="mt-0.5 shrink-0 text-primary" />
        <div className="flex-1 min-w-0">
          <h2 className="text-sm font-semibold text-text">{t('cardRequests.title')}</h2>
          <p className="text-xs text-text-secondary">{t('cardRequests.hint', { store: storeName })}</p>
        </div>
      </div>
      <Button variant="outline" size="sm" className="w-full" onClick={() => { setError(null); setNotice(null); setOpen(true); }}>
        <Plus size={15} /> {t('cardRequests.ask')}
      </Button>
      {notice && <p role="status" className="text-xs p-2.5 rounded-xl bg-green-50 text-green-800">{notice}</p>}

      {items.length > 0 && (
        <div>
          <p className="text-xs font-semibold text-text-secondary mb-1">{t('cardRequests.mine', { count: items.length })}</p>
          <ul className="divide-y divide-border/60">
            {items.map((r) => (
              <li key={r.id} className="flex items-center gap-3 py-2">
                {r.imageUrl
                  ? <img src={r.imageUrl} alt="" loading="lazy" className="w-8 h-11 rounded object-cover bg-surface-dark shrink-0" />
                  : <div className="w-8 h-11 rounded bg-surface-dark shrink-0" />}
                <div className="flex-1 min-w-0">
                  <p className="text-sm text-text truncate">{r.cardName}</p>
                  <p className="text-[11px] text-text-muted truncate">{r.setName}</p>
                </div>
                <button type="button" onClick={() => cancel(r)} aria-label={t('cardRequests.cancel', { name: r.cardName })}
                  className="p-1.5 rounded-lg text-text-muted hover:text-danger hover:bg-surface-dark">
                  <X size={16} />
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}

      <BottomSheet open={open} onClose={() => setOpen(false)} title={t('cardRequests.sheetTitle')}>
        <p className="text-sm text-text-secondary mb-3">{t('cardRequests.sheetHint', { store: storeName })}</p>
        {error && <p role="alert" className="mb-3 text-sm p-3 rounded-xl bg-red-50 text-danger">{error}</p>}
        {busy
          ? <div className="flex justify-center py-8"><Loader2 className="animate-spin text-primary" /></div>
          : <GameCardSearch onSelect={request} />}
        <p className="mt-3 text-[11px] text-text-muted">{t('cardRequests.privacy')}</p>
      </BottomSheet>
    </section>
  );
}
