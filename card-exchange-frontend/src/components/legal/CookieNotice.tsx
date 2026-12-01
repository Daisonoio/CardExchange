import { useEffect, useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Cookie } from 'lucide-react';
import { legal } from '../../api';

const ACK_KEY = 'cookie-notice-ack';

/**
 * Avviso sui cookie in fondo alla pagina, finché non si chiude. Il testo è nella tabella dei testi legali
 * ("cookie-banner"): se lo si toglie dalla pubblicazione, l'avviso non compare. Solo strumenti tecnici:
 * nessuna scelta da raccogliere, solo informare (linee guida del Garante 2021).
 */
export default function CookieNotice() {
  const { t, i18n } = useTranslation('legal');
  const lang = i18n.language?.startsWith('en') ? 'en' : 'it';
  const [text, setText] = useState<string | null>(null);
  // Nelle pagine pubbliche non c'è la barra in basso: l'avviso sta in fondo
  const { pathname } = useLocation();
  const publicPage = /^\/(login|register|forgot-password|reset-password|verify-email|privacy|terms|cookies|legal|s\/|$)/.test(pathname);
  const [acked, setAcked] = useState(() => { try { return localStorage.getItem(ACK_KEY) === '1'; } catch { return false; } });

  useEffect(() => {
    if (acked) return;
    legal.get('cookie-banner', lang).then(({ data }) => setText(data.body)).catch(() => setText(null));
  }, [acked, lang]);

  if (acked || !text) return null;
  const close = () => { try { localStorage.setItem(ACK_KEY, '1'); } catch { /* solo per questa sessione */ } setAcked(true); };

  return (
    <div role="region" aria-label={t('nav.cookies')} className={`fixed z-[70] left-3 right-3 ${publicPage ? 'bottom-3' : 'bottom-[calc(6.5rem+env(safe-area-inset-bottom))]'} md:bottom-4 md:left-auto md:right-4 md:w-96 p-4 rounded-2xl bg-surface-card border border-border shadow-2xl shadow-black/50`}>
      <p className="flex gap-2 text-sm text-text-secondary"><Cookie size={18} className="text-primary shrink-0 mt-0.5" /><span>{text}</span></p>
      <div className="mt-3 flex items-center justify-between gap-3">
        <Link to="/cookies" className="text-xs font-semibold text-primary underline">{t('cookieNotice.more')}</Link>
        <button type="button" onClick={close} className="px-4 py-2 rounded-xl bg-primary text-on-primary text-sm font-semibold">{t('cookieNotice.ok')}</button>
      </div>
    </div>
  );
}
