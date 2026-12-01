import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeftRight, BellRing, CalendarCheck, CheckCircle2, MapPin, PackageCheck, X } from 'lucide-react';
import { meetupAttention, meetups, reservations, tradeOffers, type AwaitingOutcome, type MeetupAttentionItem } from '../../api';
import type { Reservation } from '../../types';
import { formatDateTime } from '../../i18n/format';
import { apiErrorMessage } from '../../utils/apiError';

type Item =
  | { kind: 'proposal'; data: MeetupAttentionItem }
  | { kind: 'reminder'; data: MeetupAttentionItem }
  | { kind: 'outcome'; data: AwaitingOutcome }
  | { kind: 'reservation'; data: Reservation };

const SEEN_KEY = (meetupId: number) => `meetup-reminder-seen:${meetupId}`;
const seen = (meetupId: number) => { try { return localStorage.getItem(SEEN_KEY(meetupId)) === '1'; } catch { return false; } };
const markSeen = (meetupId: number) => { try { localStorage.setItem(SEEN_KEY(meetupId), '1'); } catch { /* solo per questa sessione */ } };
const when = (iso: string) => {
  const s = formatDateTime(iso, { weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' });
  return s.charAt(0).toUpperCase() + s.slice(1);
};

/**
 * Popup in coda all'apertura del sito (uno alla volta; chiuderne uno passa al successivo):
 * 1. proposte d'incontro a cui rispondere, es. "ha accettato il tuo scambio e propone luogo e data" (tornano finché non si risponde);
 * 2. promemoria degli incontri nelle prossime 24 ore (una volta sola);
 * 3. scambi accettati da più di 48 ore da confermare (tornano finché non si risponde);
 * 4. per i negozi: prenotazioni confermate con il tempo di ritiro scaduto, "l'acquisto c'è stato?" (tornano finché non si risponde).
 */
export default function TradeOutcomePrompt() {
  const { t } = useTranslation('trades');
  const navigate = useNavigate();
  const [queue, setQueue] = useState<Item[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Una sola volta per apertura del sito
  useEffect(() => {
    Promise.allSettled([meetupAttention.get(), tradeOffers.awaitingOutcome(), reservations.storeAttention()]).then(([att, out, res]) => {
      const items: Item[] = [];
      if (att.status === 'fulfilled') {
        items.push(...att.value.data.toAnswer.map((d) => ({ kind: 'proposal' as const, data: d })));
        items.push(...att.value.data.upcoming.filter((d) => !seen(d.meetupId)).map((d) => ({ kind: 'reminder' as const, data: d })));
      }
      if (out.status === 'fulfilled') items.push(...out.value.data.map((d) => ({ kind: 'outcome' as const, data: d })));
      if (res.status === 'fulfilled') items.push(...res.value.data.map((d) => ({ kind: 'reservation' as const, data: d })));
      setQueue(items);
    });
  }, []);

  const current = queue[0];
  if (!current) return null;

  const next = () => {
    if (current.kind === 'reminder') markSeen(current.data.meetupId);
    setError(null);
    setQueue((q) => q.slice(1));
  };
  const act = async (fn: () => Promise<unknown>) => {
    setBusy(true);
    setError(null);
    try {
      await fn();
      next();
    } catch (err) {
      setError(apiErrorMessage(err, t('outcome.confirmError')));
    } finally {
      setBusy(false);
    }
  };
  const openTrades = () => { next(); navigate('/trades'); };

  let icon = <ArrowLeftRight size={20} />;
  let title = '';
  let body: React.ReactNode = null;
  let primary: { label: string; onClick: () => void } = { label: '', onClick: next };
  let secondary: { label: string; onClick: () => void } | null = null;

  if (current.kind === 'proposal') {
    const d = current.data;
    icon = <CalendarCheck size={20} />;
    title = d.withAcceptance
      ? t('prompt.acceptedTitle', { username: `@${d.otherUsername}` })
      : t('prompt.proposalTitle', { username: `@${d.otherUsername}` });
    body = <MeetupInfo item={d} />;
    primary = { label: t('prompt.confirmMeetup'), onClick: () => act(() => meetups.accept(d.tradeOfferId, d.meetupId)) };
    secondary = { label: t('prompt.otherTime'), onClick: openTrades };
  } else if (current.kind === 'reminder') {
    const d = current.data;
    icon = <BellRing size={20} />;
    const isToday = new Date(d.scheduledAt).toDateString() === new Date().toDateString();
    title = t(isToday ? 'prompt.reminderTodayTitle' : 'prompt.reminderTitle', { username: `@${d.otherUsername}` });
    body = (
      <>
        <MeetupInfo item={d} />
        {d.status === 'Proposed' && <p className="mt-2 text-xs text-amber-700">{t('prompt.notConfirmedYet', { username: `@${d.otherUsername}` })}</p>}
      </>
    );
    primary = { label: t('prompt.gotIt'), onClick: next };
    secondary = { label: t('prompt.openTrade'), onClick: openTrades };
  } else if (current.kind === 'reservation') {
    const d = current.data;
    icon = <PackageCheck size={20} />;
    title = t('reservations:outcome.title');
    body = (
      <div className="flex gap-3 items-start">
        {d.imageUrl && <img src={d.imageUrl} alt="" className="w-12 h-[68px] object-cover rounded-md shrink-0" />}
        <p className="text-sm text-text-secondary">
          {t('reservations:outcome.text', { username: d.username ?? '', card: `${d.quantity > 1 ? `${d.quantity}× ` : ''}${d.cardName}`, when: formatDateTime(d.expiresAt, { weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' }) })}
        </p>
      </div>
    );
    primary = { label: t('reservations:outcome.yes'), onClick: () => act(() => reservations.close(d.id, true)) };
    secondary = { label: t('reservations:outcome.no'), onClick: () => act(() => reservations.close(d.id, false)) };
  } else {
    const d = current.data;
    const list = (names: string[]) => names.filter(Boolean).join(', ') || '—';
    title = t('outcome.title', { username: `@${d.otherUsername}` });
    body = (
      <div className="space-y-1 text-xs text-text-secondary">
        <p><span className="text-text-muted">{t('outcome.youReceive')}</span> {list(d.youReceive)}</p>
        <p><span className="text-text-muted">{t('outcome.youGive')}</span> {list(d.youGive)}</p>
        {d.bothArrived && <p className="text-primary font-semibold">{t('outcome.bothArrived')}</p>}
        {d.otherConfirmed && <p className="text-green-700 font-semibold">{t('outcome.otherConfirmed', { username: `@${d.otherUsername}` })}</p>}
      </div>
    );
    primary = { label: busy ? t('outcome.confirming') : t('outcome.yes'), onClick: () => act(() => tradeOffers.complete(d.tradeOfferId)) };
    secondary = {
      label: t('outcome.no'),
      onClick: () => { next(); navigate(`/trades/${d.tradeOfferId}/not-completed`, { state: { otherUsername: d.otherUsername } }); },
    };
  }

  return (
    <div className="fixed inset-0 z-[60] flex items-center justify-center p-4 bg-black/60" role="dialog" aria-modal="true" aria-labelledby="prompt-title">
      <div className="relative w-full max-w-sm rounded-2xl bg-surface-card border border-border p-5 shadow-2xl shadow-black/50">
        <button type="button" onClick={next} aria-label={t('outcome.close')}
          className="absolute top-3 right-3 p-1.5 rounded-lg text-text-muted hover:text-text hover:bg-surface-raised">
          <X size={18} />
        </button>
        {queue.length > 1 && <p className="text-[11px] font-semibold text-text-muted mb-1">{t('prompt.counter', { n: queue.length })}</p>}
        <div className="w-11 h-11 rounded-full bg-primary/15 text-primary flex items-center justify-center mb-3">{icon}</div>
        <h2 id="prompt-title" className="text-lg font-bold text-text pr-6">{title}</h2>
        <div className="mt-2">{body}</div>
        {error && <p className="mt-3 text-xs text-danger">{error}</p>}
        <button type="button" onClick={primary.onClick} disabled={busy}
          className="mt-5 w-full py-3.5 rounded-xl bg-primary text-on-primary text-base font-bold flex items-center justify-center gap-2 hover:bg-primary-light disabled:opacity-60">
          <CheckCircle2 size={20} /> {primary.label}
        </button>
        {secondary && (
          <button type="button" onClick={secondary.onClick} disabled={busy}
            className="mt-3 w-full text-center text-xs text-text-muted underline hover:text-text-secondary">
            {secondary.label}
          </button>
        )}
      </div>
    </div>
  );
}

function MeetupInfo({ item }: { item: MeetupAttentionItem }) {
  return (
    <div className="p-3 rounded-xl bg-surface-raised text-sm">
      <p className="font-semibold text-text">{when(item.scheduledAt)}</p>
      <p className="flex items-start gap-1 text-text-secondary mt-0.5">
        <MapPin size={14} className="text-primary shrink-0 mt-0.5" />
        <span>{item.locationName}{item.address ? ` · ${item.address}` : ''}</span>
      </p>
    </div>
  );
}
