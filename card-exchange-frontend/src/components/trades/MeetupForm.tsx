import { useEffect, useState } from 'react';
import { ShieldCheck, Store as StallIcon } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { formatDateTime } from '../../i18n/format';
import { meetups, type MeetupSpot } from '../../api';
import type { TradeMeetup } from '../../types';
import Button from '../ui/Button';

const formatTime = (iso: string) => formatDateTime(iso, { hour: '2-digit', minute: '2-digit' });

/** Primo orario utile alla bancarella: tra 35 minuti (arrotondato ai 5), non prima che apra. */
const firstStallSlot = (s: MeetupSpot) => {
  const from = Math.max(Date.now() + 35 * 60 * 1000, s.availableFrom ? new Date(s.availableFrom).getTime() : 0);
  return new Date(Math.ceil(from / (5 * 60 * 1000)) * 5 * 60 * 1000);
};
const spotKey = (s: MeetupSpot) => (s.kind === 'stall' ? `stall-${s.broadcastId}` : `store-${s.storeId}`);

/** Valore per <input type="datetime-local"> nel fuso del browser. */
const toLocalInput = (d: Date) => {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
};

export interface MeetupProposal {
  scheduledAt: string;
  locationName: string;
  address?: string;
  latitude?: number;
  longitude?: number;
  notes?: string;
  storeId?: number;
  broadcastId?: number;
}

/**
 * Luogo e data dell'incontro: luoghi consigliati (bancarella con "Sono qui" attivo, poi i negozi) con il primo già
 * scelto, data e ora, note. Si usa per proporre un appuntamento e quando si accetta uno scambio.
 */
