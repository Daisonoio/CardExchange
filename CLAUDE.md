# CardExchange: regole di prodotto

Regole che valgono per ogni modifica al codice. Prima di proporre una funzione, controllare di non violarne nessuna.

## Nessuna transazione tra utenti
- L'app non gestisce pagamenti tra utenti né chiude vendite: ci si accorda e si paga di persona.
- Prezzi indicati dagli utenti e valore di mercato sono solo riferimenti.
- I prezzi di mercato si aggiornano una volta al giorno: dove si mostrano prezzi c'è l'avviso `PriceNotice`
  (testi "price-notice" e "reservation-price-notice" nella tabella `LegalTexts`) con la data dell'ultimo aggiornamento (`/api/catalog/sync-status`).
- Prenotazioni in negozio, liste acquisti dei negozi e scambi si concludono e si pagano di persona.
- Passano da Stripe solo i pagamenti verso CardExchange (abbonamenti, promozioni, pacchetti).

## Neutralità verso i negozi
I negozi sono il canale principale: l'app non deve mai metterli in competizione con i privati.
- Nella scheda di un negozio e sulle sue carte non compaiono confronti di prezzo con altri venditori
  (niente "disponibile a meno da…", né elenchi di privati con la stessa carta).
- Nei risultati di ricerca negozi e privati sono mescolati per distanza; il valore di mercato resta solo un riferimento.
- Quando due utenti fissano un incontro, il punto di scambio consigliato (preselezionato, `MeetupSpots.Pick`, distanze dal punto medio tra i due) è:
  il negozio di casa di uno dei due (`User.HomeStoreId`, impostato dal QR del negozio o dalla sua scheda) se è entro 3 km; se entrambi ne hanno uno diverso
  entro 3 km, quello con più carte disponibili; altrimenti il negozio partner più vicino (senza partner, il negozio più vicino).
  Seguono gli altri partner, i negozi di casa, poi il negozio dove c'è la carta da comprare per pareggiare lo scambio (etichetta "Qui è presente una carta").
  Il negozio di casa di un utente non si mostra mai agli altri.
  Eccezione: se uno dei due ha il "Sono qui" attivo (bancarella, stand in fiera) la sua bancarella è proposta per prima, solo per orari in cui è lì e mai se nello scambio c'è un minorenne o chi non ha indicato l'età.
- "Completa lo scambio" (`Services/Trades/TradeStoreFillers.cs`): se un collezionista offre meno di quanto chiede a un altro privato,
  l'app suggerisce carte di negozi comodi per entrambi che l'altro ha in wishlist; chi propone le compra e paga in negozio
  (può prenotarle a scambio accettato). Mai verso un commerciante, mai per minorenni o età non indicata, mai carte di privati.
- I negozi vedono dati aggregati sui loro clienti, mai identità senza un'azione esplicita dell'utente.

## Accettazione degli scambi
- Per accettare uno scambio si scelgono già luogo e data dell'incontro (`MeetupPlanner`): il luogo consigliato è preselezionato,
  l'accettazione e la proposta di appuntamento nascono insieme. Il server rifiuta l'accettazione senza luogo e data (`MEETUP_REQUIRED`).
- All'apertura del sito una coda di popup (`TradeOutcomePrompt`, dati da `/api/meetups/attention`): proposte d'incontro a cui rispondere
  (es. "ha accettato il tuo scambio" con luogo e data; tornano finché non si risponde), promemoria degli incontri nelle prossime 24 ore
  (una volta) ed esito degli scambi. Promemoria anche come notifica il giorno prima (`MeetupReminders`), pure per gli incontri non ancora confermati.

## Incontri in negozio e ordini
- "Sono arrivato" (`MeetupsController` `/arrived`, `Core/Rules/MeetupArrival.cs`): ognuno dei due, da un'ora prima a tre ore dopo l'incontro confermato,
  manda la posizione del telefono; il server la confronta col luogo (250 m) e salva solo l'esito (`SenderArrivedAt`/`ReceiverArrivedAt`), mai le coordinate.
  Il negozio non fa nulla: conta come presenza verificata nelle sue statistiche. Se entrambi sono arrivati, il popup dell'esito arriva 2 ore dopo l'incontro con "Sì" già proposto.
- "Offerta per chi scambia da te" (`TraderOfferService`, `TraderOfferCode`): facoltativa, la imposta il negozio; chi ha un incontro confermato lì
  vede l'offerta e un codice personale, il negozio lo riscatta in cassa solo quando vende (importo facoltativo, solo per le statistiche). Nessun pagamento nell'app.
  L'offerta si propone a tutti, minorenni compresi: non è una promozione basata su profilazione.
