import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { auth } from '../../api';
import { useAuth } from '../../context/AuthContext';
import { apiErrorMessage } from '../../utils/apiError';
import { takeReturnTo } from '../../utils/returnTo';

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
interface GoogleSignInProps {
  /** "divider": riga "oppure" sopra il pulsante (login); "plain": solo il pulsante (scelta del metodo di registrazione) */
  variant?: 'divider' | 'plain';
  /** Testo del pulsante Google: "Continua con Google" o "Registrati con Google" */
  text?: 'continue_with' | 'signup_with';
  /** Cosa mostrare se Google non è configurato sul server (di base nulla) */
  fallback?: ReactNode;
}

export default function GoogleSignIn({ variant = 'divider', text = 'continue_with', fallback = null }: GoogleSignInProps) {
  const { t, i18n } = useTranslation('auth');
  const { loginWithGoogle } = useAuth();
  const navigate = useNavigate();
  const box = useRef<HTMLDivElement>(null);
  // undefined = configurazione non ancora letta, null = Google non configurato
  const [clientId, setClientId] = useState<string | null | undefined>(undefined);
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
            else navigate(takeReturnTo() ?? '/home', { replace: true });
          } catch (err) {
            setError(apiErrorMessage(err, t('google.failed')));
          }
        },
      });
      window.google.accounts.id.renderButton(box.current, {
        theme: 'filled_black', size: 'large', shape: 'pill', text, width: 320,
        locale: i18n.language?.startsWith('en') ? 'en' : 'it',
      });
    }).catch(() => { if (!cancelled) setError(t('google.unavailable')); });
    return () => { cancelled = true; };
  }, [clientId, navigate, t, i18n.language, text]);

  if (clientId === undefined) return variant === 'plain' ? <div className="min-h-[44px]" /> : null;
  if (!clientId) return <>{fallback}</>;
  return (
    <div className="space-y-3">
      {variant === 'divider' && (
        <div className="flex items-center gap-3 text-xs text-text-muted">
          <span className="flex-1 h-px bg-border" />{t('google.or')}<span className="flex-1 h-px bg-border" />
        </div>
      )}
      <div ref={box} className="flex justify-center min-h-[44px]" />
      {error && <p role="alert" className="text-sm text-danger text-center">{error}</p>}
    </div>
  );
}
