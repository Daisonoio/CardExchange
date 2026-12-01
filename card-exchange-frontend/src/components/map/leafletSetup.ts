import L from 'leaflet';
import 'leaflet/dist/leaflet.css';
import markerIcon2x from 'leaflet/dist/images/marker-icon-2x.png';
import markerIcon from 'leaflet/dist/images/marker-icon.png';
import markerShadow from 'leaflet/dist/images/marker-shadow.png';

// Icona predefinita dei marker: con i bundler Leaflet non trova le immagini da solo
delete (L.Icon.Default.prototype as unknown as { _getIconUrl?: unknown })._getIconUrl;
// Icone servite dal nostro dominio (nessuna richiesta a CDN esterne)
L.Icon.Default.mergeOptions({
  iconRetinaUrl: markerIcon2x,
  iconUrl: markerIcon,
  shadowUrl: markerShadow,
});

/**
 * Segnaposto dei negozi: rosso con una stella bianca al posto del punto, stessa forma e misura di quello predefinito,
 * così sulla mappa si distinguono a colpo d'occhio dagli altri punti (posizione, avvisi "Sono qui").
 */
const STORE_PIN_SVG = `
<svg xmlns="http://www.w3.org/2000/svg" width="25" height="41" viewBox="0 0 25 41" aria-hidden="true">
  <path d="M12.5 0C5.6 0 0 5.6 0 12.5c0 9.4 12.5 28.5 12.5 28.5S25 21.9 25 12.5C25 5.6 19.4 0 12.5 0z" fill="#E53935" stroke="#8E1C1A" stroke-width="1"/>
  <path d="M12.5 5.2l2.05 4.16 4.59.67-3.32 3.24.78 4.57-4.1-2.16-4.1 2.16.78-4.57-3.32-3.24 4.59-.67z" fill="#FFFFFF"/>
</svg>`;

export const storeMarkerIcon = L.divIcon({
  className: 'store-marker',
  html: STORE_PIN_SVG,
  iconSize: [25, 41],
  iconAnchor: [12.5, 41],
  popupAnchor: [0, -36],
});
