// Pagina a cui tornare dopo l'accesso o l'iscrizione (es. la prenotazione partita dalla vetrina di un negozio).
// Vale un'ora e solo per indirizzi interni all'app.
const KEY = 'cardexchange:return-to';
const MAX_AGE_MS = 60 * 60 * 1000;

const isInternal = (path: string) => path.startsWith('/') && !path.startsWith('//') && !path.startsWith('/\\');

export function saveReturnTo(path: string) {
  if (!isInternal(path)) return;
  try {
    localStorage.setItem(KEY, JSON.stringify({ path, savedAt: Date.now() }));
  } catch {
    // storage non disponibile: dopo l'accesso si va alla pagina di sempre
  }
}

/** Legge e cancella la pagina salvata. */
export function takeReturnTo(): string | null {
  try {
    const raw = localStorage.getItem(KEY);
    if (!raw) return null;
    localStorage.removeItem(KEY);
    const { path, savedAt } = JSON.parse(raw) as { path: string; savedAt: number };
    return Date.now() - savedAt <= MAX_AGE_MS && isInternal(path) ? path : null;
  } catch {
    return null;
  }
}