- Prenotazioni ("Prenota e ritira"): prima di prenotare l'utente conferma di aver letto che la prenotazione vale solo quando il negozio la accetta.
  Quelle mai confermate scadono da sole; quelle confermate e scadute aspettano l'esito dal negozio (popup a ogni accesso, `/api/reservations/store-attention`,
  chiusura con `/close`) e si chiudono da sole solo dopo 14 giorni. Il negozio conferma il prezzo che chiederà in cassa (`/confirm` con `priceEur`,
  `/price`): se cambia, il cliente è avvisato prima del ritiro e può annullare. Ogni notte, se il prezzo di riferimento di una carta prenotata
  cambia di almeno il 10% e almeno 1 € (`ReservationService.CheckPriceDriftAsync`), cliente e negozio vengono avvisati una volta. Pagina "Ordini" del negozio (`/stores/:id/reservations`): ordini per cliente,
  carte più richieste, offerta e riscatto dei codici. Imbuto di "Completa lo scambio": proposte (`StoreFillerShown`), aggiunte, ritirate, con valore in euro.

## Avvisami quando arriva e tavoli da gioco
- "Avvisami quando arriva" (`StoreCardRequestService`, scheda del negozio): il collezionista chiede a un negozio una carta che oggi non ha
  (vale qualsiasi edizione: stesso nome e stesso gioco); appena il negozio la rende disponibile (in collezione, disponibile allo scambio,
  copie non prenotate) arriva una notifica, una sola, e la richiesta si chiude. Controllo ogni 2 minuti (`StoreBackgroundJobs`), per ogni modo
  di caricare le carte. Richieste valide 120 giorni, al massimo 30 per persona e negozio. Il negozio vede in "Domanda locale" solo le carte
  chieste da almeno 3 persone, mai chi le ha chieste, e riceve un avviso quando una carta arriva a 3.
- Tavoli da gioco (`PlayTableService`, `/stores/:id/tables`, "I miei tavoli" in `/tables`): il negozio (verificato, funzione `Reservations`)
  indica tavoli e posti; i collezionisti prenotano una fascia oraria (a quarti d'ora, da 30 minuti a 6 ore, fino a 14 giorni, al massimo 3 in
  programma) indicando quante persone portano e se accettano altri giocatori. Gli altri chiedono di unirsi ai posti liberi; chi ha prenotato
  accetta o rifiuta, senza risposta la richiesta è accettata dopo un'ora o all'inizio della partita se prima (le richieste in attesa tengono il posto).
  La pagina si aggiorna in tempo reale (gruppo SignalR `store_tables_{id}` su `NotificationHub`, più un controllo ogni minuto).
  Chi è al tavolo lo vedono solo chi ha prenotato e il negozio; chi si unisce vede chi ha prenotato solo una volta accettato.
  Minorenni ed età non indicata: tavoli solo tra le 9 e le 20; utenti bloccati non si uniscono (motivo generico); nel formato niente contatti o link.
  Il negozio può annullare una prenotazione (tutti avvisati). Nessun pagamento nell'app: il tavolo segue le regole del negozio.

## Scheda del negozio vista dal titolare
- `StoreOwnerDashboard` (dati da `/api/stores/{id}/dashboard`, solo il titolare, nella Home del negozio): in cima "Da fare oggi" (prenotazioni da accettare,
  ritiri scaduti da chiudere, carte da preparare, tavoli e scambi di oggi; i primi due in evidenza), poi la "lista di avvio" con la
  percentuale (scheda completa, QR esposto = almeno un iscritto dal QR, prime 20 carte disponibili, offerta, vetrina, tavoli ed evento
  facoltativi). Il titolare può dire "Non mi serve" ai passi facoltativi o nascondere la lista (solo nel suo browser).
- Consigli al momento giusto (`StoreTips`): calcolati sui dati del negozio, con numeri veri (regola dei 3 per le persone): carte chieste
  da 3 persone, vetrina con 10 carte o un sito, offerta dopo 3 scambi in negozio in un mese, tavoli per chi fa eventi, meno di 20 carte.
  Uno alla volta nella Home del negozio ("Più tardi" lo rimanda di 14 giorni), come notifica al massimo una a settimana e solo tra
  le 10 e le 19 (lo stesso consiglio non prima di 30 giorni, `StoreTipSent`), e come "consiglio del mese" nel riepilogo mensile.
  Un consiglio nuovo si aggiunge in `StoreTips.ForStoreAsync`.
