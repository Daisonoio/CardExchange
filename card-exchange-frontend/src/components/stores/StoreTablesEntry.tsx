import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ChevronRight, Dices } from 'lucide-react';
import { playTables } from '../../api';
import type { TablesDay } from '../../types';

/** Nella scheda del negozio, per chi la visita: accesso ai tavoli da gioco, solo se il negozio ne ha. */
export default function StoreTablesEntry({ storeId }: { storeId: number }) {
  const { t } = useTranslation('tables');
  const [day, setDay] = useState<TablesDay | null>(null);
  // Partite di oggi non ancora finite con posti liberi, calcolate all'arrivo dei dati
  const [openSeats, setOpenSeats] = useState(0);

  useEffect(() => {
    playTables.day(storeId).then(({ data }) => {
      const now = Date.now();
      setOpenSeats(data.tables.flatMap((x) => x.bookings)
        .filter((b) => b.openToOthers && b.freeSeats > 0 && new Date(b.endsAt).getTime() > now).length);
      setDay(data);
    }).catch(() => setDay(null));
  }, [storeId]);

  if (!day || day.tables.length === 0) return null;
  return (
    <Link to={`/stores/${storeId}/tables`} className="flex items-center gap-3 p-3 rounded-xl bg-surface-card border border-border hover:border-primary/40">
      <Dices size={18} className="shrink-0 text-primary" />
      <span className="min-w-0 flex-1">
        <strong className="block text-sm text-text">{t('entry.title')}</strong>
        <span className="text-xs text-text-secondary">
          {openSeats > 0 ? t('entry.openToday', { count: openSeats }) : t('entry.hint', { count: day.tables.length })}
        </span>
      </span>
      <ChevronRight size={16} className="text-text-muted shrink-0" />
    </Link>
  );
}
