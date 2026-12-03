import { useEffect, useRef, useState, type ReactNode } from 'react';
import { TileLayer } from 'react-leaflet';
import client from '../../api/client';

interface TileConfig { tileUrl: string; attribution: string; maxZoom: number }

/** OpenStreetMap: si usa solo se la configurazione del server non risponde. */
const DEFAULT_TILES: TileConfig = {
  tileUrl: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
  attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
  maxZoom: 19,
};

let config: Promise<TileConfig> | null = null;
const loadConfig = () => {
  config ??= client.get<TileConfig>('/geo/config').then(({ data }) => (data?.tileUrl ? data : DEFAULT_TILES)).catch(() => DEFAULT_TILES);
  return config;
};

/**
 * Sfondo di tutte le mappe: il fornitore delle tile (e l'attribuzione obbligatoria) viene dalla configurazione
 * del server (sezione Maps), così si passa a un fornitore commerciale senza toccare il frontend.
 */
export default function BaseTiles() {
  const [tiles, setTiles] = useState<TileConfig | null>(null);
  useEffect(() => {
    let alive = true;
    loadConfig().then((c) => { if (alive) setTiles(c); });
    return () => { alive = false; };
  }, []);
  // Niente tile finché non si sa da dove prenderle: evita di scaricarle due volte
  if (!tiles) return null;
  return <TileLayer url={tiles.tileUrl} attribution={tiles.attribution} maxZoom={tiles.maxZoom} />;
}

/**
 * Crea la mappa solo quando sta per entrare nello schermo: chi non scorre fino alla mappa non scarica tile
 * (meno costi con un fornitore a consumo). Fino ad allora un riquadro della stessa altezza.
 */
export function LazyMap({ className, children }: { className?: string; children: ReactNode }) {
  const ref = useRef<HTMLDivElement>(null);
  const [visible, setVisible] = useState(() => typeof IntersectionObserver === 'undefined');
  useEffect(() => {
    if (visible || !ref.current) return;
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((e) => e.isIntersecting)) { setVisible(true); observer.disconnect(); }
    }, { rootMargin: '200px' });
    observer.observe(ref.current);
    return () => observer.disconnect();
  }, [visible]);
  return <div ref={ref} className={className}>{visible ? children : <div className="w-full h-full bg-surface-raised animate-pulse" />}</div>;
}
