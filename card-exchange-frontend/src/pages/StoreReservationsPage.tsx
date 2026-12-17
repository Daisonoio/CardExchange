import { useCallback, useEffect, useMemo, useState } from 'react';
import { useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, Clock, Flame, Handshake, Loader2, PackageCheck, Tag, TicketPercent } from 'lucide-react';
import { reservations, traderOffer } from '../api';
import type { Reservation, TopRequestedCard, TraderOfferSettings } from '../types';
import { conditionLabel } from '../types';
import { useFormat } from '../i18n/format';
import { apiErrorMessage } from '../utils/apiError';
import EmptyState from '../components/ui/EmptyState';
import Button from '../components/ui/Button';
import BackButton from '../components/ui/BackButton';

interface Order {
  username: string;
  items: Reservation[];
}

/** Raggruppa per cliente, nell'ordine di arrivo delle prenotazioni. */
function groupByCustomer(list: Reservation[]): Order[] {
  const map = new Map<string, Reservation[]>();
  for (const r of list) {
    const key = r.username ?? '?';
    map.set(key, [...(map.get(key) ?? []), r]);
  }
  return [...map.entries()].map(([username, items]) => ({ username, items }));
}

/**
 * Ordini del negozio: chi ha prenotato e quali carte, per prepararle prima che arrivi (niente fila al banco).
 * Si conferma, poi si chiude come ritirato o non ritirato; quelli con il tempo scaduto chiedono com'è andata.
 * In fondo le carte più richieste e l'offerta facoltativa per chi scambia in negozio.
 */
