import { useEffect, useMemo, useState } from 'react';
import { Navigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, BarChart2, Loader2, TrendingDown, TrendingUp } from 'lucide-react';
import { adminFeatures } from '../api';
import type { FeatureUsageRow } from '../types';
import { hasRole } from '../utils/permissions';
import BackButton from '../components/ui/BackButton';

type Area = 'all' | 'collector' | 'store' | 'everyone';
const PERIODS = [7, 30, 90];

/**
 * Uso delle funzioni (solo amministrazione): per ogni funzione persone e usi nel periodo, confronto con il periodo prima,
 * profili e, per gli strumenti dei negozi, quanti negozi verificati li usano. In evidenza quelle che nessuno usa.
 */
export default function AdminFeaturesPage() {
  const { t } = useTranslation('admin');
  const [days, setDays] = useState(30);
  const [area, setArea] = useState<Area>('all');
  const [rows, setRows] = useState<FeatureUsageRow[] | null>(null);

  useEffect(() => {
    adminFeatures.get(days).then(({ data }) => setRows(data.features)).catch(() => setRows([]));
  }, [days]);

  const visible = useMemo(() => (rows ?? []).filter((r) => area === 'all' || r.area === area), [rows, area]);
  const unused = visible.filter((r) => r.users === 0);

  if (!hasRole('Admin', 'SuperAdmin')) return <Navigate to="/" replace />;

  const name = (f: string) => t(`features.names.${f}`, { defaultValue: f });
  return (
    <div className="max-w-3xl mx-auto space-y-4 pb-24">
      <div className="flex items-center gap-2">
        <BackButton fallback="/profile" className="p-1.5 -ml-1.5 rounded-lg hover:bg-surface-hover" aria-label={t('common:actions.back')}><ArrowLeft size={20} /></BackButton>
        <h1 className="text-xl font-bold text-text flex items-center gap-2"><BarChart2 size={20} className="text-primary" /> {t('features.title')}</h1>
      </div>
      <p className="text-sm text-text-secondary -mt-2">{t('features.intro')}</p>

      <div className="flex flex-wrap gap-2">
        {PERIODS.map((d) => (
          <button key={d} type="button" onClick={() => setDays(d)} aria-pressed={days === d}
            className={`px-3 py-1 rounded-full text-sm border ${days === d ? 'bg-primary text-on-primary border-primary' : 'border-border text-text-secondary'}`}>
            {t('features.days', { count: d })}
          </button>
        ))}
        <span className="w-px bg-border mx-1" />
        {(['all', 'collector', 'store', 'everyone'] as Area[]).map((a) => (
          <button key={a} type="button" onClick={() => setArea(a)} aria-pressed={area === a}
            className={`px-3 py-1 rounded-full text-sm border ${area === a ? 'bg-primary text-on-primary border-primary' : 'border-border text-text-secondary'}`}>
            {t(`features.areas.${a}`)}
          </button>
        ))}
      </div>

      {rows === null && <div className="flex justify-center py-16"><Loader2 className="animate-spin text-primary" /></div>}

      {rows && unused.length > 0 && (
        <p className="text-sm p-3 rounded-xl bg-amber-400/10 border border-amber-400/40 text-text">
          <strong>{t('features.unused', { count: unused.length, days })}</strong> {unused.map((r) => name(r.feature)).join(', ')}
        </p>
      )}

      {rows && (
        <div className="overflow-x-auto rounded-2xl border border-border bg-surface-card">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs text-text-muted border-b border-border">
                <th className="p-3 font-semibold">{t('features.cols.feature')}</th>
                <th className="p-3 font-semibold text-right">{t('features.cols.users')}</th>
                <th className="p-3 font-semibold text-right">{t('features.cols.uses')}</th>
                <th className="p-3 font-semibold">{t('features.cols.profiles')}</th>
                <th className="p-3 font-semibold text-right">{t('features.cols.stores')}</th>
              </tr>
            </thead>
            <tbody>
              {visible.map((r) => {
                const diff = r.users - r.previousUsers;
                return (
                  <tr key={r.feature} className={`border-b border-border/60 last:border-0 ${r.users === 0 ? 'opacity-60' : ''}`}>
                    <td className="p-3">
                      <span className="block text-text font-medium">{name(r.feature)}</span>
                      <span className="block text-[11px] text-text-muted">{t(`features.areas.${r.area}`)} · {r.feature}</span>
                    </td>
                    <td className="p-3 text-right tabular-nums">
                      <span className="font-semibold text-text">{r.users}</span>
                      {diff !== 0 && (
                        <span className={`ml-1 inline-flex items-center gap-0.5 text-[11px] ${diff > 0 ? 'text-green-500' : 'text-danger'}`}>
                          {diff > 0 ? <TrendingUp size={11} /> : <TrendingDown size={11} />}{diff > 0 ? `+${diff}` : diff}
                        </span>
                      )}
                    </td>
                    <td className="p-3 text-right tabular-nums text-text-secondary">{r.uses}</td>
                    <td className="p-3 text-[11px] text-text-secondary">
                      {Object.entries(r.usersByProfile).map(([p, n]) => `${t(`features.profiles.${p}`, { defaultValue: p })} ${n}`).join(' · ') || '–'}
                    </td>
                    <td className="p-3 text-right tabular-nums text-text-secondary">
                      {r.storesUsing != null && r.verifiedStores ? `${r.storesUsing}/${r.verifiedStores}` : '–'}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
      <p className="text-[11px] text-text-muted">{t('features.note')}</p>
    </div>
  );
}
