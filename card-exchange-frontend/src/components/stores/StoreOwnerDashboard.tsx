import { useEffect, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  ArrowLeftRight, BarChart3, Check, ChevronRight, ClipboardCheck, Dices, LayoutGrid, Megaphone, PackageCheck, PiggyBank,
  Lightbulb, QrCode, Radio, Rocket, ShoppingCart, Sparkles, Stamp, Target, TicketPercent, CalendarPlus, Store as StoreIcon, X,
} from 'lucide-react';
import { stores } from '../../api';
import type { StoreDashboard } from '../../types';
import { PlanTag } from '../ui/Gate';

type Capability = 'Reservations' | 'Loyalty' | 'Buylist' | 'LocalDemand';

interface Props {
  storeId: number;
  isFeatured: boolean;
  paidPlans: boolean;
  has: (capability: Capability) => boolean;
  attributions: { total: number; last30Days: number; homeCustomers?: number | null } | null;
}

/** Passi dell'avvio che il titolare ha detto di non usare (o la lista intera, "all"), per negozio, solo in questo browser. */
function useDismissed(storeId: number) {
  const key = `cardexchange:store-setup-dismissed:${storeId}`;
  const [dismissed, setDismissed] = useState<string[]>(() => {
    try { return JSON.parse(localStorage.getItem(key) ?? '[]') as string[]; } catch { return []; }
  });
  const dismiss = (step: string) => setDismissed((prev) => {
    const next = [...new Set([...prev, step])];
    try { localStorage.setItem(key, JSON.stringify(next)); } catch { /* storage non disponibile */ }
    return next;
  });
  const restore = () => {
    try { localStorage.removeItem(key); } catch { /* storage non disponibile */ }
    setDismissed([]);
  };
  return { dismissed, dismiss, restore };
}

/** Consigli rimandati ("Più tardi"): chiave → fino a quando, per negozio, solo in questo browser. */
const SNOOZE_DAYS = 14;
function useSnoozed(storeId: number) {
  const key = `cardexchange:store-tips-snoozed:${storeId}`;
  const read = (): Record<string, number> => {
    try { return JSON.parse(localStorage.getItem(key) ?? '{}') as Record<string, number>; } catch { return {}; }
  };
  const [snoozed, setSnoozed] = useState<Record<string, number>>(read);
  const snooze = (tip: string) => setSnoozed((prev) => {
    const next = { ...prev, [tip]: Date.now() + SNOOZE_DAYS * 86_400_000 };
    try { localStorage.setItem(key, JSON.stringify(next)); } catch { /* storage non disponibile */ }
    return next;
  });
  return { snoozed, snooze };
}

/** Riga di uno strumento: icona, nome che dice a cosa serve, spiegazione breve. */
function ToolRow({ to, icon, title, hint, badge }: { to: string; icon: ReactNode; title: ReactNode; hint: ReactNode; badge?: ReactNode }) {
  return (
    <li>
      <Link to={to} className="flex items-center gap-3 px-3 py-2.5 hover:bg-surface-dark/60">
        <span className="shrink-0 text-primary">{icon}</span>
        <span className="min-w-0 flex-1">
          <strong className="block text-sm text-text">{title}</strong>
          <span className="block text-xs text-text-secondary">{hint}</span>
        </span>
        {badge}
        <ChevronRight size={16} className="text-text-muted shrink-0" />
      </Link>
    </li>
  );
}

function Group({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section>
      <h2 className="px-1 mb-1.5 text-xs font-semibold uppercase tracking-wide text-text-muted">{title}</h2>
      <ul className="bg-surface-card rounded-2xl border border-border divide-y divide-border/60 overflow-hidden">{children}</ul>
    </section>
  );
}

/**
 * Scheda del negozio vista dal titolare: in cima cosa c'è da fare oggi, poi la lista di avvio con l'avanzamento,
 * poi gli strumenti raggruppati per obiettivo (portare clienti, vendere e fidelizzare, capire i clienti).
 */
