import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ArrowLeftRight } from 'lucide-react';
import { tradeOffers, type TradeOutcomeStats } from '../../api';

/** Amministrazione: come finiscono gli scambi accettati (completati, non avvenuti e perché, in attesa). */
export default function TradeOutcomeStatsCard() {
  const { t } = useTranslation(['admin', 'trades']);
  const [days, setDays] = useState(90);
  const [data, setData] = useState<TradeOutcomeStats | null>(null);

  useEffect(() => {
    let cancelled = false;
    tradeOffers.outcomeStats(days).then(({ data: d }) => { if (!cancelled) setData(d); }).catch(() => { if (!cancelled) setData(null); });
    return () => { cancelled = true; };
  }, [days]);

  if (!data) return null;
  const tiles = [
    { label: t('admin:outcomes.accepted'), value: data.accepted },
    { label: t('admin:outcomes.completed'), value: `${data.completed} · ${data.completionRate}%` },
    { label: t('admin:outcomes.notCompleted'), value: data.notCompleted },
    { label: t('admin:outcomes.awaiting'), value: data.awaiting, detail: t('admin:outcomes.halfConfirmed', { count: data.awaitingOneConfirmation }) },
  ];
  const maxReason = Math.max(1, ...data.byReason.map((r) => r.count));

  return (
    <section className="p-4 rounded-2xl bg-surface-card border border-border space-y-3">
      <div className="flex items-center gap-2">
        <ArrowLeftRight size={18} className="text-primary" />
        <h2 className="text-base font-bold text-text flex-1">{t('admin:outcomes.title')}</h2>
        <select value={days} onChange={(e) => setDays(Number(e.target.value))} aria-label={t('admin:outcomes.period')}
          className="px-2 py-1 rounded-lg border border-border bg-surface-card text-xs">
          {[30, 90, 365].map((d) => <option key={d} value={d}>{t('admin:outcomes.days', { count: d })}</option>)}
        </select>
      </div>
      <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
        {tiles.map((tile) => (
          <div key={tile.label} className="p-3 rounded-xl bg-surface-raised">
            <p className="text-[11px] text-text-muted">{tile.label}</p>
            <p className="text-lg font-bold text-text">{tile.value}</p>
            {tile.detail && <p className="text-[10px] text-text-muted">{tile.detail}</p>}
          </div>
        ))}
      </div>
      {data.notCompleted > 0 && (
        <div className="space-y-1.5">
          <p className="text-xs font-semibold text-text-secondary">{t('admin:outcomes.reasons')}</p>
          {data.byReason.filter((r) => r.count > 0).sort((a, b) => b.count - a.count).map((r) => (
            <div key={r.reason} className="flex items-center gap-2 text-xs">
              <span className="w-1/2 text-text-secondary truncate">{t(`trades:outcome.reasons.${r.reason}`)}</span>
              <span className="flex-1 h-2 rounded-full bg-surface-raised overflow-hidden">
                <span className="block h-full bg-primary" style={{ width: `${(r.count / maxReason) * 100}%` }} />
              </span>
              <span className="w-8 text-right font-semibold text-text">{r.count}</span>
            </div>
          ))}
          {data.disputed > 0 && <p className="text-[11px] text-amber-700">{t('admin:outcomes.disputed', { count: data.disputed })}</p>}
        </div>
      )}
    </section>
  );
}