- Home del negozio: per chi è titolare di un negozio verificato la Home (`/home`, `components/home/StoreHome.tsx`) non mostra le carte
  della zona (il negozio fa da punto di riferimento e vende, non scambia con i vicini) ma il suo centro di lavoro: intestazione con il
  negozio, "Da fare oggi", lista di avvio, consiglio e strumenti (`StoreOwnerDashboard`), senza la barra dei giochi (`GameSelector` nascosto).
  Le carte della zona restano in Esplora. La scheda `/stores/{id}` per il titolare mostra il negozio come lo vedono i clienti, con in cima
  un collegamento alla Home ("Così ti vedono i clienti"): non ripete i contenuti della Home. `useMyStoreId` è undefined finché
  non si sa se l'utente ha un negozio: la Home aspetta, così non compare per un attimo quella sbagliata.
- Gli strumenti stanno in tre gruppi per obiettivo: "Porta clienti", "Vendi e fidelizza", "Capisci i tuoi clienti". Ogni nuova funzione
  per i negozi va in uno di questi gruppi (e, se serve all'avvio, nella lista), mai come riquadro isolato nella scheda.

## Vetrina del negozio
- `StoreShowcaseService`, `/stores/:id/vetrina` (titolare; negozio verificato con la funzione `Reservations`): fino a 20 carte scelte tra quelle
  disponibili, pubblicate in `/vetrina/{slug}` senza accesso (link, QR, riquadro da incollare nel sito del negozio:
  `/api/public/vetrina/{slug}/embed`, HTML senza script né cookie, unica risposta del server incorporabile in altri siti; `theme=dark`, `lang=en`).
  Le carte vendute o prenotate spariscono da sole; senza carte scelte disponibili si mostrano le ultime arrivate. Sempre l'avviso sui prezzi.
- "Prenota e ritira" porta a `/vetrina/{slug}/prenota/{cardId}`: conta il clic, chi si iscrive da lì è attribuito al negozio
  (`AttributionSource.Showcase`, negozio di casa) e dopo l'accesso torna alla prenotazione già aperta (`utils/returnTo.ts`, `?prenota=`),
  segnata `Reservation.FromShowcase`. Per prenotare serve l'account CardExchange.
- Statistiche della vetrina (30 giorni): visualizzazioni e clic per giorno (`ShowcaseDailyStat`, conteggi senza identità), iscritti e prenotazioni
  dalla vetrina mostrati da 3 persone in su. Stessa tabella e indirizzo pubblico delle vetrine dei venditori (`SellerShowcase.StoreId` null),
  anche loro fino a 20 carte; nell'app la vetrina del venditore resta in `/v/{slug}`.

## Esito degli scambi
- Scambio accettato: dopo 48 ore (o 2 ore dopo l'appuntamento confermato, se più tardi) a ogni apertura del sito un popup chiede
  a chi non ha ancora confermato se è avvenuto (`TradeOutcomeRules`, `TradeOutcomesController`); i popup si accodano.
  "Sì" usa la conferma a due parti; "No" porta al modulo con il motivo e chiude lo scambio come `NotCompleted`.
  Il motivo lo vedono solo i moderatori; "comportamento scorretto" diventa una segnalazione di sicurezza. Statistiche in `/admin/metrics`.

## I miei risultati
- Pagina `/results` uguale per tutti (`Services/Insights/RoleInsights.cs`): in cima i numeri di base da collezionista, poi una sezione
  per ogni ruolo (venditore, ogni negozio verificato, organizzatore) con il confronto col periodo precedente. Ogni conteggio di persone
  mostrato a negozi, venditori e organizzatori segue la regola dei 3 utenti.

## Home e Profilo del collezionista
- In cima alla Home (`components/home/GettingStarted.tsx`, dati da `/api/me/getting-started`): "Primi passi" con la percentuale
  (zona, 3 carte in wishlist, almeno una carta da scambiare, negozio di casa, notifiche, primo scambio) e un consiglio del momento sui
  suoi dati (carte della wishlist vicine senza scambi proposti nell'ultimo mese, carte tutte su "Tengo", negozio di casa da scegliere,
  eventi e tavoli del negozio di casa). Sono consigli d'uso, uguali per tutti (non promozioni). Lista nascondibile, consiglio rimandabile
  di 14 giorni (solo nel browser).
- Profilo: voci in gruppi per obiettivo ("Le mie carte", "Scambi e negozi", "La mia attività", "Il mio profilo", "Amministrazione"),
  subito dopo il negozio di casa; lingua, notifiche e inviti in fondo. Una voce nuova va nel gruppo giusto, mai in coda.

## Uso delle funzioni
- Ogni azione che rappresenta l'uso di una funzione ha `[TrackFeature("chiave")]` (chiavi e area in `FeatureCatalog`,
  `Services/Metrics/FeatureUsage.cs`): una riga per persona, funzione e giorno scritta in background, cancellata dopo 180 giorni.
  `/admin/features` (solo amministrazione) mostra persone, usi, periodo precedente, profili e negozi verificati che la usano,
  con in evidenza le funzioni che nessuno usa. Una funzione nuova va aggiunta al catalogo, con il nome in `admin.features.names`.

## Testi legali
- Tutti i testi legali sono nella tabella `LegalTexts` (`Services/Legal/LegalTextService.cs`), modificabili da `/admin/legal`:
  documenti (privacy, termini, cookie, condizioni di vendita, note legali, DSA, regole della community, accessibilità), dati del titolare
  (`company.*`, usati nei testi come `{{company.name}}`) e brevi testi (banner dei cookie). Mai testi legali nel codice o nelle traduzioni.
- Ogni versione di un documento è una riga: le precedenti restano. Una nuova versione dei termini (`RequiresAcceptance`) chiede a tutti
  di riaccettarli al prossimo accesso (`TermsUpdateGate`, `User.TermsVersion`). Testi predefiniti in `CardExchange.API/Seed/legal-texts.json`,
  caricati all'avvio solo se mancano. Da far rivedere a un legale e completare i dati del titolare prima della pubblicazione.

## Privacy e minorenni
- Iscrizione dai 14 anni (`User.BirthDate`). Ai minorenni non si mostrano promozioni basate su profilazione.
- Distanze mostrate arrotondate al km (minimo 1); email e CAP degli altri utenti non vengono mai esposti.
- Dati aggregati mostrati ai negozi solo con almeno 3 utenti per valore.
- Chat e incontri (`Services/Moderation/ChatSafety.cs`): niente numeri, email, social o link per nessuno; niente contenuti illegali.
  Tra adulti e minorenni (o età non indicata): l'adulto scrive solo dentro uno scambio tra loro, niente messaggi 22–7,
  niente richieste di denaro, frasi di adescamento bloccate e segnalate, al massimo 5 minorenni nuovi a settimana,
  incontri solo in un negozio partner tra le 9 e le 20. Non si rivela mai all'altro che un utente è minorenne.

## Codice
- Backend ASP.NET Core 9 + EF Core (SQL Server in produzione, migrazioni in `CardExchange.Infrastructure/Migrations`).
- Frontend React 19 + TypeScript + Tailwind in `card-exchange-frontend`; testi in `src/i18n/locales/{it,en}`.
- Freccia "indietro" delle pagine: sempre `BackButton` / `useGoBack(fallback)` (`components/ui/BackButton.tsx`): torna alla pagina di
  provenienza; se la pagina è stata aperta direttamente (notifica, link, nuova scheda) va a `fallback`. Mai un indirizzo fisso né `navigate(-1)` da solo.
- Testi del server (messaggi API, notifiche, email) scritti in italiano nel codice; la traduzione inglese va in `CardExchange.API/Localization/server-text.en.json` (frasi esatte o modelli con `{0}`, `{n}`, `{when}`, `{month}`).
- Accesso con Google (`Services/Auth/GoogleTokenValidator.cs`, `AuthController` `/api/auth/google`): l'ID token si verifica sul server
  (audience = `Authentication:Google:ClientId`; vuoto = pulsante nascosto). "Registrati" (`/register`) chiede prima il metodo: Google
  o email (`?metodo=email` apre il modulo); senza ClientId in produzione si va diretti al modulo, in sviluppo Google appare disattivato con il motivo. Account collegato con `User.GoogleSubject` o, se Google
  ha verificato l'email, con la stessa email. Primo accesso: si completano username, data di nascita (14+) e termini come nell'iscrizione.
- Funzioni per tipo di profilo (`User.ProfileType`: Collezionista, Venditore, Negozio, Organizzatore): diritti in `Core/Rules/Entitlements.cs` (`ProfileCatalog`); tutti si registrano come Collezionista, il tipo lo cambia solo l'amministrazione (pagina `/admin/users`, ogni modifica nel registro `AdminAuditEntry`).
- Navigazione: per chi è titolare di un negozio verificato (`useMyStoreId`, da `/api/stores/mine`) la voce "Match" della barra e del menu
  diventa "Il mio negozio" e apre la scheda `/stores/{id}` (da lì statistiche, ordini, domanda locale); per gli altri resta "Match".
  La scheda si apre anche da Profilo → "Il mio negozio" e dal nome del negozio nella pagina delle statistiche.
- Un gioco alla volta, come su CardTrader: il selettore in alto (`GameSelector`, `GameContext`) non ha la voce "Tutti" e c'è sempre
  un gioco scelto (il primo alla prima visita). Collezione, wishlist, home, ricerca e negozi mostrano solo il gioco scelto.
- Raggio di ricerca: 100 km per tutti (`ProfileCatalog.RadiusKm`); il server non lo supera e il cursore finisce lì.
  Il Collezionista non può far sapere dove si trova ("Sono qui"/avvisi): riservato a Venditore, Negozio e Organizzatore (limite `BroadcastsPerDay`), salvo lo stand di un espositore invitato a un evento.
- Richiesta di un nuovo negozio: tutti i campi obbligatori tranne Instagram (`Core/Rules/StoreSubmissionRules.cs`, stessi controlli in `src/utils/storeSubmission.ts`); il riepilogo va per email alla casella `StoreRequests:NotifyEmail` della configurazione del server, mai mostrata nel frontend.
- Piani a pagamento spenti (`Features:PaidPlans = false`): l'interfaccia non mostra piani, prezzi, promozioni né inviti all'upgrade; i piani (`PlanCatalog`) contano solo se accesi.
- Ogni controllo di funzione passa da `IEntitlementService` (`[RequireCapability]`, `HasAsync`, `LimitAsync`), mai da `Plan.Tier` o `ProfileType` direttamente.
- Impronta visiva dello scanner: `Core/Rules/CardFingerprint.cs` e `card-exchange-frontend/src/utils/cardFingerprint.ts` fanno lo stesso calcolo; si cambiano insieme, alzando `CardFingerprint.Version`.
- Catalogo: ogni notte il recupero completo di carte e prezzi di ogni gioco (`Services/Catalog/Bulk`, sezione `Jobs:CatalogSync`):
  Magic dal file completo di Scryfall, Yu-Gi-Oh! in una richiesta, Pokémon a pagine da 250, One Piece ed elenchi Lorcana per set.
  Ogni esecuzione è in `CatalogSyncRuns`; se un gioco fallisce restano i dati della notte prima e si usa l'aggiornamento carta per carta.
  Avvio a mano: `POST /api/catalog/sync?game=` (amministratori); in sviluppo, senza login, `POST /api/dev/catalog-sync?game=&full=&wait=`
  (`full=true` = tutta la manutenzione notturna) e lo stato in `GET /api/dev/catalog-sync`. Al primo avvio i giochi mai scaricati
  si recuperano subito (`CatalogFirstSyncHostedService`, `Jobs:CatalogSync:SyncMissingOnStartup`). Un recupero alla volta.
  La ricerca delle carte (Yu-Gi-Oh!, One Piece, Lorcana) usa il catalogo locale (`Services/Catalog/LocalCatalogSearch.cs`: ogni parola nel nome
  o nel codice, punteggiatura ignorata, codici di stampa Yu-Gi-Oh!) se il gioco ha almeno un recupero completo riuscito; altrimenti la fonte esterna. pokemontcg.io chiude il 1/3/2027: va sostituita `PokemonBulkSource`.
- Mappe e ricerca indirizzi (`docs/mappe.md`): il browser non chiama mai direttamente il fornitore. Ricerca e geocodifica inversa passano da
  `/api/geo/search` e `/api/geo/reverse` (`Services/Maps/GeocodingProxy.cs`: risposte salvate 30 giorni, una richiesta al secondo verso il fornitore,
  limite per IP). Si cerca solo quando l'utente preme "Cerca" o Invio, mai mentre scrive. Le mappe usano `BaseTiles`, con il fornitore delle tile
  preso da `/api/geo/config`; fornitore e chiavi nella sezione `Maps` della configurazione.
- Transazioni sul database con `InTransactionAsync` (compatibile con la strategia di retry di SQL Server).
- Test: `dotnet test CardExchange.Tests`; frontend `npx tsc -b` e `npx eslint src`.
