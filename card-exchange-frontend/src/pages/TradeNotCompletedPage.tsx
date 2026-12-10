import { useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft } from 'lucide-react';
import { tradeOffers, type TradeFailureReason } from '../api';
import { apiErrorMessage } from '../utils/apiError';
import Button from '../components/ui/Button';
import BackButton from '../components/ui/BackButton';

const REASONS: TradeFailureReason[] = ['OtherNoShow', 'OtherWithdrew', 'CardsNotAsDescribed', 'NoAgreement', 'IChangedMind', 'Safety', 'Other'];

/** Perché uno scambio accettato non si è concluso: il motivo è obbligatorio, per "Altro" serve una spiegazione. */
export default function TradeNotCompletedPage() {
  const { t } = useTranslation('trades');
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const otherUsername = (useLocation().state as { otherUsername?: string } | null)?.otherUsername;
  const [reason, setReason] = useState<TradeFailureReason | null>(null);
  const [details, setDetails] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  const needsDetails = reason === 'Other';
  const canSend = !!reason && (!needsDetails || details.trim().length >= 10);

  const send = async () => {
    if (!reason) return;
    setBusy(true);
    setError(null);
    try {
      await tradeOffers.notCompleted(Number(id), reason, details.trim() || undefined);
      setDone(true);
    } catch (err) {
      setError(apiErrorMessage(err, t('outcome.form.error')));
    } finally {
      setBusy(false);
    }
  };

  if (done) {
    return (
      <div className="max-w-md mx-auto py-12 text-center space-y-4">
        <h1 className="text-xl font-bold text-text">{t('outcome.form.thanksTitle')}</h1>
        <p className="text-sm text-text-secondary">{reason === 'Safety' ? t('outcome.form.thanksSafety') : t('outcome.form.thanks')}</p>
        <Button className="w-full" onClick={() => navigate('/trades', { replace: true })}>{t('outcome.form.backToTrades')}</Button>
      </div>
    );
  }

  return (
    <div className="max-w-md mx-auto pb-24 space-y-4">
      <div className="flex items-center gap-3">
        <BackButton fallback={'/trades'} aria-label={t('common:actions.back')} className="w-9 h-9 rounded-full bg-surface-card border border-border flex items-center justify-center shrink-0">
          <ArrowLeft size={18} />
        </BackButton>
        <h1 className="text-xl font-bold text-text">{t('outcome.form.title')}</h1>
      </div>
      <p className="text-sm text-text-secondary">
        {otherUsername ? t('outcome.form.introWith', { username: `@${otherUsername}` }) : t('outcome.form.intro')}
      </p>

      <fieldset className="space-y-2">
        <legend className="text-xs font-semibold text-text-secondary mb-1">{t('outcome.form.reasonLabel')}</legend>
        {REASONS.map((r) => (
          <label key={r} className={`flex items-start gap-3 p-3 rounded-xl border cursor-pointer ${reason === r ? 'border-primary bg-primary/10' : 'border-border bg-surface-card'}`}>
            <input type="radio" name="reason" value={r} checked={reason === r} onChange={() => setReason(r)} className="mt-0.5 w-4 h-4 accent-primary" />
            <span className="text-sm text-text">{t(`outcome.reasons.${r}`)}</span>
          </label>
        ))}
      </fieldset>

      <label className="block text-xs font-semibold text-text-secondary">
        {needsDetails ? t('outcome.form.detailsRequired') : t('outcome.form.detailsOptional')}
        <textarea value={details} onChange={(e) => setDetails(e.target.value)} rows={4} maxLength={1000}
          placeholder={t('outcome.form.detailsPlaceholder')}
          className="mt-1 w-full px-3 py-2 rounded-xl border border-border text-sm font-normal text-text resize-none" />
      </label>
      {reason === 'Safety' && <p className="text-xs text-amber-800 bg-amber-50 border border-amber-200 rounded-xl p-3">{t('outcome.form.safetyNote')}</p>}
      <p className="text-[11px] text-text-muted">{t('outcome.form.privacy')}</p>

      {error && <p className="text-sm text-danger">{error}</p>}
      <Button className="w-full" onClick={send} isLoading={busy} disabled={!canSend}>{t('outcome.form.submit')}</Button>
    </div>
  );
}
