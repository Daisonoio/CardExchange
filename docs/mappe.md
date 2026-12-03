# Mappe e ricerca indirizzi

## Come funziona oggi

- **Ricerca indirizzi**: il browser chiede al nostro server (`/api/geo/search` e `/api/geo/reverse`), il server chiede al fornitore.
  - Le risposte restano salvate 30 giorni: la stessa ricerca si chiede una volta sola.
  - Verso il fornitore parte al massimo una richiesta al secondo per tutta l'app (`MinIntervalMs`).
  - Ogni indirizzo IP può fare al massimo 20 ricerche al minuto (`PerClientPerMinute`).
  - Si cerca solo quando l'utente preme "Cerca" o Invio, mai mentre scrive: l'autocompletamento è vietato dalla policy di Nominatim.
- **Mappa**: tutte le mappe usano lo stesso sfondo (`BaseTiles`), preso da `/api/geo/config`. La mappa dei negozi si crea solo quando entra nello schermo.
- **Fornitore predefinito**: i server gratuiti di OpenStreetMap. Vanno bene per prove e per i primi utenti, non per il lancio pubblico.

## Passare a un fornitore commerciale (fase 2)

Tutto si fa nella sezione `Maps` della configurazione del server (`appsettings.json` o variabili d'ambiente), senza toccare il codice.

```json
"Maps": {
  "TileUrl": "https://tiles.stadiamaps.com/tiles/osm_bright/{z}/{x}/{y}.png?api_key=LA_TUA_CHIAVE",
  "TileAttribution": "&copy; <a href=\"https://stadiamaps.com/\">Stadia Maps</a> &copy; <a href=\"https://openmaptiles.org/\">OpenMapTiles</a> &copy; <a href=\"https://www.openstreetmap.org/copyright\">OpenStreetMap</a>",
  "MaxZoom": 20,
  "GeocodingBaseUrl": "https://eu1.locationiq.com/v1/",
  "GeocodingApiKey": "LA_CHIAVE_DI_RICERCA",
  "GeocodingKeyParam": "key",
  "MinIntervalMs": 0,
  "UserAgent": "CardExchange/1.0"
}
```

- **Tile**: la chiave finisce nel browser, perché la usa il browser. Nel pannello del fornitore va limitata al dominio del sito.
- **Ricerca**: la chiave resta solo sul server, mai nel browser. Il servizio deve rispondere nel formato di Nominatim: LocationIQ lo fa.
  - Un fornitore con un formato diverso (ad esempio la ricerca di Stadia, basata su Pelias) richiede un adattatore in `GeocodingProxy`.
- **Con i server gratuiti di OpenStreetMap**: tieni `MinIntervalMs` a 1100 e imposta `ContactEmail` con una casella del progetto, come chiede la loro policy.
  `ContactEmail` è il contatto da indicare a Nominatim e non si mostra mai agli utenti.
- **Testo dei cookie**: dopo il cambio va aggiornato da `/admin/legal`, perché oggi dice che le mappe caricano le immagini da OpenStreetMap.
