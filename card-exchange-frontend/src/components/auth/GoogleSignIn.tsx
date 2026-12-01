import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { auth } from '../../api';
import { useAuth } from '../../context/AuthContext';
import { apiErrorMessage } from '../../utils/apiError';

interface GoogleIdApi {
  accounts: {
    id: {
      initialize: (o: { client_id: string; callback: (r: { credential: string }) => void; ux_mode?: string; auto_select?: boolean }) => void;
      renderButton: (el: HTMLElement, o: Record<string, unknown>) => void;
    };
  };
}
declare global { interface Window { google?: GoogleIdApi } }

const SCRIPT_SRC = 'https://accounts.google.com/gsi/client';
let scriptPromise: Promise<void> | null = null;
function loadGoogleScript() {
  if (window.google?.accounts?.id) return Promise.resolve();
  scriptPromise ??= new Promise<void>((resolve, reject) => {
    const s = document.createElement('script');
    s.src = SCRIPT_SRC;
    s.async = true;
    s.defer = true;
    s.onload = () => resolve();
    s.onerror = () => { scriptPromise = null; reject(new Error('google script')); };
    document.head.appendChild(s);
  });
  return scriptPromise;
}

/**
 * Pulsante "Continua con Google" (Google Identity Services). Compare solo se il server ha un ClientId configurato.
 * Account esistente: entra. Primo accesso: si completa l'iscrizione (username, data di nascita, termini).
 */
export default function GoogleSignIn() {
  const { t, i18n } = useTranslation('auth');
  const { loginWithGoogle } = useAuth();
  const navigate = useNavigate();
  const box = useRef<HTMLDivElement>(null);
  const [clientId, setClientId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  // Il pulsante si inizializza una volta: la funzione di accesso più recente si legge da qui
  const loginRef = useRef(loginWithGoogle);
  useEffect(() => { loginRef.current = loginWithGoogle; }, [loginWithGoogle]);

  useEffect(() => {
    auth.providers().then(({ data }) => setClientId(data.google?.clientId ?? null)).catch(() => setClientId(null));
  }, []);

  useEffect(() => {
    if (!clientId) return;
    let cancelled = false;
    loadGoogleScript().then(() => {
      if (cancelled || !box.current || !window.google) return;
      window.google.accounts.id.initialize({
        client_id: clientId,
        callback: async ({ credential }) => {
          setError(null);
          try {
            const pending = await loginRef.current(credential);
            if (pending) navigate('/register/google', { state: { credential, ...pending } });
            else navigate('/home', { replace: true });
          } catch (err) {
            setError(apiErrorMessage(err, t('google.failed')));
          }
        },
      });
      window.google.accounts.id.renderButton(box.current, {
        theme: 'filled_black', size: 'large', shape: 'pill', text: 'continue_with', width: 320,
        locale: i18n.language?.startsWith('en') ? 'en' : 'it',
      });
    }).catch(() => { if (!cancelled) setError(t('google.unavailable')); });
    return () => { cancelled = true; };
  }, [clientId, navigate, t, i18n.language]);

  if (!clientId) return null;
  return (
    <div className="space-y-3">
      <div className="flex items-center gap-3 text-xs text-text-muted">
        <span className="flex-1 h-px bg-border" />{t('google.or')}<span className="flex-1 h-px bg-border" />
      </div>
      <div ref={box} className="flex justify-center min-h-[44px]" />
      {error && <p role="alert" className="text-sm text-danger text-center">{error}</p>}
    </div>
  );
}
