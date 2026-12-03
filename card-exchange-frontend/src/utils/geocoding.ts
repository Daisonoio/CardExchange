// Ricerca indirizzi e geocodifica inversa, sempre attraverso il nostro server (/api/geo): risposte salvate,
// ritmo rispettoso verso il fornitore (OpenStreetMap o quello configurato), nessun contatto diretto dal browser.
// Regola: si cerca solo quando l'utente preme "Cerca" o Invio, mai mentre scrive (autocompletamento vietato da Nominatim).
import client from '../api/client';
export interface Place {
  label: string;
  city: string;
  province: string;
  country: string;
  postalCode?: string;
  latitude: number;
  longitude: number;
}

interface NominatimAddress {
  city?: string; town?: string; village?: string; municipality?: string; suburb?: string;
  county?: string; state?: string; postcode?: string; country_code?: string;
  'ISO3166-2-lvl6'?: string;
}
export interface NominatimResult { place_id?: number; lat: string; lon: string; display_name: string; address?: NominatimAddress & Record<string, string | undefined> }

/** Ricerca grezza (formato Nominatim). */
export async function geoSearch(query: string, opts: { countrycodes?: string; limit?: number; lang?: string } = {}): Promise<NominatimResult[]> {
  if (query.trim().length < 2) return [];
  const { data } = await client.get<NominatimResult[]>('/geo/search', {
    params: { q: query.trim(), countrycodes: opts.countrycodes, limit: opts.limit ?? 5, lang: opts.lang },
  });
  return Array.isArray(data) ? data : [];
}

/** Luogo di una posizione (formato Nominatim); zoom 12 = città, 18 = indirizzo. */
export async function geoReverse(latitude: number, longitude: number, opts: { zoom?: number; lang?: string } = {}): Promise<NominatimResult | null> {
  const { data } = await client.get<NominatimResult & { error?: string }>('/geo/reverse', {
    params: { lat: latitude, lon: longitude, zoom: opts.zoom ?? 18, lang: opts.lang },
  });
  return !data || data.error ? null : data;
}

function toPlace(r: NominatimResult): Place {
  const a = r.address ?? {};
  const city = a.city || a.town || a.village || a.municipality || a.suburb || r.display_name.split(',')[0];
  // "IT-MI" -> "MI"; in mancanza, il nome della provincia senza prefisso
  const province = a['ISO3166-2-lvl6']?.split('-')[1]
    || (a.county ?? '').replace(/^(Provincia di|Città Metropolitana di|Province of)\s+/i, '')
    || a.state || '';
  return {
    label: [city, province].filter(Boolean).join(', '),
    city,
    province,
    country: (a.country_code ?? 'it').toUpperCase(),
    postalCode: a.postcode,
    latitude: Number(r.lat),
    longitude: Number(r.lon),
  };
}

export async function searchPlaces(query: string, language = 'it'): Promise<Place[]> {
  // Comune e provincia omonimi danno due risultati uguali ("Bergamo, BG"): se ne tiene uno
  const seen = new Set<string>();
  return (await geoSearch(query, { countrycodes: 'it', limit: 5, lang: language })).map(toPlace)
    .filter((p) => !seen.has(p.label) && !!seen.add(p.label));
}

export async function reversePlace(latitude: number, longitude: number, language = 'it'): Promise<Place | null> {
  const data = await geoReverse(latitude, longitude, { zoom: 12, lang: language });
  return data ? { ...toPlace(data), latitude, longitude } : null;
}
