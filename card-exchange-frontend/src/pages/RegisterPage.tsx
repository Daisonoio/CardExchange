import { useEffect, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { ArrowLeft, Mail } from 'lucide-react';
import { auth, referrals, stores } from '../api';
import GoogleSignIn from '../components/auth/GoogleSignIn';
import { clearStoredReferral, getStoredReferral } from '../utils/referral';
import { clearStoredStoreSlug, getStoredStoreSlug, getStoredStoreSource } from '../utils/storeAttribution';
import { takeReturnTo } from '../utils/returnTo';
import { MINIMUM_AGE, ageFromIsoDate, todayIso } from '../utils/age';
import { USERNAME_RULE, passwordProblem } from '../utils/accountRules';
import { apiErrorMessage } from '../utils/apiError';
import { Trans, useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import Input from '../components/ui/Input';
import Button from '../components/ui/Button';
import BrandLogo from '../components/brand/BrandLogo';
import LegalLinks from '../components/layout/LegalLinks';

export default function RegisterPage() {
  const { t } = useTranslation('auth');
  const { register } = useAuth();
  const navigate = useNavigate();
  // Prima si sceglie come registrarsi (Google o email); ?metodo=email apre subito il modulo
  const [searchParams, setSearchParams] = useSearchParams();
  const method = searchParams.get('metodo') === 'email' ? 'email' : 'choose';
  const chooseEmail = () => setSearchParams((p) => { p.set('metodo', 'email'); return p; });
  const backToChoice = () => setSearchParams((p) => { p.delete('metodo'); return p; });
  // Senza Google configurato, in produzione la scelta non serve: si va al modulo con l'email
  const [googleEnabled, setGoogleEnabled] = useState<boolean | null>(null);
  useEffect(() => {
    auth.providers().then(({ data }) => setGoogleEnabled(!!data.google?.clientId)).catch(() => setGoogleEnabled(false));
  }, []);
  const showChoice = method === 'choose' && !(googleEnabled === false && !import.meta.env.DEV);
  const [form, setForm] = useState({
    email: '',
    username: '',
    firstName: '',
    lastName: '',
    password: '',
    confirmPassword: '',
    birthDate: '',
  });
  const [error, setError] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  // Invito: il codice è stato salvato all'apertura del link (?ref=)
  const [referralCode] = useState(() => getStoredReferral());
  // Arrivo dal QR di un negozio (/s/:slug): ci si iscrive "da" quel negozio e lo si segue
  const [storeSlug] = useState(() => getStoredStoreSlug());
  const [acceptTerms, setAcceptTerms] = useState(false);
  const { t: tLegal } = useTranslation('legal');
  const [fromStore, setFromStore] = useState<string | null>(null);
  useEffect(() => {
    if (!storeSlug) return;
    stores.bySlug(storeSlug).then(({ data }) => setFromStore(data.name)).catch(() => clearStoredStoreSlug());
  }, [storeSlug]);
  const [invitedBy, setInvitedBy] = useState<string | null>(null);

  useEffect(() => {
    if (!referralCode) return;
    referrals.lookup(referralCode).then(({ data }) => setInvitedBy(data.username)).catch(() => clearStoredReferral());
  }, [referralCode]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');

    if (form.password !== form.confirmPassword) {
      setError(t('passwordMismatch'));
      return;
    }

    if (!USERNAME_RULE.test(form.username)) {
      setError(t('register.usernameRule'));
      return;
    }

    const problem = passwordProblem(form.password);
    if (problem) {
      setError(t(`register.passwordProblem.${problem}`));
      return;
    }

    if (!form.birthDate) {
      setError(t('register.birthDateRequired'));
      return;
    }
    if (ageFromIsoDate(form.birthDate) < MINIMUM_AGE) {
      setError(t('register.underage', { age: MINIMUM_AGE }));
      return;
    }

    setIsLoading(true);
    try {
      await register({
        email: form.email,
        username: form.username,
        firstName: form.firstName,
        lastName: form.lastName,
        password: form.password,
        confirmPassword: form.confirmPassword,
        birthDate: form.birthDate,
        referralCode: invitedBy && referralCode ? referralCode : undefined,
        storeSlug: fromStore && storeSlug ? storeSlug : undefined,
        storeSource: fromStore && storeSlug ? getStoredStoreSource() : undefined,
        acceptTerms,
      });
      clearStoredReferral();
      clearStoredStoreSlug();
      // Primo accesso guidato: posizione, 5 carte cercate, subito chi le ha vicino
      // Dalla vetrina di un negozio si torna alla prenotazione; altrimenti il primo accesso guidato
      navigate(takeReturnTo() ?? '/welcome');
    } catch (err: unknown) {
      // Il server spiega il motivo (email già usata, password non valida…): si mostra quello
      setError(apiErrorMessage(err, t('register.failed')));
    } finally {
      setIsLoading(false);
    }
  };

  const set = (field: string) => (e: React.ChangeEvent<HTMLInputElement>) =>
    setForm({ ...form, [field]: e.target.value });

  return (
    <div className="min-h-screen flex flex-col items-center justify-center px-4 py-8 bg-gradient-to-b from-primary/5 to-surface-dark">
      <div className="w-full max-w-sm">
        <div className="text-center mb-6">
          <div className="flex justify-center mb-4">
            <BrandLogo layout="horizontal" theme="dark" height={44} />
          </div>
          <h1 className="text-2xl font-bold text-text">{t('register.title')}</h1>
          <p className="text-sm text-text-secondary mt-1">{t('register.subtitle')}</p>
          {fromStore && (
            <p className="mt-3 inline-block px-3 py-1.5 rounded-full bg-primary/10 text-sm text-text">
              <Trans t={t} i18nKey="register.fromStore" values={{ store: fromStore }} components={{ strong: <strong /> }} />
            </p>
          )}
          {invitedBy && (
            <p className="mt-3 inline-block px-3 py-1.5 rounded-full bg-secondary/20 text-sm text-text">
              <Trans t={t} i18nKey="register.invitedBy" values={{ username: invitedBy }} components={{ strong: <strong /> }} />
            </p>
          )}
        </div>

        {showChoice ? (
          <div className="bg-surface-card rounded-2xl p-6 shadow-sm border border-border/50 space-y-4">
            <h2 className="text-base font-bold text-text text-center">{t('register.chooseTitle')}</h2>
            <div className="space-y-2">
              <GoogleSignIn
                variant="plain"
                text="signup_with"
                fallback={
                  <div className="space-y-1.5">
                    <button type="button" disabled
                      className="w-full py-3 rounded-full border border-border text-sm font-semibold text-text-muted cursor-not-allowed">
                      {t('register.withGoogle')}
                    </button>
                    {/* Solo in sviluppo: in produzione senza Google si va direttamente al modulo */}
                    <p className="text-[11px] text-text-muted text-center">{t('google.notConfigured')}</p>
                  </div>
                }
              />
              <p className="text-[11px] text-text-muted text-center">{t('register.googleNote')}</p>
            </div>
            <div className="flex items-center gap-3 text-xs text-text-muted">
              <span className="flex-1 h-px bg-border" />{t('google.or')}<span className="flex-1 h-px bg-border" />
            </div>
            <Button type="button" variant="outline" className="w-full" onClick={chooseEmail}>
              <Mail size={16} /> {t('register.withEmail')}
            </Button>
          </div>
        ) : (
        <form onSubmit={handleSubmit} className="bg-surface-card rounded-2xl p-6 shadow-sm border border-border/50 space-y-3">
          {googleEnabled !== false || import.meta.env.DEV ? (
            <button type="button" onClick={backToChoice} className="inline-flex items-center gap-1 text-sm text-primary font-semibold hover:underline">
              <ArrowLeft size={14} /> {t('register.otherMethods')}
            </button>
          ) : null}
          {error && (
            <div className="px-4 py-3 rounded-xl bg-red-50 text-danger text-sm">{error}</div>
          )}

          <div className="grid grid-cols-2 gap-3">
            <Input label={t('register.firstName')} value={form.firstName} onChange={set('firstName')} required />
            <Input label={t('register.lastName')} value={form.lastName} onChange={set('lastName')} required />
          </div>

          <div>
            <Input
              label={t('register.birthDate')}
              type="date"
              value={form.birthDate}
              onChange={set('birthDate')}
              max={todayIso()}
              min="1900-01-01"
              autoComplete="bday"
              required
            />
            <p className="text-[11px] text-text-muted mt-1">{t('register.birthDateHint', { age: MINIMUM_AGE })}</p>
          </div>

          <Input
            label={t('register.username')}
            value={form.username}
            onChange={set('username')}
            placeholder={t('register.usernamePlaceholder')}
            autoComplete="username"
            required
          />
          <p className="text-[11px] text-text-muted -mt-2">{t('register.usernameHint')}</p>

          <Input
            label={t('email')}
            type="email"
            value={form.email}
            onChange={set('email')}
            placeholder={t('emailPlaceholder')}
            autoComplete="email"
            required
          />

          <Input
            label={t('password')}
            type="password"
            value={form.password}
            onChange={set('password')}
            placeholder={t('register.passwordPlaceholder')}
            autoComplete="new-password"
            required
          />
          <p className="text-[11px] text-text-muted -mt-2">{t('register.passwordHint')}</p>

          <Input
            label={t('register.confirmPassword')}
            type="password"
            value={form.confirmPassword}
            onChange={set('confirmPassword')}
            autoComplete="new-password"
            required
          />

          <label htmlFor="accept-terms" className="flex items-start gap-2.5 text-sm text-text-secondary">
            <input
              id="accept-terms"
              type="checkbox"
              checked={acceptTerms}
              onChange={(e) => setAcceptTerms(e.target.checked)}
              required
              className="mt-0.5 w-4 h-4 accent-primary shrink-0"
            />
            <span>
              <Trans
                t={tLegal}
                i18nKey="register.accept"
                components={{
                  terms: <Link to="/terms" target="_blank" className="text-primary font-semibold hover:underline" />,
                  privacy: <Link to="/privacy" target="_blank" className="text-primary font-semibold hover:underline" />,
                }}
              />
            </span>
          </label>

          <Button type="submit" isLoading={isLoading} className="w-full" disabled={!acceptTerms}>
            {t('register.submit')}
          </Button>
        </form>
        )}

        <p className="text-center text-sm text-text-secondary mt-6">
          {t('register.haveAccount')}{' '}
          <Link to="/login" className="text-primary font-semibold hover:underline">
            {t('register.login')}
          </Link>
        </p>
        <LegalLinks />
      </div>
    </div>
  );
}
