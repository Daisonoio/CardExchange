import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Info } from 'lucide-react';
import { catalog, legal } from '../../api';
import { useFormat } from '../../i18n/format';

// Una sola richiesta per testo e per stato, condivisa da tutti gli avvisi della pagina
const texts = new Map<string, Promise<string | null>>();
let status: Promise<string | null> | null = null;

const loadText = (key: string, lang: string) => {
  const id = `${key}:${lang}`;
  if (!texts.has(id)) texts.set(id, legal.get(key, lang).then(({ data }) => data.body).catch(() => null));
  return texts.get(id)!;
};
const loadUpdatedAt = () => {
  status ??= catalog.syncStatus().then(({ data }) => data.pricesUpdatedAt ?? null).catch(() => null);
  return status;
};

/**
 * Avviso sui prezzi: indicativi, aggiornati una volta al giorno, possono non mostrare un rialzo improvviso.
 * Il testo è nei testi legali ("price-notice", "reservation-price-notice"), modificabile da /admin/legal:
 * se lo si toglie dalla pubblicazione l'avviso non compare. Accanto, la data dell'ultimo aggiornamento.
 */
export default function PriceNotice({ textKey = 'price-notice', tone = 'subtle', className = '' }: {
  textKey?: 'price-notice' | 'reservation-price-notice';
  /** subtle: riga discreta; warning: riquadro ambra; plain: solo testo (dentro un altro riquadro). */
  tone?: 'subtle' | 'warning' | 'plain';
  className?: string;
}) {
  const { t, i18n } = useTranslation('legal');
  const { dateTime } = useFormat();
  const lang = i18n.language?.startsWith('en') ? 'en' : 'it';
  const [text, setText] = useState<string | null>(null);
  const [updatedAt, setUpdatedAt] = useState<string | null>(null);

  useEffect(() => {
    let alive = true;
    loadText(textKey, lang).then((v) => { if (alive) setText(v); });
    loadUpdatedAt().then((v) => { if (alive) setUpdatedAt(v); });
    return () => { alive = false; };
  }, [textKey, lang]);

  if (!text) return null;
  const when = updatedAt
    ? t('priceNotice.updated', { when: dateTime(updatedAt, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }) })
    : null;

  if (tone === 'plain') {
    return <p className={`text-xs ${className}`}>{text}{when && <span className="block mt-1 font-semibold">{when}</span>}</p>;
  }
  const box = tone === 'warning'
    ? 'p-3 rounded-xl border border-amber-300 bg-amber-50 text-amber-900'
    : 'px-3 py-2 rounded-xl bg-surface-card border border-border text-text-secondary';
  return (
    <div role="note" className={`flex gap-2 text-xs ${box} ${className}`}>
      <Info size={15} className={`shrink-0 mt-0.5 ${tone === 'warning' ? '' : 'text-primary'}`} />
      <p>{text}{when && <span className="block mt-0.5 font-semibold">{when}</span>}</p>
    </div>
  );
}
