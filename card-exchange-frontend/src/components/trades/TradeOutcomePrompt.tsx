import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeftRight, CheckCircle2, X } from 'lucide-react';
import { tradeOffers, type AwaitingOutcome } from '../../api';
import { apiErrorMessage } from '../../utils/apiError';

/**
 * Esito degli scambi accettati: a ogni apertura del sito, per ogni scambio accettato da più di 48 ore
 * (o dopo l'appuntamento) compare un popup che chiede se è avvenuto. I popup si mettono in coda; chiuderne uno
 * passa al successivo e la domanda torna alla prossima apertura finché non si risponde.
 */
export default function TradeOutcomePrompt() {
  const { t } = useTranslation('trades');
  const navigate = useNavigate();
  const [queue, setQueue] = useState<AwaitingOutcome[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Una sola volta per apertura del sito
  useEffect(() => {
    tradeOffers.awaitingOutcome().then(({ data }) => setQueue(data)).catch(() => setQueue([]));
  }, []);

  const current = queue[0];
  if (!current) return null;

  const next = () => { setError(null); setQueue((q) => q.slice(1)); };

  const confirm = async () => {
    setBusy(true);
    setError(null);
    try {
      await tradeOffers.complete(current.tradeOfferId);
      next();
    } catch (err) {
      setError(apiErrorMessage(err, t('outcome.confirmError')));
    } finally {
      setBusy(false);
    }
  };

  const notCompleted = () => {
    next();
    navigate(`/trades/${current.tradeOfferId}/not-completed`, { state: { otherUsername: current.otherUsername } });
  };

  const list = (names: string[]) => names.filter(Boolean).join(', ') || '—';

  return (
    <div className="fixed inset-0 z-[60] flex items-center justify-center p-4 bg-black/60" role="dialog" aria-modal="true" aria-labelledby="outcome-title">
      <div className="relative w-full max-w-sm rounded-2xl bg-surface-card border border-border p-5 shadow-2xl shadow-black/50">
        <button type="button" onClick={next} aria-label={t('outcome.close')}
          className="absolute top-3 right-3 p-1.5 rounded-lg text-text-muted hover:text-text hover:bg-surface-raised">
          <X size={18} />
        </button>
        {queue.length > 1 && (
          <p className="text-[11px] font-semibold text-text-muted mb-1">{t('outcome.counter', { n: queue.length })}</p>
        )}
        <div className="w-11 h-11 rounded-full bg-primary/15 text-primary flex items-center justify-center mb-3">
          <ArrowLeftRight size={20} />
        </div>
        <h2 id="outcome-title" className="text-lg font-bold text-text pr-6">
          {t('outcome.title', { username: `@${current.otherUsername}` })}
        </h2>
        <div className="mt-2 space-y-1 text-xs text-text-secondary">
          <p><span className="text-text-muted">{t('outcome.youReceive')}</span> {list(current.youReceive)}</p>
          <p><span className="text-text-muted">{t('outcome.youGive')}</span> {list(current.youGive)}</p>
          {current.otherConfirmed && <p className="text-green-700 font-semibold">{t('outcome.otherConfirmed', { username: `@${current.otherUsername}` })}</p>}
        </div>
        {error && <p className="mt-3 text-xs text-danger">{error}</p>}
        <button type="button" onClick={confirm} disabled={busy}
          className="mt-5 w-full py-3.5 rounded-xl bg-primary text-on-primary text-base font-bold flex items-center justify-center gap-2 hover:bg-primary-light disabled:opacity-60">
          <CheckCircle2 size={20} /> {busy ? t('outcome.confirming') : t('outcome.yes')}
        </button>
        <button type="button" onClick={notCompleted} disabled={busy}
          className="mt-3 w-full text-center text-xs text-text-muted underline hover:text-text-secondary">
          {t('outcome.no')}
        </button>
      </div>
    </div>
  );
}
