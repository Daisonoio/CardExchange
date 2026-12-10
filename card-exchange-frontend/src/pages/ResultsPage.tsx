import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowDownRight, ArrowLeft, ArrowRight, ArrowUpRight, CalendarDays, Library, Loader2, Store as StoreIcon, Tag } from 'lucide-react';
import { insights, type InsightMetric, type InsightSection } from '../api';
import { useFormat } from '../i18n/format';
import BackButton from '../components/ui/BackButton';

const ICONS = { collector: Library, seller: Tag, store: StoreIcon, organizer: CalendarDays } as const;
// Pagine di dettaglio già esistenti per ogni ruolo
const DETAIL_LINK: Record<InsightSection['role'], (s: InsightSection) => string | null> = {
  collector: () => '/stats',
  seller: () => '/showcase',
  store: (s) => (s.storeId ? `/stores/${s.storeId}/results` : null),
  organizer: () => '/local?tab=events',
};

/**
 * "I miei risultati": la stessa pagina per tutti. In cima i numeri di base (scambi da collezionista), poi una sezione
 * in più per ogni ruolo (venditore, negozio, organizzatore) con quanto CardExchange porta al proprio business.
 */
export default function ResultsPage() {
  const { t } = useTranslation('results');
  const [days, setDays] = useState(30);
  const [data, setData] = useState<{ days: number; sections: InsightSection[] } | null>(null);
  const [error, setError] = useState(false);

  useEffect(() => {
    let cancelled = false;
    insights.mine(days)
      .then(({ data: d }) => { if (!cancelled) { setData(d); setError(false); } })
      .catch(() => { if (!cancelled) setError(true); });
    return () => { cancelled = true; };
  }, [days]);

  return (
    <div className="pb-24 space-y-4 max-w-3xl mx-auto">
      <div className="flex items-center gap-3">
        <BackButton fallback={'/profile'} aria-label={t('common:actions.back')} className="w-9 h-9 rounded-full bg-surface-card border border-border flex items-center justify-center shrink-0">
          <ArrowLeft size={18} />
        </BackButton>
        <div className="flex-1 min-w-0">
          <h1 className="text-xl font-bold text-text">{t('title')}</h1>
          <p className="text-xs text-text-secondary">{t('subtitle')}</p>
        </div>
      </div>

      <div className="flex rounded-xl border border-border overflow-hidden bg-surface-card" role="tablist" aria-label={t('period')}>
        {[30, 90, 365].map((d) => (
          <button key={d} type="button" role="tab" aria-selected={days === d} onClick={() => setDays(d)}
            className={`flex-1 py-2 text-sm font-medium ${days === d ? 'bg-primary text-on-primary' : 'text-text-secondary'}`}>
            {t('days', { count: d })}
          </button>
        ))}
      </div>

      {error && <p className="text-sm text-danger">{t('error')}</p>}
      {!data && !error && <div className="flex justify-center py-12"><Loader2 className="animate-spin text-primary" /></div>}
      {data?.sections.map((s, i) => <Section key={`${s.role}-${s.storeId ?? i}`} section={s} days={data.days} />)}
      {data && <p className="text-[11px] text-text-muted">{t('privacyNote')}</p>}
    </div>
  );
}

function Section({ section, days }: { section: InsightSection; days: number }) {
  const { t } = useTranslation('results');
  const Icon = ICONS[section.role];
  const link = DETAIL_LINK[section.role](section);
  const others = section.metrics.filter((m) => m.key !== section.headline.key);
  return (
    <section className="rounded-2xl bg-surface-card border border-border overflow-hidden">
      <div className="p-4 bg-gradient-to-br from-surface-raised to-night border-b border-border">
        <p className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wide text-primary">
          <Icon size={14} /> {t(`roles.${section.role}`)}{section.title ? ` · ${section.title}` : ''}
        </p>
        <p className="mt-2 text-sm text-text-secondary">{t(`headline.${section.headline.key}`, { days, defaultValue: t(`metrics.${section.headline.key}`) })}</p>
        <div className="flex items-end gap-3">
          <MetricValue metric={section.headline} big />
          <Trend metric={section.headline} />
        </div>
        <p className="mt-1 text-xs text-text-muted">{t(`why.${section.role}`)}</p>
      </div>
      <div className="grid grid-cols-2 sm:grid-cols-3 gap-2 p-2">
        {others.map((m) => (
          <div key={m.key} className="rounded-xl bg-surface-raised p-3">
            <p className="text-[11px] text-text-muted leading-tight">{t(`metrics.${m.key}`)}</p>
            <div className="flex items-end gap-2 mt-1">
              <MetricValue metric={m} />
              <Trend metric={m} />
            </div>
          </div>
        ))}
      </div>
      {link && (
        <Link to={link} className="flex items-center justify-between px-4 py-3 text-sm font-semibold text-primary border-t border-border hover:bg-surface-raised">
          {t(`details.${section.role}`)} <ArrowRight size={16} />
        </Link>
      )}
    </section>
  );
}

function MetricValue({ metric, big }: { metric: InsightMetric; big?: boolean }) {
  const { t } = useTranslation('results');
  const { euro, number } = useFormat();
  const cls = big ? 'text-4xl font-extrabold text-text' : 'text-lg font-bold text-text';
  if (metric.value == null) {
    return <span className={big ? 'text-xl font-bold text-text-muted' : 'text-sm font-semibold text-text-muted'}>{metric.people ? t('fewerThan3') : '—'}</span>;
  }
  const v = metric.unit === 'eur' ? euro(metric.value)
    : metric.unit === 'percent' ? `${number(metric.value)}%`
    : metric.unit === 'rating' ? `★ ${number(metric.value, { minimumFractionDigits: 1, maximumFractionDigits: 1 })}`
    : number(metric.value);
  return <span className={cls}>{v}</span>;
}

/** Confronto con il periodo precedente di uguale durata. */
function Trend({ metric }: { metric: InsightMetric }) {
  const { t } = useTranslation('results');
  if (metric.value == null || metric.previous == null || metric.value === metric.previous) return null;
  const up = metric.value > metric.previous;
  const Arrow = up ? ArrowUpRight : ArrowDownRight;
  const delta = metric.previous === 0 ? null : Math.round(((metric.value - metric.previous) / metric.previous) * 100);
  return (
    <span className={`inline-flex items-center text-[11px] font-semibold mb-1 ${up ? 'text-green-700' : 'text-red-700'}`}
      title={t('vsPrevious')}>
      <Arrow size={13} />{delta != null ? `${delta > 0 ? '+' : ''}${delta}%` : t('new')}
    </span>
  );
}
