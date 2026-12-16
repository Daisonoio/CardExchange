import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, ChevronRight, Dices, Loader2 } from 'lucide-react';
import { playTables } from '../api';
import type { MyTableBooking } from '../types';
import { useFormat } from '../i18n/format';
import BackButton from '../components/ui/BackButton';
import EmptyState from '../components/ui/EmptyState';

/** I miei tavoli in programma, in tutti i negozi: quelli che ho prenotato e quelli a cui partecipo. */
export default function MyTablesPage() {
  const { t } = useTranslation('tables');
  const { dateTime, time } = useFormat();
  const [items, setItems] = useState<MyTableBooking[] | null>(null);

  useEffect(() => {
    playTables.mine().then(({ data }) => setItems(data)).catch(() => setItems([]));
  }, []);

  const status = (m: MyTableBooking) => {
    const b = m.booking;
    if (b.isHost) {
      const pending = b.seats?.filter((s) => s.status === 'Pending').length ?? 0;
      return pending > 0 ? t('mine.hostPending', { count: pending }) : t('mine.host');
    }
    return b.mySeatStatus === 'Pending' ? t('me.pending') : t('mine.joined');
  };

  return (
    <div className="max-w-2xl mx-auto space-y-4 pb-24">
      <div className="flex items-center gap-2">
        <BackButton fallback="/profile" className="p-1.5 -ml-1.5 rounded-lg hover:bg-surface-hover" aria-label={t('common:actions.back')}><ArrowLeft size={20} /></BackButton>
        <h1 className="text-xl font-bold text-text flex items-center gap-2"><Dices size={20} className="text-primary" /> {t('mine.title')}</h1>
      </div>
      {items === null && <div className="flex justify-center py-16"><Loader2 className="animate-spin text-primary" /></div>}
      {items?.length === 0 && <EmptyState icon={Dices} title={t('mine.empty')} description={t('mine.emptyHint')} />}
      {items && items.length > 0 && (
        <ul className="space-y-2">
          {items.map((m) => {
            const d = new Date(m.booking.startsAt);
            const day = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
            return (
              <li key={m.booking.id}>
                <Link to={`/stores/${m.storeId}/tables?giorno=${day}`} className="flex items-center gap-3 p-3 rounded-xl bg-surface-card border border-border hover:border-primary/40">
                  <div className="flex-1 min-w-0">
                    <p className="text-sm font-semibold text-text truncate">{m.storeName} · {m.tableName}</p>
                    <p className="text-xs text-text-secondary">{dateTime(m.booking.startsAt, { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })}–{time(m.booking.endsAt)}{m.booking.format ? ` · ${m.booking.format}` : ''}</p>
                    <p className="text-xs text-primary font-semibold">{status(m)}</p>
                  </div>
                  <ChevronRight size={16} className="text-text-muted shrink-0" />
                </Link>
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
