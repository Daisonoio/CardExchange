import { useEffect, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FileText } from 'lucide-react';
import { legal } from '../../api';
import { apiErrorMessage } from '../../utils/apiError';
import Button from '../ui/Button';

/**
 * Termini d'uso aggiornati: chi ha accettato una versione diversa da quella in vigore deve accettare la nuova
 * prima di continuare (la versione si cambia dall'amministrazione dei testi legali).
 */
export default function TermsUpdateGate({ children }: { children: ReactNode }) {
  const { t } = useTranslation('legal');
  const [status, setStatus] = useState<{ required: boolean; currentVersion: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    legal.termsStatus().then(({ data }) => setStatus(data)).catch(() => setStatus({ required: false, currentVersion: '' }));
  }, []);

  if (!status?.required) return <>{children}</>;

  const accept = async () => {
    setBusy(true);
    setError(null);
    try {
      await legal.acceptTerms();
      setStatus({ ...status, required: false });
    } catch (err) {
      setError(apiErrorMessage(err, t('termsUpdate.error')));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center px-4">
      <div className="w-full max-w-md bg-surface-card border border-border rounded-2xl p-6 space-y-4">
        <div className="w-12 h-12 rounded-full bg-primary/15 text-primary flex items-center justify-center"><FileText size={22} /></div>
        <h1 className="text-xl font-bold text-text">{t('termsUpdate.title')}</h1>
        <p className="text-sm text-text-secondary">{t('termsUpdate.body', { version: status.currentVersion })}</p>
        <div className="flex flex-wrap gap-3 text-sm font-semibold">
          <Link to="/terms" target="_blank" className="text-primary underline">{t('termsUpdate.readTerms')}</Link>
          <Link to="/privacy" target="_blank" className="text-primary underline">{t('termsUpdate.readPrivacy')}</Link>
        </div>
        {error && <p role="alert" className="text-sm text-danger">{error}</p>}
        <Button className="w-full" isLoading={busy} onClick={accept}>{t('termsUpdate.accept')}</Button>
        <p className="text-[11px] text-text-muted">{t('termsUpdate.note')}</p>
      </div>
    </div>
  );
}
