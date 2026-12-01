import { useCallback, useEffect, useState } from 'react';
import { CalendarClock, CalendarPlus, MapPin } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import i18n from '../../i18n';
import { formatDateTime } from '../../i18n/format';
import { meetups } from '../../api';
import MeetupForm, { type MeetupProposal } from './MeetupForm';
import type { TradeMeetup } from '../../types';
import { apiErrorMessage } from '../../utils/apiError';
import Button from '../ui/Button';

const formatWhen = (iso: string) =>
  formatDateTime(iso, { weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' });
const capitalizeFirst = (text: string) => text.charAt(0).toUpperCase() + text.slice(1);

const mapUrl = (m: TradeMeetup) =>
  m.latitude != null && m.longitude != null
    ? `https://www.openstreetmap.org/?mlat=${m.latitude}&mlon=${m.longitude}#map=17/${m.latitude}/${m.longitude}`
    : `https://www.openstreetmap.org/search?query=${encodeURIComponent([m.locationName, m.address].filter(Boolean).join(', '))}`;

function downloadIcs(m: TradeMeetup, otherUsername: string) {
  const stamp = (d: Date) => d.toISOString().replace(/[-:]/g, '').replace(/\.\d{3}/, '');
  const start = new Date(m.scheduledAt);
  const end = new Date(start.getTime() + 60 * 60 * 1000);
  const esc = (t: string) => t.replace(/[\\,;]/g, (c) => `\\${c}`).replace(/\n/g, '\\n');
  const ics = [
    'BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//CardExchange//IT', 'BEGIN:VEVENT',
    `UID:meetup-${m.id}@cardexchange`, `DTSTAMP:${stamp(new Date())}`, `DTSTART:${stamp(start)}`, `DTEND:${stamp(end)}`,
    `SUMMARY:${esc(i18n.t('trades:meetup.icsSummary', { username: otherUsername }))}`,
    `LOCATION:${esc([m.locationName, m.address].filter(Boolean).join(', '))}`,
    ...(m.notes ? [`DESCRIPTION:${esc(m.notes)}`] : []),
    'END:VEVENT', 'END:VCALENDAR',
  ].join('\r\n');
  const url = URL.createObjectURL(new Blob([ics], { type: 'text/calendar' }));
  const a = document.createElement('a');
  a.href = url;
  a.download = `scambio-${m.tradeOfferId}.ics`;
  a.click();
  URL.revokeObjectURL(url);
}

/** Appuntamento di uno scambio accettato: proposta, risposta, annullamento. */
export default function MeetupPanel({ tradeOfferId, userId, otherUsername }: { tradeOfferId: number; userId: number; otherUsername: string }) {
  const { t } = useTranslation('trades');
  const [list, setList] = useState<TradeMeetup[] | null>(null);
  const [showForm, setShowForm] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const { data } = await meetups.list(tradeOfferId);
      setList(data);
    } catch {
      setList([]);
    }
  }, [tradeOfferId]);

  useEffect(() => { load(); }, [load]);

  const active = list?.find((m) => m.status === 'Proposed' || m.status === 'Accepted');
  const lastDeclined = !active ? list?.find((m) => m.status === 'Declined') : undefined;

  const run = async (fn: () => Promise<unknown>) => {
    setBusy(true);
    setError(null);
    try {
      await fn();
      await load();
    } catch (err) {
      setError(apiErrorMessage(err, t('meetup.actionError')));
    } finally {
      setBusy(false);
    }
  };

  const openForm = () => setShowForm(true);

  const submit = (proposal: MeetupProposal) => run(async () => {
    await meetups.propose(tradeOfferId, proposal);
    setShowForm(false);
  });

  if (list === null) return null;

  return (
    <section className="rounded-2xl border border-border bg-surface-card p-3 space-y-2.5">
      <div className="flex items-center gap-2">
        <CalendarClock size={16} className="text-primary" />
        <h3 className="text-sm font-semibold flex-1">{t('meetup.title')}</h3>
        {active && (
          <span className={`text-[10px] px-2 py-0.5 rounded-full ${active.status === 'Accepted' ? 'bg-green-50 text-green-700' : 'bg-amber-50 text-amber-700'}`}>
            {active.status === 'Accepted' ? t('meetup.confirmed') : t('meetup.awaitingReply')}
          </span>
        )}
      </div>

      {active ? (
        <div className="space-y-2">
          <div className="text-sm">
            <p className="font-semibold">{capitalizeFirst(formatWhen(active.scheduledAt))}</p>
            <p className="text-text-secondary">{active.locationName}{active.address ? ` · ${active.address}` : ''}</p>
            {active.notes && <p className="text-xs text-text-muted mt-0.5">{active.notes}</p>}
            {active.status === 'Proposed' && (
              <p className="text-[11px] text-text-muted mt-0.5">
                {active.proposedById === userId ? t('meetup.proposedByYou') : t('meetup.proposedBy', { username: active.proposedByUsername })}
              </p>
            )}
          </div>
          <div className="flex flex-wrap gap-3 text-xs font-semibold text-primary">
            <a href={mapUrl(active)} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1 hover:underline">
              <MapPin size={13} /> {t('meetup.openMap')}
            </a>
            {active.status === 'Accepted' && (
              <button type="button" onClick={() => downloadIcs(active, otherUsername)} className="inline-flex items-center gap-1 hover:underline">
                <CalendarPlus size={13} /> {t('meetup.addToCalendar')}
              </button>
            )}
          </div>

          {active.status === 'Proposed' && active.proposedById !== userId ? (
            <div className="grid grid-cols-2 gap-1.5">
              <Button size="sm" disabled={busy} onClick={() => run(() => meetups.accept(tradeOfferId, active.id))}>{t('meetup.accept')}</Button>
              <Button size="sm" variant="outline" disabled={busy} onClick={() => run(() => meetups.decline(tradeOfferId, active.id))}>{t('meetup.decline')}</Button>
            </div>
          ) : null}
          {!showForm && (
            <div className="flex gap-3 text-xs">
              <button type="button" onClick={openForm} className="font-semibold text-primary hover:underline">{t('meetup.proposeAnother')}</button>
              <button type="button" disabled={busy} onClick={() => run(() => meetups.cancel(tradeOfferId, active.id))} className="text-danger hover:underline">
                {t('meetup.cancelMeetup')}
              </button>
            </div>
          )}
        </div>
      ) : (
        !showForm && (
          <div className="space-y-2">
            <p className="text-xs text-text-secondary">
              {lastDeclined
                ? t('meetup.declinedInfo', { username: lastDeclined.proposedById === userId ? otherUsername : lastDeclined.proposedByUsername, when: formatWhen(lastDeclined.scheduledAt) })
                : t('meetup.intro')}
            </p>
            <Button size="sm" className="w-full" onClick={openForm}>{t('meetup.propose')}</Button>
          </div>
        )
      )}

      {showForm && (
        <div className="pt-1">
          <MeetupForm tradeOfferId={tradeOfferId} otherUsername={otherUsername} initial={active} busy={busy}
            onSubmit={submit} onCancel={() => setShowForm(false)} />
        </div>
      )}

      {error && <p className="text-xs text-danger">{error}</p>}
    </section>
  );
}