export default function StoreReservationsPage() {
  const { t, i18n } = useTranslation('reservations');
  const { euro, dateTime } = useFormat();
  const { id } = useParams<{ id: string }>();
  const storeId = Number(id);
  const [list, setList] = useState<Reservation[] | null>(null);
  const [top, setTop] = useState<TopRequestedCard[] | null>(null);
  const [forbidden, setForbidden] = useState(false);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  // Prezzo che il negozio chiederà in cassa, modificabile prima di confermare
  const [prices, setPrices] = useState<Record<number, string>>({});

  const load = useCallback(() => {
    reservations.forStore(storeId).then(({ data }) => setList(data)).catch(() => { setForbidden(true); setList([]); });
    reservations.topCards(storeId).then(({ data }) => setTop(data)).catch(() => setTop([]));
  }, [storeId]);
  useEffect(() => { load(); }, [load]);

  const run = async (key: string, fn: () => Promise<unknown>, question?: string) => {
    if (question && !confirm(question)) return;
    setBusy(key);
    setError(null);
    try {
      await fn();
      load();
    } catch (err) {
      setError(apiErrorMessage(err, t('store.empty')));
    } finally {
      setBusy(null);
    }
  };

  const sections = useMemo(() => {
    const all = list ?? [];
    return {
      overdue: groupByCustomer(all.filter((r) => r.awaitingOutcome)),
      toConfirm: groupByCustomer(all.filter((r) => r.status === 'Pending')),
      toPrepare: groupByCustomer(all.filter((r) => r.status === 'Confirmed' && !r.awaitingOutcome)),
      closed: all.filter((r) => r.status !== 'Pending' && r.status !== 'Confirmed'),
    };
  }, [list]);
  // Decimali con la virgola in italiano (si accettano entrambi)
  const decimalComma = !i18n.language?.startsWith('en');
  const priceInput = (r: Reservation) => prices[r.id]
    ?? (r.priceEur != null ? (decimalComma ? r.priceEur.toFixed(2).replace('.', ',') : r.priceEur.toFixed(2)) : '');
  const parsedPrice = (r: Reservation) => {
    const v = Number(priceInput(r).replace(',', '.'));
    return priceInput(r).trim() === '' || Number.isNaN(v) ? null : v;
  };
  const priceChanged = (r: Reservation) => { const v = parsedPrice(r); return v != null && v !== r.priceEur; };
  const when = (iso: string) => dateTime(iso, { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
  const open = sections.overdue.length + sections.toConfirm.length + sections.toPrepare.length;

  const orderCard = (order: Order, kind: 'overdue' | 'toConfirm' | 'toPrepare') => {
    const total = order.items.reduce((sum, r) => sum + (r.priceEur ?? 0) * r.quantity, 0);
    const count = order.items.reduce((sum, r) => sum + r.quantity, 0);
    const key = `${kind}:${order.username}`;
    const all = (fn: (r: Reservation) => Promise<unknown>) => () => Promise.all(order.items.map(fn));
    return (
      <article key={key} className={`rounded-2xl border bg-surface-card p-3 space-y-2 ${kind === 'overdue' ? 'border-amber-300' : 'border-border'}`}>
        <header className="flex items-center gap-2">
          <span className="w-8 h-8 rounded-full bg-primary/15 text-primary flex items-center justify-center text-sm font-bold">
            {order.username.charAt(0).toUpperCase()}
          </span>
          <div className="flex-1 min-w-0">
            <p className="text-sm font-semibold text-text truncate">@{order.username}</p>
            <p className="text-[11px] text-text-muted">
              {t('orders.cards', { count })}{total > 0 ? ` · ${t('orders.total', { amount: euro(total) })}` : ''}
            </p>
          </div>
          {kind === 'toConfirm' && order.items.length > 1 && (
            <Button size="sm" disabled={busy !== null} onClick={() => run(key, all((r) => reservations.confirm(r.id, parsedPrice(r))))}>{t('orders.confirmAll')}</Button>
          )}
          {kind !== 'toConfirm' && order.items.length > 1 && (
            <Button size="sm" disabled={busy !== null} onClick={() => run(key, all((r) => reservations.close(r.id, true)))}>{t('orders.pickedUpAll')}</Button>
          )}
        </header>
        <ul className="divide-y divide-border">
          {order.items.map((r) => (
            <li key={r.id} className="py-2 flex gap-2.5">
              {r.imageUrl
                ? <img src={r.imageUrl} alt="" className="w-11 h-[62px] object-cover rounded-md shrink-0" loading="lazy" />
                : <div className="w-11 h-[62px] rounded-md bg-surface-dark shrink-0" />}
              <div className="flex-1 min-w-0 space-y-1">
                <p className="text-sm font-medium text-text leading-tight">
                  {r.quantity > 1 && <span className="text-primary font-bold">{r.quantity}× </span>}{r.cardName}
                </p>
                <p className="text-[11px] text-text-muted">
                  {[r.setName, conditionLabel(r.condition), r.language].filter(Boolean).join(' · ')}
                  {r.priceEur != null && <> · <strong className="text-text-secondary">{euro(r.priceEur)}</strong></>}
                </p>
                <p className="text-[11px] text-text-secondary flex flex-wrap items-center gap-x-2 gap-y-0.5">
                  <span className="inline-flex items-center gap-1"><Clock size={11} />
                    {kind === 'overdue' ? t('orders.expiredAt', { when: when(r.expiresAt) }) : t('orders.until', { when: when(r.expiresAt) })}
                  </span>
                  {r.fromTrade && <span className="inline-flex items-center gap-1 text-primary"><Handshake size={11} /> {t('orders.fromTrade')}</span>}
                </p>
                {r.priceChangedAt && r.originalPriceEur != null && r.priceEur != null && (
                  <p className="text-[11px] text-text-secondary">{t('orders.priceChanged', { from: euro(r.originalPriceEur), to: euro(r.priceEur) })}</p>
                )}
                {r.referencePriceEur != null && (
                  <p role="status" className="text-[11px] p-1.5 rounded-lg bg-amber-50 text-amber-800">{t('orders.referenceChanged', { price: euro(r.referencePriceEur) })}</p>
                )}
                {kind !== 'overdue' && (
                  <label className="flex items-center gap-2 text-[11px] text-text-secondary">
                    {t('orders.priceLabel')}
                    <input value={priceInput(r)} inputMode="decimal" placeholder={t('orders.pricePlaceholder')} aria-label={t('orders.priceLabel')}
                      onChange={(e) => setPrices((p) => ({ ...p, [r.id]: e.target.value }))}
                      className="w-24 px-2 py-1 rounded-lg border border-border text-sm text-text" />
                    {kind === 'toPrepare' && priceChanged(r) && (
                      <Button size="sm" variant="outline" disabled={busy !== null}
                        onClick={() => run(`pr${r.id}`, () => reservations.setPrice(r.id, parsedPrice(r)!))}>{t('orders.updatePrice')}</Button>
                    )}
                  </label>
                )}
                <div className="flex flex-wrap gap-1.5 pt-0.5">
                  {kind === 'toConfirm' ? (
                    <>
                      <Button size="sm" disabled={busy !== null} onClick={() => run(`c${r.id}`, () => reservations.confirm(r.id, parsedPrice(r)))}>
                        {priceChanged(r) ? t('orders.confirmWithPrice') : t('orders.confirm')}
                      </Button>
                      <Button size="sm" variant="outline" disabled={busy !== null}
                        onClick={() => run(`x${r.id}`, () => reservations.cancel(r.id), t('store.cancelConfirm'))}>{t('orders.cancel')}</Button>
                    </>
                  ) : (
                    <>
                      <Button size="sm" disabled={busy !== null} onClick={() => run(`p${r.id}`, () => reservations.close(r.id, true))}>{t('orders.pickedUp')}</Button>
                      <Button size="sm" variant="outline" disabled={busy !== null}
                        onClick={() => run(`n${r.id}`, () => reservations.close(r.id, false), t('orders.notPickedUpConfirm'))}>{t('orders.notPickedUp')}</Button>
                    </>
                  )}
                </div>
              </div>
            </li>
          ))}
        </ul>
      </article>
    );
  };

  const section = (title: string, orders: Order[], kind: 'overdue' | 'toConfirm' | 'toPrepare') => orders.length > 0 && (
    <section className="space-y-2">
      <h2 className={`text-sm font-semibold ${kind === 'overdue' ? 'text-amber-700' : 'text-text'}`}>{title} · {orders.length}</h2>
      {kind === 'toConfirm' && <p className="text-[11px] text-text-muted">{t('orders.priceHint')}</p>}
      {orders.map((o) => orderCard(o, kind))}
    </section>
  );

  return (
    <div className="pb-24 space-y-4 max-w-2xl">
      <div className="flex items-center gap-2">
        <BackButton fallback={`/stores/${storeId}`} className="p-1.5 -ml-1.5 rounded-lg hover:bg-surface-hover" aria-label={t('common:actions.back')}><ArrowLeft size={20} /></BackButton>
        <div>
          <h1 className="text-xl font-bold text-text flex items-center gap-2"><PackageCheck size={20} className="text-primary" /> {t('orders.title')}</h1>
          <p className="text-xs text-text-secondary">{t('orders.subtitle')}</p>
        </div>
      </div>
      {error && <p role="alert" className="text-sm p-3 rounded-xl bg-red-50 text-red-700">{error}</p>}
      {list === null ? (
        <div className="flex justify-center py-12"><Loader2 className="animate-spin text-primary" /></div>
      ) : forbidden ? (
        <EmptyState icon={PackageCheck} title={t('results.forbidden', { ns: 'stores' })} />
      ) : (
        <>
          {open === 0 && <p className="text-sm text-text-muted p-3 rounded-xl bg-surface-card border border-border">{t('orders.empty')}</p>}
          {section(t('orders.overdue'), sections.overdue, 'overdue')}
          {section(t('orders.toConfirm'), sections.toConfirm, 'toConfirm')}
          {section(t('orders.toPrepare'), sections.toPrepare, 'toPrepare')}

          <TopCards top={top} />
          <TraderOfferBox storeId={storeId} />

          {sections.closed.length > 0 && (
            <section className="space-y-1.5">
              <h2 className="text-sm font-semibold text-text-secondary">{t('orders.closed')}</h2>
              <ul className="rounded-2xl border border-border bg-surface-card divide-y divide-border">
                {sections.closed.map((r) => (
                  <li key={r.id} className="px-3 py-2 flex items-center gap-2 text-xs">
                    <span className="flex-1 min-w-0 truncate text-text">{r.quantity > 1 ? `${r.quantity}× ` : ''}{r.cardName}</span>
                    <span className="text-text-muted">@{r.username}</span>
                    <span className={`px-2 py-0.5 rounded-full ${r.status === 'PickedUp' ? 'bg-green-50 text-green-700' : 'bg-surface-dark text-text-secondary'}`}>{t(`status.${r.status}`)}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}
    </div>
  );
}

function TopCards({ top }: { top: TopRequestedCard[] | null }) {
  const { t } = useTranslation('reservations');
  if (top === null) return null;
  return (
    <section className="rounded-2xl border border-border bg-surface-card p-3 space-y-2">
      <h2 className="text-sm font-semibold flex items-center gap-1.5"><Flame size={16} className="text-primary" /> {t('orders.top')}</h2>
      <p className="text-[11px] text-text-muted">{t('orders.topHint')}</p>
      {top.length === 0 ? <p className="text-xs text-text-secondary">{t('orders.topEmpty')}</p> : (
        <ol className="space-y-1.5">
          {top.map((c, i) => (
            <li key={c.cardInfoId} className="flex items-center gap-2 text-sm">
              <span className="w-5 text-right text-xs font-bold text-text-muted">{i + 1}</span>
              {c.imageUrl ? <img src={c.imageUrl} alt="" className="w-7 h-10 object-cover rounded" loading="lazy" /> : <div className="w-7 h-10 rounded bg-surface-dark" />}
              <span className="flex-1 min-w-0">
                <span className="block truncate text-text">{c.name}</span>
                {c.setName && <span className="block truncate text-[11px] text-text-muted">{c.setName}</span>}
              </span>
              <span className="text-xs font-semibold text-primary whitespace-nowrap">{t('orders.topPeople', { count: c.people })}</span>
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}

/** Offerta facoltativa per chi fissa uno scambio in negozio, e riscatto dei codici in cassa. */
function TraderOfferBox({ storeId }: { storeId: number }) {
  const { t } = useTranslation('reservations');
  const { euro } = useFormat();
  const [settings, setSettings] = useState<TraderOfferSettings | null>(null);
  const [text, setText] = useState('');
  const [active, setActive] = useState(false);
  const [code, setCode] = useState('');
  const [amount, setAmount] = useState('');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);

  const load = useCallback(() => {
    traderOffer.get(storeId).then(({ data }) => {
      setSettings(data);
      setText(data.text ?? '');
      setActive(data.active);
      // Arrivo dalla lista di avvio (#offerta): si porta in vista la sezione
      if (window.location.hash === '#offerta') setTimeout(() => document.getElementById('offerta')?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 100);
    }).catch(() => setSettings(null));
  }, [storeId]);
  useEffect(() => { load(); }, [load]);

  const act = async (fn: () => Promise<string>) => {
    setBusy(true);
    setMessage(null);
    try {
      setMessage({ ok: true, text: await fn() });
      load();
    } catch (err) {
      setMessage({ ok: false, text: apiErrorMessage(err, t('offer.title')) });
    } finally {
      setBusy(false);
    }
  };

  if (!settings) return null;
  const amountValue = amount.trim() ? Number(amount.replace(',', '.')) : null;

  return (
    <section id="offerta" className="scroll-mt-32 rounded-2xl border border-border bg-surface-card p-3 space-y-3">
      <div>
        <h2 className="text-sm font-semibold flex items-center gap-1.5"><TicketPercent size={16} className="text-primary" /> {t('offer.title')}</h2>
        <p className="text-[11px] text-text-muted mt-0.5">{t('offer.hint')}</p>
      </div>
      <div className="flex gap-2">
        <input value={text} maxLength={120} onChange={(e) => setText(e.target.value)} placeholder={t('offer.placeholder')}
          aria-label={t('offer.title')} className="flex-1 min-w-0 px-3 py-2 rounded-xl border border-border text-sm" />
        <Button size="sm" disabled={busy} onClick={() => act(async () => { await traderOffer.set(storeId, text, active); return t('offer.saved'); })}>{t('offer.save')}</Button>
      </div>
      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" className="w-4 h-4 accent-primary" checked={active} onChange={(e) => setActive(e.target.checked)} />
        {t('offer.active')}
      </label>
      <p className="text-[11px] text-text-secondary">
        {t('offer.stats', { given: settings.last30Days.given, redeemed: settings.last30Days.redeemed, amount: euro(settings.last30Days.amountEur) })}
      </p>

      <div className="pt-2 border-t border-border space-y-2">
        <h3 className="text-xs font-semibold text-text-secondary flex items-center gap-1"><Tag size={13} /> {t('offer.redeemTitle')}</h3>
        <div className="flex flex-wrap gap-2">
          <input value={code} onChange={(e) => setCode(e.target.value.toUpperCase())} placeholder={t('offer.codePlaceholder')} maxLength={8}
            aria-label={t('offer.codePlaceholder')} className="w-36 px-3 py-2 rounded-xl border border-border text-sm font-mono tracking-widest uppercase" />
          <input value={amount} onChange={(e) => setAmount(e.target.value)} inputMode="decimal" placeholder={t('offer.amountPlaceholder')}
            aria-label={t('offer.amountPlaceholder')} className="w-40 px-3 py-2 rounded-xl border border-border text-sm" />
          <Button size="sm" disabled={busy || code.trim().length < 4} onClick={() => act(async () => {
            const { data } = await traderOffer.redeem(storeId, code, amountValue != null && !Number.isNaN(amountValue) ? amountValue : null);
            setCode('');
            setAmount('');
            return t('offer.redeemed', { code: data.code, offer: data.offerText });
          })}>{t('offer.redeem')}</Button>
        </div>
      </div>
      {message && <p role={message.ok ? 'status' : 'alert'} className={`text-xs ${message.ok ? 'text-green-700' : 'text-danger'}`}>{message.text}</p>}
    </section>
  );
}
