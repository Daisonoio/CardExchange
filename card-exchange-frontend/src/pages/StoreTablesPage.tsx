import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, Check, Clock, Dices, Loader2, Lock, Plus, Radio, Settings2, Trash2, Users, X } from 'lucide-react';
import { playTables } from '../api';
import type { PlayTableDay, TableBooking, TablesDay } from '../types';
import { useGame } from '../context/GameContext';
import { useRealtime } from '../context/RealtimeContext';
import { useFormat } from '../i18n/format';
import { apiErrorMessage } from '../utils/apiError';
import BackButton from '../components/ui/BackButton';
import BottomSheet from '../components/ui/BottomSheet';
import Button from '../components/ui/Button';
import EmptyState from '../components/ui/EmptyState';

const DAYS = 14;
const POLL_MS = 60_000;

/** Data locale "YYYY-MM-DD" di oggi + n giorni. */
function isoDay(offset: number) {
  const d = new Date();
  d.setDate(d.getDate() + offset);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** Orari a quarti d'ora dalle 8:00 alle 23:45. */
const START_TIMES = Array.from({ length: 64 }, (_, i) => {
  const m = 8 * 60 + i * 15;
  return `${String(Math.floor(m / 60)).padStart(2, '0')}:${String(m % 60).padStart(2, '0')}`;
});
const DURATIONS = [30, 60, 90, 120, 150, 180, 240, 300, 360];

/** Fascia della giornata (8–24) occupata dalle prenotazioni di un tavolo. */
function DayBar({ bookings, day }: { bookings: TableBooking[]; day: string }) {
  const from = new Date(`${day}T08:00:00`).getTime();
  const to = new Date(`${day}T23:59:59`).getTime();
  const span = to - from;
  return (
    <div className="relative h-2 rounded-full bg-surface-dark overflow-hidden" aria-hidden="true">
      {bookings.map((b) => {
        const s = Math.max(new Date(b.startsAt).getTime(), from);
        const e = Math.min(new Date(b.endsAt).getTime(), to);
        if (e <= s) return null;
        return (
          <span key={b.id} className={`absolute inset-y-0 ${b.freeSeats > 0 && b.openToOthers ? 'bg-amber-400' : 'bg-primary'}`}
            style={{ left: `${((s - from) / span) * 100}%`, width: `${((e - s) / span) * 100}%` }} />
        );
      })}
    </div>
  );
}

/** Pallini dei posti: occupati e liberi. */
function SeatDots({ taken, total }: { taken: number; total: number }) {
  return (
    <span className="inline-flex gap-0.5" aria-hidden="true">
      {Array.from({ length: total }, (_, i) => (
        <span key={i} className={`w-2 h-2 rounded-full ${i < taken ? 'bg-primary' : 'border border-border'}`} />
      ))}
    </span>
  );
}

export default function StoreTablesPage() {
  const { t } = useTranslation('tables');
  const { id } = useParams<{ id: string }>();
  const storeId = Number(id);
  const [params, setParams] = useSearchParams();
  const day = params.get('giorno') && /^\d{4}-\d{2}-\d{2}$/.test(params.get('giorno')!) ? params.get('giorno')! : isoDay(0);
  const { time, date } = useFormat();
  const { watchStoreTables } = useRealtime();
  const [data, setData] = useState<TablesDay | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [bookTable, setBookTable] = useState<PlayTableDay | null>(null);
  const [editing, setEditing] = useState(false);
  // Ora di riferimento per le partite già finite: si aggiorna a ogni caricamento
  const [now, setNow] = useState(() => Date.now());

  const load = useCallback(() => {
    playTables.day(storeId, day)
      .then(({ data }) => { setData(data); setError(null); setNow(Date.now()); })
      .catch((err) => setError(apiErrorMessage(err, t('loadError'))));
  }, [storeId, day, t]);

  useEffect(() => { load(); }, [load]);
  // Tempo reale: ogni modifica ai tavoli del negozio ricarica la giornata; in più un controllo ogni minuto
  useEffect(() => watchStoreTables(storeId, load), [storeId, load, watchStoreTables]);
  useEffect(() => {
    const timer = setInterval(load, POLL_MS);
    return () => clearInterval(timer);
  }, [load]);

  const act = async (key: string, fn: () => Promise<unknown>, confirmText?: string) => {
    if (confirmText && !confirm(confirmText)) return;
    setBusy(key);
    setActionError(null);
    try {
      await fn();
      load();
    } catch (err) {
      setActionError(apiErrorMessage(err, t('actionError')));
    } finally {
      setBusy(null);
    }
  };

  const days = useMemo(() => Array.from({ length: DAYS }, (_, i) => isoDay(i)), []);
  const dayLabel = (d: string, i: number) =>
    i === 0 ? t('today') : i === 1 ? t('tomorrow') : date(`${d}T12:00:00`, { weekday: 'short', day: 'numeric' });

  if (error && !data) return <EmptyState icon={Dices} title={error} />;
  if (!data) return <div className="flex justify-center py-16"><Loader2 className="animate-spin text-primary" /></div>;

  const isPast = (b: TableBooking) => new Date(b.endsAt).getTime() <= now;
  const range = (b: TableBooking) => `${time(b.startsAt)}–${time(b.endsAt)}`;

  const bookingActions = (b: TableBooking, table: PlayTableDay) => {
    if (data.isOwner) {
      return (
        <div className="space-y-1.5">
          <p className="text-xs text-text-secondary">
            {t('owner.bookedBy', { username: b.hostUsername })}
            {b.seats && b.seats.filter((s) => s.status !== 'Rejected').length > 0 && (
              <> · {t('owner.joined', { names: b.seats.filter((s) => s.status !== 'Rejected').map((s) => '@' + s.username).join(', ') })}</>
            )}
          </p>
          {!isPast(b) && (
            <button type="button" disabled={busy !== null} onClick={() => act(`cancel-${b.id}`, () => playTables.cancel(b.id), t('owner.cancelConfirm', { table: table.name }))}
              className="text-xs font-semibold text-danger hover:underline disabled:opacity-50">{t('owner.cancel')}</button>
          )}
        </div>
      );
    }
    if (b.isHost) {
      const pending = b.seats?.filter((s) => s.status === 'Pending') ?? [];
      const accepted = b.seats?.filter((s) => s.status === 'Accepted') ?? [];
      return (
        <div className="space-y-2">
          <p className="text-xs font-semibold text-primary">{t('host.yours')}</p>
          {pending.map((s) => (
            <div key={s.id} className="p-2.5 rounded-xl bg-amber-50/10 border border-amber-400/40 space-y-1.5">
              <p className="text-sm text-text">{t('host.wantsToJoin', { username: s.username })}</p>
              {s.autoAcceptAt && <p className="text-[11px] text-text-muted">{t('host.autoAt', { time: time(s.autoAcceptAt) })}</p>}
              <div className="flex gap-2">
                <Button size="sm" disabled={busy !== null} onClick={() => act(`acc-${s.id}`, () => playTables.decide(s.id, true))}><Check size={14} /> {t('host.accept')}</Button>
                <Button size="sm" variant="outline" disabled={busy !== null} onClick={() => act(`rej-${s.id}`, () => playTables.decide(s.id, false))}><X size={14} /> {t('host.reject')}</Button>
              </div>
            </div>
          ))}
          {accepted.length > 0 && (
            <p className="text-xs text-text-secondary">{t('host.atTable', { names: accepted.map((s) => '@' + s.username + (s.autoAccepted ? ' ' + t('host.auto') : '')).join(', ') })}</p>
          )}
          {!isPast(b) && (
            <button type="button" disabled={busy !== null} onClick={() => act(`cancel-${b.id}`, () => playTables.cancel(b.id), t('host.cancelConfirm'))}
              className="text-xs font-semibold text-danger hover:underline disabled:opacity-50">{t('host.cancel')}</button>
          )}
        </div>
      );
    }
    if (b.mySeatStatus === 'Pending') {
      return (
        <div className="space-y-1">
          <p className="text-xs font-semibold text-amber-500">{t('me.pending')}</p>
          {b.myAutoAcceptAt && <p className="text-[11px] text-text-muted">{t('me.autoAt', { time: time(b.myAutoAcceptAt) })}</p>}
          <button type="button" disabled={busy !== null} onClick={() => act(`leave-${b.id}`, () => playTables.leave(b.id))}
            className="text-xs font-semibold text-text-secondary hover:underline disabled:opacity-50">{t('me.withdraw')}</button>
        </div>
      );
    }
    if (b.mySeatStatus === 'Accepted') {
      return (
        <div className="space-y-1">
          <p className="text-xs font-semibold text-green-500">{t('me.accepted', { username: b.hostUsername })}</p>
          {!isPast(b) && (
            <button type="button" disabled={busy !== null} onClick={() => act(`leave-${b.id}`, () => playTables.leave(b.id), t('me.leaveConfirm'))}
              className="text-xs font-semibold text-text-secondary hover:underline disabled:opacity-50">{t('me.leave')}</button>
          )}
        </div>
      );
    }
    if (b.mySeatStatus === 'Rejected') return <p className="text-xs text-text-muted">{t('me.rejected')}</p>;
    if (isPast(b)) return null;
    if (!b.openToOthers) return <p className="text-xs text-text-muted flex items-center gap-1"><Lock size={12} /> {t('closed')}</p>;
    if (b.freeSeats <= 0) return <p className="text-xs text-text-muted">{t('full')}</p>;
    if (!data.canBook) return null;
    return (
      <Button size="sm" disabled={busy !== null} isLoading={busy === `join-${b.id}`}
        onClick={() => act(`join-${b.id}`, () => playTables.join(b.id), t('joinConfirm', { range: range(b), format: b.format ?? t('aGame') }))}>
        <Users size={14} /> {t('join', { count: b.freeSeats })}
      </Button>
    );
  };

  return (
    <div className="max-w-2xl mx-auto space-y-4 pb-24">
      <div className="flex items-center gap-2">
        <BackButton fallback={`/stores/${storeId}`} className="p-1.5 -ml-1.5 rounded-lg hover:bg-surface-hover" aria-label={t('common:actions.back')}>
          <ArrowLeft size={20} />
        </BackButton>
        <div className="min-w-0 flex-1">
          <h1 className="text-xl font-bold text-text flex items-center gap-2"><Dices size={20} className="text-primary" /> {t('title')}</h1>
          <Link to={`/stores/${storeId}`} className="block text-sm text-primary font-semibold truncate hover:underline">{data.storeName}</Link>
        </div>
        <span className="inline-flex items-center gap-1 text-[11px] text-green-500 shrink-0"><Radio size={12} /> {t('live')}</span>
      </div>

      <p className="text-sm text-text-secondary -mt-2">{data.isOwner ? t('intro.owner') : t('intro.visitor')}</p>

      {data.isOwner && (data.tables.length === 0 || editing) && (
        <TablesEditor storeId={storeId} tables={data.tables} onSaved={() => { setEditing(false); load(); }} onCancel={data.tables.length > 0 ? () => setEditing(false) : undefined} />
      )}
      {data.isOwner && data.tables.length > 0 && !editing && (
        <button type="button" onClick={() => setEditing(true)} className="inline-flex items-center gap-1.5 text-sm font-semibold text-primary hover:underline">
          <Settings2 size={15} /> {t('owner.editTables', { count: data.tables.length })}
        </button>
      )}

      {data.tables.length === 0 && !data.isOwner && <EmptyState icon={Dices} title={t('noTables')} />}

      {data.tables.length > 0 && (
        <>
          <div className="flex gap-2 overflow-x-auto scrollbar-hide -mx-4 px-4 pb-1" role="tablist" aria-label={t('dayPicker')}>
            {days.map((d, i) => (
              <button key={d} type="button" role="tab" aria-selected={d === day}
                onClick={() => setParams((p) => { if (i === 0) p.delete('giorno'); else p.set('giorno', d); return p; }, { replace: true })}
                className={`px-3.5 py-1.5 rounded-full text-sm font-semibold whitespace-nowrap shrink-0 border ${d === day ? 'bg-primary text-on-primary border-primary' : 'bg-surface-card text-text-secondary border-border'}`}>
                {dayLabel(d, i)}
              </button>
            ))}
          </div>

          {actionError && <p role="alert" className="text-sm p-3 rounded-xl bg-red-50 text-danger">{actionError}</p>}

          <div className="space-y-3">
            {data.tables.map((table) => (
              <section key={table.id} className="p-4 rounded-2xl bg-surface-card border border-border space-y-3">
                <div className="flex items-center justify-between gap-2">
                  <div>
                    <h2 className="text-sm font-bold text-text">{table.name}</h2>
                    <p className="text-xs text-text-muted">{t('seats', { count: table.seats })}</p>
                  </div>
                  {data.canBook && (
                    <Button size="sm" variant="outline" onClick={() => { setActionError(null); setBookTable(table); }}>
                      <Plus size={14} /> {t('book')}
                    </Button>
                  )}
                </div>
                <DayBar bookings={table.bookings} day={day} />
                {table.bookings.length === 0
                  ? <p className="text-xs text-text-muted">{t('freeAllDay')}</p>
                  : (
                    <ul className="divide-y divide-border/60">
                      {table.bookings.map((b) => (
                        <li key={b.id} className={`py-2.5 flex gap-3 ${isPast(b) ? 'opacity-60' : ''}`}>
                          <div className="shrink-0">
                            <p className="text-sm font-semibold text-text tabular-nums whitespace-nowrap flex items-center gap-1"><Clock size={13} className="text-primary" /> {range(b)}</p>
                          </div>
                          <div className="flex-1 min-w-0 space-y-1">
                            <p className="text-sm text-text truncate">{b.format || t('aGame')}{b.gameName && <span className="text-text-muted"> · {b.gameName}</span>}</p>
                            <p className="text-xs text-text-secondary flex items-center gap-2">
                              <SeatDots taken={b.taken} total={table.seats} />
                              {t('taken', { taken: b.taken, total: table.seats })}
                            </p>
                            {bookingActions(b, table)}
                          </div>
                        </li>
                      ))}
                    </ul>
                  )}
              </section>
            ))}
          </div>
          <p className="text-[11px] text-text-muted">{t('rules')}</p>
        </>
      )}

      {bookTable && (
        <BookingSheet storeId={storeId} table={bookTable} day={day} onClose={() => setBookTable(null)} onBooked={() => { setBookTable(null); load(); }} />
      )}
    </div>
  );
}

/** Il titolare indica quanti tavoli ha e i posti di ognuno. */
function TablesEditor({ storeId, tables, onSaved, onCancel }: { storeId: number; tables: PlayTableDay[]; onSaved: () => void; onCancel?: () => void }) {
  const { t } = useTranslation('tables');
  const [rows, setRows] = useState(() => tables.map((x) => ({ id: x.id as number | null, name: x.name, seats: x.seats })));
  const [count, setCount] = useState(Math.max(tables.length, 4));
  const [seats, setSeats] = useState(4);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const generate = () => {
    setRows((prev) => Array.from({ length: Math.min(Math.max(count, 1), 50) }, (_, i) =>
      prev[i] ? { ...prev[i], seats } : { id: null, name: t('owner.defaultName', { n: i + 1 }), seats }));
  };

  const save = async () => {
    setBusy(true);
    setError(null);
    try {
      await playTables.save(storeId, rows.map((r) => ({ id: r.id, name: r.name, seats: r.seats })));
      onSaved();
    } catch (err) {
      setError(apiErrorMessage(err, t('actionError')));
    } finally {
      setBusy(false);
    }
  };

  const input = 'px-3 py-2 rounded-xl border border-border bg-surface-dark text-text text-sm';
  return (
    <section className="p-4 rounded-2xl bg-surface-card border border-primary/40 space-y-3">
      <h2 className="text-sm font-bold text-text">{t('owner.title')}</h2>
      <p className="text-xs text-text-secondary">{t('owner.hint')}</p>
      <div className="flex flex-wrap items-end gap-2">
        <label className="text-xs text-text-secondary">{t('owner.count')}
          <input type="number" min={1} max={50} value={count} onChange={(e) => setCount(Number(e.target.value))} className={`block w-24 mt-1 ${input}`} />
        </label>
        <label className="text-xs text-text-secondary">{t('owner.seatsEach')}
          <input type="number" min={2} max={12} value={seats} onChange={(e) => setSeats(Number(e.target.value))} className={`block w-24 mt-1 ${input}`} />
        </label>
        <Button size="sm" variant="outline" onClick={generate}>{t('owner.apply')}</Button>
      </div>
      {rows.length > 0 && (
        <ul className="space-y-2">
          {rows.map((r, i) => (
            <li key={r.id ?? `new-${i}`} className="flex items-center gap-2">
              <input aria-label={t('owner.name')} value={r.name} maxLength={40}
                onChange={(e) => setRows((prev) => prev.map((x, j) => j === i ? { ...x, name: e.target.value } : x))} className={`flex-1 min-w-0 ${input}`} />
              <input aria-label={t('owner.seatsOf', { name: r.name })} type="number" min={2} max={12} value={r.seats}
                onChange={(e) => setRows((prev) => prev.map((x, j) => j === i ? { ...x, seats: Number(e.target.value) } : x))} className={`w-20 ${input}`} />
              <button type="button" aria-label={t('owner.remove', { name: r.name })} onClick={() => setRows((prev) => prev.filter((_, j) => j !== i))}
                className="p-2 rounded-lg text-text-muted hover:text-danger"><Trash2 size={16} /></button>
            </li>
          ))}
        </ul>
      )}
      {error && <p role="alert" className="text-sm p-3 rounded-xl bg-red-50 text-danger">{error}</p>}
      <div className="flex gap-2">
        <Button onClick={save} isLoading={busy} disabled={rows.length === 0}>{t('owner.save')}</Button>
        {onCancel && <Button variant="ghost" onClick={onCancel}>{t('common:actions.cancel')}</Button>}
      </div>
    </section>
  );
}

/** Prenotazione di un tavolo: orario, durata, gioco, formato, persone e se accettare altri giocatori. */
function BookingSheet({ storeId, table, day, onClose, onBooked }: { storeId: number; table: PlayTableDay; day: string; onClose: () => void; onBooked: () => void }) {
  const { t } = useTranslation('tables');
  const { games, selectedGameId } = useGame();
  const [start, setStart] = useState('16:00');
  const [duration, setDuration] = useState(180);
  const [gameId, setGameId] = useState<number | ''>(selectedGameId ?? '');
  const [format, setFormat] = useState('');
  const [party, setParty] = useState(Math.min(2, table.seats));
  const [open, setOpen] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { date } = useFormat();

  const submit = async () => {
    setBusy(true);
    setError(null);
    try {
      await playTables.book(storeId, { tableId: table.id, date: day, start, durationMinutes: duration, gameId: gameId === '' ? null : gameId, format: format.trim() || undefined, partySize: party, openToOthers: open });
      onBooked();
    } catch (err) {
      setError(apiErrorMessage(err, t('actionError')));
    } finally {
      setBusy(false);
    }
  };

  const select = 'w-full mt-1 px-3 py-2.5 rounded-xl border border-border bg-surface-dark text-text text-sm';
  return (
    <BottomSheet open onClose={onClose} title={t('sheet.title', { table: table.name })}>
      <div className="space-y-3">
        <p className="text-sm text-text-secondary">{date(`${day}T12:00:00`, { weekday: 'long', day: 'numeric', month: 'long' })} · {t('seats', { count: table.seats })}</p>
        <div className="grid grid-cols-2 gap-3">
          <label className="text-xs text-text-secondary">{t('sheet.start')}
            <select value={start} onChange={(e) => setStart(e.target.value)} className={select}>
              {START_TIMES.map((s) => <option key={s} value={s}>{s}</option>)}
            </select>
          </label>
          <label className="text-xs text-text-secondary">{t('sheet.duration')}
            <select value={duration} onChange={(e) => setDuration(Number(e.target.value))} className={select}>
              {DURATIONS.map((m) => <option key={m} value={m}>{m < 60 ? t('sheet.minutes', { count: m }) : t('sheet.hours', { count: m / 60 })}</option>)}
            </select>
          </label>
        </div>
        <label className="block text-xs text-text-secondary">{t('sheet.game')}
          <select value={gameId} onChange={(e) => setGameId(e.target.value === '' ? '' : Number(e.target.value))} className={select}>
            <option value="">{t('sheet.anyGame')}</option>
            {games.map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
          </select>
        </label>
        <label className="block text-xs text-text-secondary">{t('sheet.format')}
          <input value={format} maxLength={60} onChange={(e) => setFormat(e.target.value)} placeholder={t('sheet.formatPlaceholder')} className={select} />
        </label>
        <label className="block text-xs text-text-secondary">{t('sheet.party')}
          <select value={party} onChange={(e) => setParty(Number(e.target.value))} className={select}>
            {Array.from({ length: table.seats }, (_, i) => i + 1).map((n) => <option key={n} value={n}>{t('sheet.people', { count: n })}</option>)}
          </select>
          <span className="block mt-1 text-[11px] text-text-muted">{t('sheet.partyHint')}</span>
        </label>
        <label className="flex items-start gap-2 text-sm text-text">
          <input type="checkbox" checked={open} onChange={(e) => setOpen(e.target.checked)} className="mt-1 w-4 h-4 accent-primary" />
          <span>{t('sheet.open', { count: table.seats - party })}<span className="block text-[11px] text-text-muted">{t('sheet.openHint')}</span></span>
        </label>
        {error && <p role="alert" className="text-sm p-3 rounded-xl bg-red-50 text-danger">{error}</p>}
        <Button className="w-full" onClick={submit} isLoading={busy}>{t('sheet.submit')}</Button>
        <p className="text-[11px] text-text-muted">{t('sheet.note')}</p>
      </div>
    </BottomSheet>
  );
}