export default function StoreOwnerDashboard({ storeId, isFeatured, paidPlans, has, attributions }: Props) {
  const { t } = useTranslation('stores');
  const [data, setData] = useState<StoreDashboard | null>(null);
  const { dismissed, dismiss, restore } = useDismissed(storeId);
  const { snoozed, snooze } = useSnoozed(storeId);
  // Ora di riferimento per i consigli rimandati, fissata a ogni caricamento dei dati
  const [now, setNow] = useState(0);
  const can = (c: Capability) => paidPlans || has(c);

  useEffect(() => {
    stores.dashboard(storeId).then(({ data }) => { setData(data); setNow(Date.now()); }).catch(() => setData(null));
  }, [storeId]);

  // ------------------------------------------------------------- Da fare oggi
  const todo: { key: string; to: string; icon: ReactNode; text: string; urgent?: boolean }[] = [];
  if (data) {
    const d = data.today;
    if (d.reservationsToConfirm > 0) todo.push({ key: 'confirm', urgent: true, to: `/stores/${storeId}/reservations`, icon: <PackageCheck size={17} />, text: t('owner.today.toConfirm', { count: d.reservationsToConfirm }) });
    if (d.reservationsToClose > 0) todo.push({ key: 'close', urgent: true, to: `/stores/${storeId}/reservations`, icon: <ClipboardCheck size={17} />, text: t('owner.today.toClose', { count: d.reservationsToClose }) });
    if (d.reservationsToPrepare > 0) todo.push({ key: 'prepare', to: `/stores/${storeId}/reservations`, icon: <PackageCheck size={17} />, text: t('owner.today.toPrepare', { count: d.reservationsToPrepare }) });
    if (d.tableBookingsToday > 0) todo.push({ key: 'tables', to: `/stores/${storeId}/tables`, icon: <Dices size={17} />, text: t('owner.today.tables', { count: d.tableBookingsToday }) });
    if (d.meetupsToday > 0) todo.push({ key: 'meetups', to: `/stores/${storeId}/results`, icon: <ArrowLeftRight size={17} />, text: t('owner.today.meetups', { count: d.meetupsToday }) });
  }

  // ------------------------------------------------------------- Lista di avvio
  const s = data?.setup;
  const steps = s ? [
    { key: 'profile', done: s.profileComplete, to: `/stores/${storeId}/edit`, title: t('owner.setup.profile'), hint: t('owner.setup.profileHint') },
    { key: 'qr', done: s.qrCustomers > 0, to: `/qr/store/${storeId}`, title: t('owner.setup.qr'), hint: t('owner.setup.qrHint') },
    { key: 'cards', done: s.availableCards >= s.starterCards, to: '/collection', title: t('owner.setup.cards', { count: s.starterCards }),
      hint: t('owner.setup.cardsHint', { have: Math.min(s.availableCards, s.starterCards), total: s.starterCards }) },
    ...(can('Reservations') ? [
      { key: 'offer', done: s.traderOffer, to: `/stores/${storeId}/reservations#offerta`, title: t('owner.setup.offer'), hint: t('owner.setup.offerHint') },
      { key: 'showcase', done: s.showcase, to: `/stores/${storeId}/vetrina`, title: t('owner.setup.showcase'),
        hint: s.hasWebsite ? t('owner.setup.showcaseHintSite') : t('owner.setup.showcaseHint') },
      { key: 'tables', done: s.tables, optional: true, to: `/stores/${storeId}/tables`, title: t('owner.setup.tables'), hint: t('owner.setup.tablesHint') },
    ] : []),
    { key: 'event', done: s.events, optional: true, to: '/events/new', title: t('owner.setup.event'), hint: t('owner.setup.eventHint') },
  ] as { key: string; done: boolean; optional?: boolean; to: string; title: string; hint: string }[] : [];
  // Prima i passi da fare, poi quelli già fatti
  const counted = steps.filter((x) => !dismissed.includes(x.key)).sort((a, b) => Number(a.done) - Number(b.done));
  const doneCount = counted.filter((x) => x.done).length;
  const percent = counted.length === 0 ? 100 : Math.round((doneCount / counted.length) * 100);
  const showSetup = data !== null && !dismissed.includes('all') && doneCount < counted.length;

  // Un consiglio alla volta: il più utile tra quelli non rimandati
  const tip = data?.tips?.find((x) => !(snoozed[x.key] > now));

  return (
    <div className="space-y-4">
      {/* Da fare oggi: solo se c'è qualcosa */}
      {data && (
        <section className="rounded-2xl border border-primary/40 bg-primary/5 p-3">
          <h2 className="text-sm font-bold text-text">{t('owner.today.title')}</h2>
          {todo.length === 0
            ? <p className="mt-0.5 text-xs text-text-secondary">{t('owner.today.none')}{data.today.meetupsNext7Days > 0 ? ` ${t('owner.today.next7', { count: data.today.meetupsNext7Days })}` : ''}</p>
            : (
              <ul className="mt-2 space-y-1.5">
                {todo.map((x) => (
                  <li key={x.key}>
                    <Link to={x.to} className={`flex items-center gap-2.5 px-3 py-2 rounded-xl text-sm font-semibold ${x.urgent ? 'bg-primary text-on-primary' : 'bg-surface-card text-text border border-border'}`}>
                      {x.icon}<span className="flex-1">{x.text}</span><ChevronRight size={16} />
                    </Link>
                  </li>
                ))}
              </ul>
            )}
        </section>
      )}

      {/* Lista di avvio */}
      {showSetup && (
        <section className="rounded-2xl border border-border bg-surface-card p-4 space-y-3">
          <div className="flex items-start justify-between gap-2">
            <div>
              <h2 className="text-sm font-bold text-text flex items-center gap-1.5"><Rocket size={16} className="text-primary" /> {t('owner.setup.title', { percent })}</h2>
              <p className="text-xs text-text-secondary">{t('owner.setup.subtitle')}</p>
            </div>
            <button type="button" onClick={() => dismiss('all')} className="text-[11px] text-text-muted hover:underline shrink-0">{t('owner.setup.hide')}</button>
          </div>
          <div className="h-2 rounded-full bg-surface-dark overflow-hidden" role="progressbar" aria-valuenow={percent} aria-valuemin={0} aria-valuemax={100}>
            <div className="h-full bg-primary transition-all" style={{ width: `${percent}%` }} />
          </div>
          <ul className="space-y-1">
            {counted.map((x) => (
              <li key={x.key} className="flex items-center gap-2">
                <Link to={x.to} className={`flex-1 min-w-0 flex items-start gap-2.5 p-2 rounded-xl hover:bg-surface-dark/60 ${x.done ? 'opacity-60' : ''}`}>
                  <span className={`mt-0.5 w-5 h-5 rounded-full grid place-items-center shrink-0 ${x.done ? 'bg-green-500 text-white' : 'border-2 border-border'}`}>
                    {x.done && <Check size={13} />}
                  </span>
                  <span className="min-w-0">
                    <span className={`block text-sm font-semibold ${x.done ? 'line-through text-text-secondary' : 'text-text'}`}>{x.title}</span>
                    {!x.done && <span className="block text-xs text-text-secondary">{x.hint}</span>}
                  </span>
                </Link>
                {x.optional && !x.done && (
                  <button type="button" onClick={() => dismiss(x.key)} aria-label={t('owner.setup.skip', { step: x.title })}
                    className="p-1.5 rounded-lg text-text-muted hover:text-text" title={t('owner.setup.skipShort')}><X size={14} /></button>
                )}
              </li>
            ))}
          </ul>
        </section>
      )}

      {tip && (
        <section className="rounded-2xl border border-amber-400/40 bg-amber-400/10 p-4 space-y-2">
          <p className="text-[11px] font-semibold uppercase tracking-wide text-amber-400 flex items-center gap-1.5"><Lightbulb size={13} /> {t('owner.tip.label')}</p>
          <p className="text-sm font-bold text-text">{tip.title}</p>
          <p className="text-xs text-text-secondary">{tip.body}</p>
          <div className="flex items-center gap-3 pt-1">
            <Link to={tip.path} className="px-3 py-1.5 rounded-xl bg-primary text-on-primary text-sm font-semibold">{t('owner.tip.go')}</Link>
            <button type="button" onClick={() => snooze(tip.key)} className="text-xs text-text-muted hover:underline">{t('owner.tip.later')}</button>
          </div>
        </section>
      )}

      <Group title={t('owner.groups.attract')}>
        <ToolRow to={`/qr/store/${storeId}`} icon={<QrCode size={18} />} title={t('qr:store.entry')}
          hint={attributions
            ? <>{t('qr:store.registered', { count: attributions.total, recent: attributions.last30Days })}{' · '}
                {attributions.homeCustomers != null ? t('home.customers', { count: attributions.homeCustomers }) : t('home.customersFew')}</>
            : t('qr:store.entryHint')} />
        {can('Reservations') && (
          <ToolRow to={`/stores/${storeId}/vetrina`} icon={<LayoutGrid size={18} />} title={t('showcase:store.entry')} hint={t('showcase:store.entryHint')} />
        )}
        {can('Reservations') && (
          <ToolRow to={`/stores/${storeId}/reservations#offerta`} icon={<TicketPercent size={18} />} title={t('owner.tools.offer')} hint={t('owner.tools.offerHint')} />
        )}
        <ToolRow to={`/live/new?storeId=${storeId}`} icon={<Radio size={18} />} title={t('live:compose.title')} hint={t('owner.tools.liveHint')} />
        <ToolRow to="/events/new" icon={<CalendarPlus size={18} />} title={t('owner.tools.event')} hint={t('owner.tools.eventHint')} />
        {paidPlans && !isFeatured && (
          <ToolRow to="/premium?for=store" icon={<Sparkles size={18} />} title={t('page.promoteTitle')} hint={t('page.promoteDescription')} />
        )}
      </Group>

      <Group title={t('owner.groups.sell')}>
        {can('Reservations') && (
          <ToolRow to={`/stores/${storeId}/reservations`} icon={<PackageCheck size={18} />}
            title={<>{t('reservations:store.entry')}<PlanTag capability="Reservations" /></>} hint={t('reservations:store.entryHint')}
            badge={data && data.today.reservationsToConfirm > 0
              ? <span className="px-2 py-0.5 rounded-full bg-primary text-on-primary text-[11px] font-bold">{data.today.reservationsToConfirm}</span> : undefined} />
        )}
        {can('Reservations') && (
          <ToolRow to={`/stores/${storeId}/tables`} icon={<Dices size={18} />} title={t('tables:entry.ownerTitle')} hint={t('tables:entry.ownerHint')} />
        )}
        {can('Buylist') && (
          <ToolRow to={`/stores/${storeId}/buylist`} icon={<ShoppingCart size={18} />} title={<>{t('buylist:entry')}<PlanTag capability="Buylist" /></>} hint={t('buylist:entryHint')} />
        )}
        {can('Loyalty') && (
          <ToolRow to={`/stores/${storeId}/loyalty`} icon={<Stamp size={18} />} title={<>{t('loyalty:store.entry')}<PlanTag capability="Loyalty" /></>} hint={t('loyalty:store.entryHint')} />
        )}
        <ToolRow to="/collection" icon={<StoreIcon size={18} />} title={t('owner.tools.cards')}
          hint={data ? t('owner.tools.cardsHint', { count: data.setup.availableCards }) : t('owner.tools.cardsHintNone')} />
      </Group>

      <Group title={t('owner.groups.understand')}>
        <ToolRow to={`/stores/${storeId}/results`} icon={<BarChart3 size={18} />} title={t('results.entry')} hint={t('results.entryHint')} />
        {can('LocalDemand') && (
          <ToolRow to={`/stores/${storeId}/demand`} icon={<Target size={18} />} title={<>{t('demand.entry')}<PlanTag capability="LocalDemand" /></>} hint={t('owner.tools.demandHint')} />
        )}
        {paidPlans && (
          <ToolRow to={`/stores/${storeId}/earnings`} icon={<PiggyBank size={18} />} title={t('earnings.entry')} hint={t('earnings.entryHint')} />
        )}
      </Group>

      {dismissed.length > 0 && doneCount < steps.length && (
        <button type="button" onClick={restore} className="text-xs text-text-muted hover:underline inline-flex items-center gap-1">
          <Megaphone size={12} /> {t('owner.setup.restore')}
        </button>
      )}
    </div>
  );
}
