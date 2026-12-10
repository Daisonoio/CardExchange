import { useEffect, useState } from 'react';
import { stores } from '../api';
import { useAuth } from '../context/AuthContext';

// Una sola richiesta per utente anche se più componenti (barra in alto, menu del telefono) la chiedono insieme
const cache = new Map<number, Promise<number | null>>();

function loadMyStoreId(userId: number): Promise<number | null> {
  let p = cache.get(userId);
  if (!p) {
    p = stores.mine()
      .then(({ data }) => data.find((s) => s.status === 'Verified')?.id ?? null)
      .catch(() => {
        cache.delete(userId); // si riprova alla prossima apertura
        return null;
      });
    cache.set(userId, p);
  }
  return p;
}

/**
 * Id del negozio verificato di cui l'utente è titolare (il primo, se ne ha più d'uno), oppure null.
 * Serve per i collegamenti riservati ai negozi, come le statistiche al posto di "Match".
 */
export function useMyStoreId(): number | null {
  const { user } = useAuth();
  const userId = user?.id;
  const [storeId, setStoreId] = useState<{ userId: number; id: number | null } | null>(null);

  useEffect(() => {
    if (!userId) return;
    let cancelled = false;
    loadMyStoreId(userId).then((id) => { if (!cancelled) setStoreId({ userId, id }); });
    return () => { cancelled = true; };
  }, [userId]);

  // Il valore di un utente precedente (dopo un cambio di account) non vale
  return storeId && storeId.userId === userId ? storeId.id : null;
}