export default function MeetupForm({ tradeOfferId, otherUsername, initial, submitLabel, busy, onSubmit, onCancel }: {
  tradeOfferId: number;
  otherUsername: string;
  /** Appuntamento attuale da modificare: il luogo resta quello finché non se ne sceglie un altro. */
  initial?: TradeMeetup;
  submitLabel?: string;
  busy: boolean;
  onSubmit: (proposal: MeetupProposal) => void;
  onCancel?: () => void;
}) {
  const { t } = useTranslation('trades');
  const [form, setForm] = useState<{ when: string; locationName: string; address: string; notes: string; latitude?: number; longitude?: number; storeId?: number; broadcastId?: number }>(() => {
    // Domani alle 17: un orario in cui i negozi sono aperti (si può cambiare)
    const suggested = new Date(Date.now() + 24 * 60 * 60 * 1000);
    suggested.setHours(17, 0, 0, 0);
    return {
      when: toLocalInput(suggested), locationName: initial?.locationName ?? '', address: initial?.address ?? '', notes: '',
      latitude: initial?.latitude, longitude: initial?.longitude, storeId: initial?.storeId ?? undefined,
    };
  });
  // Luoghi proposti: la bancarella con "Sono qui" attivo di uno dei due per prima, poi i negozi (partner per primi)
  const [spots, setSpots] = useState<MeetupSpot[]>([]);

  const pickStore = (s: MeetupSpot) => {
    if (s.kind === 'stall') {
      // Alla bancarella ci si vede mentre è lì: l'orario parte dal primo utile e non va oltre la chiusura
      setForm((f) => {
        const when = new Date(f.when);
        const until = s.availableUntil ? new Date(s.availableUntil) : null;
        const fits = !Number.isNaN(when.getTime()) && when >= firstStallSlot(s) && (!until || when <= until);
        return {
          ...f, locationName: s.name, address: s.address, latitude: s.latitude, longitude: s.longitude,
          storeId: undefined, broadcastId: s.broadcastId ?? undefined, when: fits ? f.when : toLocalInput(firstStallSlot(s)),
        };
      });
      return;
    }
    setForm((f) => ({ ...f, locationName: s.name, address: `${s.address}, ${s.city}`, latitude: s.latitude, longitude: s.longitude, storeId: s.storeId ?? undefined, broadcastId: undefined }));
  };

  useEffect(() => {
    let cancelled = false;
    meetups.suggestions(tradeOfferId).then(({ data }) => {
      if (cancelled) return;
      setSpots(data);
      // Nuovo appuntamento: il primo luogo consigliato è già scelto, si può cambiare o scrivere un altro luogo
      if (!initial && data.length > 0) pickStore(data[0]);
    }).catch(() => { if (!cancelled) setSpots([]); });
    return () => { cancelled = true; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [tradeOfferId]);

  const selectedStall = spots.find((s) => s.kind === 'stall' && s.broadcastId === form.broadcastId);

  const submit = () => onSubmit({
    scheduledAt: new Date(form.when).toISOString(),
    locationName: form.locationName.trim(),
    address: form.address.trim() || undefined,
    latitude: form.latitude,
    longitude: form.longitude,
    notes: form.notes.trim() || undefined,
    storeId: form.storeId,
    broadcastId: form.broadcastId,
  });

  return (
    <div className="space-y-2 pt-1">
      <label className="block text-xs font-semibold text-text-secondary">
        {t('meetup.form.when')}
        <input
          type="datetime-local"
          value={form.when}
          min={toLocalInput(new Date(Date.now() + 30 * 60 * 1000))}
          max={selectedStall?.availableUntil ? toLocalInput(new Date(selectedStall.availableUntil)) : undefined}
          onChange={(e) => setForm({ ...form, when: e.target.value })}
          className="mt-1 w-full px-3 py-2 rounded-xl border border-border text-sm"
        />
        {selectedStall?.availableUntil && (
          <span className="block mt-0.5 text-[11px] font-normal text-text-muted">{t('meetup.form.stallUntil', { time: formatTime(selectedStall.availableUntil) })}</span>
        )}
      </label>
      {spots.length > 0 && (
        <div>
          <p className="text-xs font-semibold text-text-secondary mb-1 flex items-center gap-1">
            <ShieldCheck size={13} className="text-green-600" /> {t(spots.some((s) => s.kind === 'stall') ? 'meetup.form.suggestedPlaces' : 'meetup.form.suggestedStores')}
          </p>
          <div className="space-y-1.5" role="radiogroup" aria-label={t(spots.some((s) => s.kind === 'stall') ? 'meetup.form.suggestedPlaces' : 'meetup.form.suggestedStores')}>
            {spots.map((s) => {
              const selected = s.kind === 'stall' ? form.broadcastId === s.broadcastId : form.storeId != null && form.storeId === s.storeId;
              if (s.kind === 'stall') return (
                <button
                  key={spotKey(s)}
                  type="button"
                  role="radio"
                  aria-checked={selected}
                  onClick={() => pickStore(s)}
                  className={`w-full text-left px-3 py-2 rounded-xl border transition-colors ${selected ? 'border-primary bg-primary/10' : 'border-primary/40 hover:border-primary'}`}
                >
                  <span className="flex items-center gap-2">
                    <StallIcon size={14} className="text-primary shrink-0" />
                    <span className="text-sm font-semibold text-text truncate">{s.name}</span>
                    <span className="text-[10px] font-semibold px-1.5 py-0.5 rounded-full bg-primary/15 text-primary shrink-0">
                      {s.isMine ? t('meetup.form.yourStall') : t('meetup.form.theirStall', { username: s.hostUsername })}
                    </span>
                  </span>
                  <span className="block text-[11px] text-text-muted">
                    {s.address && <>{s.address} · </>}
                    {s.availableUntil && t('meetup.form.stallUntil', { time: formatTime(s.availableUntil) })}
                    {!s.isMine && s.distanceFromMeKm != null && <> · {t('meetup.form.fromYou', { km: s.distanceFromMeKm })}</>}
                  </span>
                </button>
              );
              return (
                <button
                  key={spotKey(s)}
                  type="button"
                  role="radio"
                  aria-checked={selected}
                  onClick={() => pickStore(s)}
                  className={`w-full text-left px-3 py-2 rounded-xl border transition-colors ${selected ? 'border-primary bg-primary/5' : 'border-border hover:border-primary/40'}`}
                >
                  <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
                    <span className="text-sm font-semibold text-text">{s.name}</span>
                    {s.isPartner && <span className="text-[10px] font-semibold px-1.5 py-0.5 rounded-full bg-green-50 text-green-700 shrink-0">{t('meetup.form.partner')}</span>}
                    {s.isTradeStore && <span className="text-[10px] font-semibold px-1.5 py-0.5 rounded-full bg-primary/15 text-primary shrink-0">{t('storeFill.meetupBadge')}</span>}
                    {s.isMyHomeStore && <span className="text-[10px] font-semibold px-1.5 py-0.5 rounded-full bg-primary/15 text-primary shrink-0">{t('stores:home.meetupBadge')}</span>}
                  </span>
                  <span className="block text-[11px] text-text-muted">
                    {s.address}, {s.city}
                    {s.distanceFromMeKm != null && <> · {t('meetup.form.fromYou', { km: s.distanceFromMeKm })}</>}
                    {s.distanceFromOtherKm != null && <> · {t('meetup.form.fromOther', { km: s.distanceFromOtherKm, username: otherUsername })}</>}
                  </span>
                  {s.openingHours && <span className="block text-[11px] text-text-muted truncate">{s.openingHours}</span>}
                </button>
              );
            })}
          </div>
        </div>
      )}
      <label className="block text-xs font-semibold text-text-secondary">
        {t('meetup.form.place')}
        <input
          value={form.locationName}
          onChange={(e) => setForm({ ...form, locationName: e.target.value, latitude: undefined, longitude: undefined, storeId: undefined, broadcastId: undefined })}
          maxLength={200}
          placeholder={t('meetup.form.placePlaceholder')}
          className="mt-1 w-full px-3 py-2 rounded-xl border border-border text-sm"
        />
      </label>
      <input
        value={form.address}
        onChange={(e) => setForm({ ...form, address: e.target.value })}
        maxLength={300}
        placeholder={t('meetup.form.addressPlaceholder')}
        className="w-full px-3 py-2 rounded-xl border border-border text-sm"
      />
      <input
        value={form.notes}
        onChange={(e) => setForm({ ...form, notes: e.target.value })}
        maxLength={500}
        placeholder={t('meetup.form.notesPlaceholder')}
        className="w-full px-3 py-2 rounded-xl border border-border text-sm"
      />
      <div className="grid grid-cols-2 gap-1.5">
        {onCancel && <Button size="sm" variant="outline" onClick={onCancel} disabled={busy}>{t('common:actions.cancel')}</Button>}
        <Button size="sm" className={onCancel ? '' : 'col-span-2'} onClick={submit} isLoading={busy} disabled={!form.when || !form.locationName.trim()}>{submitLabel ?? t('meetup.form.submit')}</Button>
      </div>
    </div>
  );
}
