import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Check, Lightbulb, Rocket } from 'lucide-react';
import { gettingStarted } from '../../api';
import type { GettingStarted as Data } from '../../types';
import { useAuth } from '../../context/AuthContext';

const WISHLIST_TARGET = 3;
const SNOOZE_DAYS = 14;

/** Valore salvato in questo browser, per utente (lista nascosta, consigli rimandati). */
function useLocal<T>(key: string, initial: T) {
  const [value, setValue] = useState<T>(() => {
    try { const raw = localStorage.getItem(key); return raw ? (JSON.parse(raw) as T) : initial; } catch { return initial; }
  });
  const save = (v: T) => {
    setValue(v);
    try { localStorage.setItem(key, JSON.stringify(v)); } catch { /* storage non disponibile */ }
  };
  return [value, save] as const;
}

/**
 * In cima alla Home del collezionista: "Primi passi" con l'avanzamento (zona, wishlist, carte da scambiare, negozio di casa,
 * notifiche, primo scambio) e un consiglio del momento calcolato sui suoi dati. Entrambi si possono nascondere o rimandare.
 */
export default function GettingStarted() {
  const { t } = useTranslation('home');
  const { user } = useAuth();
  const [data, setData] = useState<Data | null>(null);
  const [now, setNow] = useState(0);
  const [hidden, setHidden] = useLocal<boolean>(`cardexchange:getting-started-hidden:${user?.id}`, false);
  const [snoozed, setSnoozed] = useLocal<Record<string, number>>(`cardexchange:home-tips-snoozed:${user?.id}`, {});

  useEffect(() => {
    gettingStarted.get().then(({ data }) => { setData(data); setNow(Date.now()); }).catch(() => setData(null));
  }, []);

  if (!data) return null;
  const s = data.steps;
  const steps = [
    { key: 'location', done: s.location, to: '/profile/edit', title: t('start.location'), hint: t('start.locationHint') },
    { key: 'wishlist', done: s.wishlist >= WISHLIST_TARGET, to: '/wishlist', title: t('start.wishlist', { count: WISHLIST_TARGET }),
      hint: t('start.wishlistHint', { have: Math.min(s.wishlist, WISHLIST_TARGET), total: WISHLIST_TARGET }) },
    { key: 'tradeable', done: s.tradeable > 0, to: '/collection', title: t('start.tradeable'), hint: t('start.tradeableHint') },
    { key: 'homeStore', done: s.homeStore, to: '/local', title: t('start.homeStore'), hint: t('start.homeStoreHint') },
    { key: 'notifications', done: s.notifications, to: '/profile', title: t('start.notifications'), hint: t('start.notificationsHint') },
    { key: 'firstTrade', done: s.firstTrade, to: '/matchmaking', title: t('start.firstTrade'), hint: t('start.firstTradeHint') },
  ].sort((a, b) => Number(a.done) - Number(b.done));
  const done = steps.filter((x) => x.done).length;
  const percent = Math.round((done / steps.length) * 100);
  const tip = data.tips.find((x) => !(snoozed[x.key] > now));

  return (
    <div className="space-y-3 mb-4">
      {!hidden && done < steps.length && (
        <section className="rounded-2xl border border-border bg-surface-card p-4 space-y-3">
          <div className="flex items-start justify-between gap-2">
            <div>
              <h2 className="text-sm font-bold text-text flex items-center gap-1.5"><Rocket size={16} className="text-primary" /> {t('start.title', { percent })}</h2>
              <p className="text-xs text-text-secondary">{t('start.subtitle')}</p>
            </div>
            <button type="button" onClick={() => setHidden(true)} className="text-[11px] text-text-muted hover:underline shrink-0">{t('start.hide')}</button>
          </div>
          <div className="h-2 rounded-full bg-surface-dark overflow-hidden" role="progressbar" aria-valuenow={percent} aria-valuemin={0} aria-valuemax={100}>
            <div className="h-full bg-primary transition-all" style={{ width: `${percent}%` }} />
          </div>
          <ul className="space-y-1">
            {steps.map((x) => (
              <li key={x.key}>
                <Link to={x.to} className={`flex items-start gap-2.5 p-2 rounded-xl hover:bg-surface-dark/60 ${x.done ? 'opacity-60' : ''}`}>
                  <span className={`mt-0.5 w-5 h-5 rounded-full grid place-items-center shrink-0 ${x.done ? 'bg-green-500 text-white' : 'border-2 border-border'}`}>
                    {x.done && <Check size={13} />}
                  </span>
                  <span className="min-w-0">
                    <span className={`block text-sm font-semibold ${x.done ? 'line-through text-text-secondary' : 'text-text'}`}>{x.title}</span>
                    {!x.done && <span className="block text-xs text-text-secondary">{x.hint}</span>}
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        </section>
      )}

      {tip && (
        <section className="rounded-2xl border border-amber-400/40 bg-amber-400/10 p-4 space-y-2">
          <p className="text-[11px] font-semibold uppercase tracking-wide text-amber-400 flex items-center gap-1.5"><Lightbulb size={13} /> {t('start.tipLabel')}</p>
          <p className="text-sm font-bold text-text">{tip.title}</p>
          <p className="text-xs text-text-secondary">{tip.body}</p>
          <div className="flex items-center gap-3 pt-1">
            <Link to={tip.path} className="px-3 py-1.5 rounded-xl bg-primary text-on-primary text-sm font-semibold">{t('start.go')}</Link>
            <button type="button" onClick={() => setSnoozed({ ...snoozed, [tip.key]: Date.now() + SNOOZE_DAYS * 86_400_000 })}
              className="text-xs text-text-muted hover:underline">{t('start.later')}</button>
          </div>
        </section>
      )}
    </div>
  );
}
