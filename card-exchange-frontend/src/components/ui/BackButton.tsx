import { useCallback, type ButtonHTMLAttributes, type ReactNode } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';

/**
 * "Indietro" come se lo aspetta l'utente: torna alla pagina da cui è arrivato.
 * Se la pagina è stata aperta direttamente (notifica, link, nuova scheda) non c'è una pagina precedente nell'app:
 * allora va a `fallback`, invece di uscire dal sito o non fare nulla.
 */
export function useGoBack(fallback: string) {
  const navigate = useNavigate();
  const location = useLocation();
  // "default" = prima pagina aperta in questa scheda: nessuna cronologia dell'app a cui tornare
  const hasHistory = location.key !== 'default';
  return useCallback(() => {
    if (hasHistory) navigate(-1);
    else navigate(fallback, { replace: true });
  }, [hasHistory, navigate, fallback]);
}

interface BackButtonProps extends Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'onClick'> {
  /** Dove andare se non c'è una pagina precedente nell'app */
  fallback: string;
  children: ReactNode;
}

export default function BackButton({ fallback, children, ...rest }: BackButtonProps) {
  const goBack = useGoBack(fallback);
  return (
    <button type="button" onClick={goBack} {...rest}>
      {children}
    </button>
  );
}
