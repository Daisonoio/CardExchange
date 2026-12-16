import { useState } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { Trans, useTranslation } from 'react-i18next';
import type { GoogleNeedsRegistration } from '../api';
import { useAuth } from '../context/AuthContext';
import { apiErrorMessage } from '../utils/apiError';
import { clearStoredReferral, getStoredReferral } from '../utils/referral';
import { MINIMUM_AGE } from '../utils/age';
import { clearStoredStoreSlug, getStoredStoreSlug, getStoredStoreSource } from '../utils/storeAttribution';
import { takeReturnTo } from '../utils/returnTo';
import AuthShell from '../components/layout/AuthShell';
import Button from '../components/ui/Button';
import Input from '../components/ui/Input';

/** Primo accesso con Google: Google dà nome ed email, qui si scelgono username e data di nascita e si accettano i termini. */
export default function GoogleCompletePage() {
  const { t } = useTranslation('auth');
  const { t: tLegal } = useTranslation('legal');
  const navigate = useNavigate();
  const { completeGoogleRegistration } = useAuth();
  const state = useLocation().state as (GoogleNeedsRegistration & { credential: string }) | null;
  const [username, setUsername] = useState(state?.suggestedUsername ?? '');
  const [birthDate, setBirthDate] = useState('');
  const [acceptTerms, setAcceptTerms] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (!state?.credential) return <Navigate to="/login" replace />;

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await completeGoogleRegistration({
        credential: state.credential, username: username.trim(), birthDate, acceptTerms,
        referralCode: getStoredReferral() ?? undefined, storeSlug: getStoredStoreSlug() ?? undefined, storeSource: getStoredStoreSource(),
      });
      clearStoredReferral();
      clearStoredStoreSlug();
      navigate(takeReturnTo() ?? '/welcome', { replace: true });
    } catch (err) {
      setError(apiErrorMessage(err, t('register.failed')));
    } finally {
      setBusy(false);
    }
  };

  return (
    <AuthShell subtitle={t('google.completeSubtitle', { email: state.email })}>
      <form onSubmit={submit} className="space-y-4">
        <p className="text-sm text-text-secondary">{t('google.completeIntro', { name: state.firstName ?? '' })}</p>
        <Input label={t('register.username')} value={username} onChange={(e) => setUsername(e.target.value)}
          placeholder={t('register.usernamePlaceholder')} autoComplete="username" required minLength={3} maxLength={50} />
        <Input label={t('register.birthDate')} type="date" value={birthDate} onChange={(e) => setBirthDate(e.target.value)} required
          max={new Date().toISOString().slice(0, 10)} />
        <p className="text-[11px] text-text-muted -mt-2">{t('register.birthDateHint', { age: MINIMUM_AGE })}</p>
        <label htmlFor="google-terms" className="flex items-start gap-2.5 text-sm text-text-secondary">
          <input id="google-terms" type="checkbox" checked={acceptTerms} onChange={(e) => setAcceptTerms(e.target.checked)} required
            className="mt-0.5 w-4 h-4 accent-primary shrink-0" />
          <span>
            <Trans t={tLegal} i18nKey="register.accept" components={{
              terms: <Link to="/terms" target="_blank" className="text-primary font-semibold hover:underline" />,
              privacy: <Link to="/privacy" target="_blank" className="text-primary font-semibold hover:underline" />,
            }} />
          </span>
        </label>
        {error && <p role="alert" className="text-sm text-danger">{error}</p>}
        <Button type="submit" isLoading={busy} className="w-full" disabled={!username.trim() || !birthDate || !acceptTerms}>
          {t('google.completeSubmit')}
        </Button>
      </form>
    </AuthShell>
  );
}
