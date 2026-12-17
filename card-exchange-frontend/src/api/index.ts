import client from './client';
import type {
  LoginRequest,
  RegisterRequest,
  AuthResponse,
  Card,
  CreateCardRequest,
  WishlistItem,
  CreateWishlistRequest,
  PagedResult,
  CardEvent,
  ScryfallAutocomplete,
  ScryfallCard,
  User,
  TradeOffer,
  CreateTradeOfferRequest,
  TradeOfferStatus,
  Notification,
  NotificationPreference,
} from '../types';

// === Auth ===
export const auth = {
  login: (data: LoginRequest) =>
    client.post<AuthResponse>('/auth/login', data),
  register: (data: RegisterRequest) =>
    client.post<AuthResponse>('/auth/register', data),
  me: () => client.get<User>('/auth/me'),
  setBirthDate: (birthDate: string) => client.post<User>('/auth/birth-date', { birthDate }),
  logout: () => client.post('/auth/logout'),
  forgotPassword: (email: string) =>
    client.post<{ message: string }>('/auth/forgot-password', { email }),
  resetPassword: (data: { token: string; newPassword: string; confirmNewPassword: string }) =>
    client.post<{ message: string }>('/auth/reset-password', data),
  verifyEmail: (token: string) =>
    client.get<{ message: string }>('/auth/verify-email', { params: { token } }),
  resendVerification: () =>
    client.post<{ message: string }>('/auth/resend-verification'),
  /** Metodi di accesso disponibili: con Google solo se il server ha un ClientId configurato. */
  providers: () => client.get<{ google: { clientId: string } | null }>('/auth/providers'),
  /** Accesso con Google (ID token): sessione, oppure needsRegistration con i dati per completare l'iscrizione. */
  google: (credential: string) =>
    client.post<AuthResponse | GoogleNeedsRegistration>('/auth/google', { credential }),
  googleRegister: (data: { credential: string; username: string; birthDate: string; acceptTerms: boolean; referralCode?: string; storeSlug?: string; storeSource?: string }) =>
    client.post<AuthResponse>('/auth/google/register', data),
};

export interface GoogleNeedsRegistration {
  needsRegistration: true;
  email: string;
  firstName?: string | null;
  lastName?: string | null;
  suggestedUsername: string;
}

// === Cards ===
export const cards = {
  getAll: (gameId?: number | null) =>
    client.get<Card[]>('/cards', { params: gameId ? { gameId } : undefined }),
  getByUser: (userId: number, gameId?: number | null) =>
    client.get<Card[]>(`/cards/user/${userId}`, { params: gameId ? { gameId } : undefined }),
  getById: (id: number) => client.get<Card>(`/cards/${id}`),
  create: (userId: number, data: CreateCardRequest) =>
    client.post<Card>(`/cards/user/${userId}`, data),
  update: (id: number, data: Partial<CreateCardRequest>) =>
    client.put<Card>(`/cards/${id}`, data),
  delete: (id: number) => client.delete(`/cards/${id}`),
  bulk: (data: { cardIds: number[]; isAvailableForTrade?: boolean; delete?: boolean }) =>
    client.post<{ updated: number; ignored: number }>('/cards/bulk', data),
  search: (term: string) =>
    client.get<Card[]>('/cards/search', { params: { term } }),
  nearby: (userId: number, radiusKm: number, coords?: { latitude: number; longitude: number }, gameId?: number | null, searchTerm?: string) =>
    client.get<Card[]>(`/cards/nearby/${userId}`, {
      params: { radiusKm, ...coords, ...(gameId ? { gameId } : {}), ...(searchTerm ? { searchTerm } : {}) },
    }),
};

// === Card Photos ===
export const cardPhotos = {
  getByCard: (cardId: number) =>
    client.get<{ cardId: number; count: number; photos: { id: number; cardId: number; contentType: string; fileSizeBytes: number; downloadUrl: string; createdAt: string }[] }>(`/cards/${cardId}/photos`),
  upload: (cardId: number, base64Image: string, contentType: string) =>
    client.post(`/cards/${cardId}/photos`, { base64Image, contentType }),
  delete: (cardId: number, photoId: number) =>
    client.delete(`/cards/${cardId}/photos/${photoId}`),
};

// === Wishlist ===
export const wishlist = {
  getByUser: (userId: number, gameId?: number | null) =>
    client.get<WishlistItem[]>(`/wishlist/user/${userId}`, { params: gameId ? { gameId } : undefined }),
  getById: (id: number) => client.get<WishlistItem>(`/wishlist/${id}`),
  create: (userId: number, data: CreateWishlistRequest) =>
    client.post<WishlistItem>(`/wishlist/user/${userId}`, data),
  update: (id: number, data: Partial<CreateWishlistRequest>) =>
    client.put<WishlistItem>(`/wishlist/${id}`, data),
  delete: (id: number) => client.delete(`/wishlist/${id}`),
  getMatches: (userId: number) =>
    client.get(`/wishlist/user/${userId}/all-matches`),
  topNearbyMatches: (userId: number, params?: Record<string, string | number>) =>
    client.get(`/wishlist/user/${userId}/top-nearby-matches`, { params }),
};

// === Scryfall ===
export const scryfall = {
  autocomplete: (q: string) =>
    client.get<ScryfallAutocomplete>('/scryfall/autocomplete', {
      params: { q },
    }),
  search: (q: string, page = 1) =>
    client.get<{ data: ScryfallCard[]; cards?: ScryfallCard[]; has_more: boolean; total_cards: number }>(
      '/scryfall/search',
      { params: { q, page } }
    ),
  getByName: (name: string) =>
    client.get<ScryfallCard>('/scryfall/cards/named', { params: { exact: name } }),
  importCard: (scryfallId: string) =>
    client.post('/scryfall/import', { scryfallId }),
};

// === Pokémon TCG ===
export const pokemontcg = {
  search: (q: string, page = 1) =>
    client.get<{ source: string; cards: any[]; totalCount: number }>(
      '/pokemontcg/search',
      { params: { q, page } }
    ),
  importCard: (pokemonTcgId: string) =>
    client.post<{ cardInfoId: number; isNew: boolean }>('/pokemontcg/import', { pokemonTcgId }),
};

// === Yu-Gi-Oh! ===
export const yugioh = {
  search: (q: string, page = 1) =>
    client.get<{ source: string; cards: any[]; totalCount: number }>(
      '/yugioh/search',
      { params: { q, page } }
    ),
  importCard: (yuGiOhId: number) =>
    client.post<{ cardInfoId: number; isNew: boolean }>('/yugioh/import', { yuGiOhId }),
};

// === One Piece TCG ===
export const onepiece = {
  search: (q: string, page = 1) =>
    client.get<{ source: string; cards: any[]; totalCount: number }>(
      '/onepiecetcg/search',
      { params: { q, page } }
    ),
  importCard: (code: string) =>
    client.post<{ cardInfoId: number; isNew: boolean }>('/onepiecetcg/import', { code }),
};

// === Users ===
export const users = {
  getProfile: (id: number) => client.get<User>(`/users/${id}`),
  getByUsername: (username: string) =>
    client.get<User>(`/users/by-username/${username}`),
  update: (id: number, data: {
    firstName?: string;
    lastName?: string;
    bio?: string;
    paypalUsername?: string;
    satispayUsername?: string;
    paymentQrCodeUrl?: string;
  }) =>
    client.put<User>(`/users/${id}`, data),
  updateLocation: (id: number, data: {
    city: string;
    province: string;
    country: string;
    postalCode?: string;
    latitude?: number;
    longitude?: number;
    maxDistanceKm?: number;
  }) => client.put<User>(`/users/${id}/location`, data),
  nearby: (lat: number, lon: number, radiusKm: number) =>
    client.get<User[]>('/users/nearby', {
      params: { latitude: lat, longitude: lon, radiusKm },
    }),
  byLocation: (params: Record<string, string | number>) =>
    client.get<User[]>('/users/by-location', { params }),
};

// === Events ===
export const events = {
  getUpcoming: (page = 1, pageSize = 20) =>
    client.get<PagedResult<CardEvent>>('/events', {
      params: { page, pageSize },
    }),
  getByCity: (city: string, page = 1) =>
    client.get<PagedResult<CardEvent>>(`/events/city/${city}`, {
      params: { page },
    }),
  /** Senza coordinate il backend usa la posizione del profilo. */
  getNearby: (lat?: number, lon?: number, radiusKm = 50) =>
    client.get<CardEvent[]>('/events/nearby', {
      params: { latitude: lat, longitude: lon, radiusKm },
    }),
  getById: (id: number) => client.get<import('../types').CardEventDetail>(`/events/${id}`),
  byStore: (storeId: number) => client.get<CardEvent[]>(`/events/store/${storeId}`),
  create: (data: {
    title: string; description?: string; type: number; startDate: string; endDate?: string;
    address: string; city: string; province?: string; postalCode?: string; country: string;
    latitude?: number; longitude?: number; maxParticipants?: number; isPublic: boolean;
    supportedGameIds?: string; storeId?: number;
    entryFeeEur?: number; registrationDeadline?: string; format?: string; gameId?: number;
  }) => client.post<CardEvent>('/events', data),
  confirmSpot: (id: number) => client.post<{ message: string }>(`/events/${id}/confirm-spot`),
  attendees: (id: number) => client.get<import('../types').EventAttendee[]>(`/events/${id}/attendees`),
  markPresent: (id: number, userId: number, present: boolean) =>
    client.post<{ userId: number; checkedInAt?: string | null }>(`/events/${id}/attendees/${userId}/checkin`, null, { params: { present } }),
  cancel: (id: number) => client.delete(`/events/${id}`),
  checkIn: (id: number) => client.post<{ message: string }>(`/events/${id}/checkin`),
  checkOut: (id: number) => client.post<{ message: string }>(`/events/${id}/checkout`),
  live: (id: number) => client.get<import('../types').EventLive>(`/events/${id}/live`),
  join: (id: number) => client.post(`/events/${id}/join`),
  leave: (id: number) => client.post(`/events/${id}/leave`),
};

// === CardInfos ===
export const cardInfos = {
  search: (name: string) =>
    client.get<{ id: number; name: string; cardSet?: { name: string } }[]>(
      '/cardinfos/search',
      { params: { name } }
    ),
  getById: (id: number) => client.get(`/cardinfos/${id}`),
};

// === Trade Offers ===
export interface InsightMetric { key: string; value: number | null; previous?: number | null; unit: 'count' | 'eur' | 'percent' | 'rating'; people: boolean }
export interface InsightSection { role: 'collector' | 'seller' | 'store' | 'organizer'; title?: string | null; storeId?: number | null; headline: InsightMetric; metrics: InsightMetric[] }
/** "I miei risultati": stessa pagina per tutti, una sezione in più per ogni ruolo. */
export const insights = {
  mine: (days = 30) => client.get<{ days: number; minPeople: number; sections: InsightSection[] }>('/me/insights', { params: { days } }),
};

export interface MeetupAttentionItem {
  meetupId: number;
  tradeOfferId: number;
  otherUsername: string;
  scheduledAt: string;
  locationName: string;
  address?: string | null;
  status: 'Proposed' | 'Accepted';
  /** Proposta nata con l'accettazione dello scambio da parte dell'altro. */
  withAcceptance: boolean;
  proposedByMe: boolean;
}
/** Appuntamenti da mostrare all'apertura del sito: proposte a cui rispondere e promemoria delle prossime 24 ore. */
export const meetupAttention = {
  get: () => client.get<{ toAnswer: MeetupAttentionItem[]; upcoming: MeetupAttentionItem[] }>('/meetups/attention'),
};

export interface LegalDocument { key: string; language: string; title: string; body: string; version: string; updatedAt: string; requiresAcceptance: boolean; hasPlaceholders: boolean }
export interface LegalDocumentLink { key: string; title: string; sortOrder: number }
export interface LegalTextRow {
  id: number; key: string; language: 'it' | 'en'; kind: 'document' | 'value' | 'snippet'; title: string; body: string; version: string;
  isPublished: boolean; showInFooter: boolean; requiresAcceptance: boolean; sortOrder: number; updatedAt: string; updatedById?: number | null;
}
/** Testi legali dal database (tabella LegalTexts): documenti, dati del titolare, banner. */
export const legal = {
  list: (lang?: string) => client.get<LegalDocumentLink[]>('/legal', { params: { lang } }),
  get: (key: string, lang?: string) => client.get<LegalDocument>(`/legal/${encodeURIComponent(key)}`, { params: { lang } }),
  termsStatus: () => client.get<{ required: boolean; currentVersion: string; acceptedVersion?: string | null }>('/legal/terms-status'),
  acceptTerms: () => client.post<{ acceptedVersion: string }>('/legal/accept-terms'),
  adminList: () => client.get<LegalTextRow[]>('/admin/legal-texts'),
  adminUpdate: (id: number, data: { title: string; body: string; isPublished: boolean; showInFooter: boolean; sortOrder: number }) =>
    client.put<LegalTextRow>(`/admin/legal-texts/${id}`, data),
  adminCreate: (data: Omit<LegalTextRow, 'id' | 'updatedAt' | 'updatedById'>) => client.post<LegalTextRow>('/admin/legal-texts', data),
};

export type TradeFailureReason = 'OtherNoShow' | 'OtherWithdrew' | 'CardsNotAsDescribed' | 'NoAgreement' | 'IChangedMind' | 'Safety' | 'Other';
export interface AwaitingOutcome {
  tradeOfferId: number;
  otherUsername: string;
  acceptedAt?: string | null;
  otherConfirmed: boolean;
  /** Entrambi hanno detto "Sono arrivato" all'incontro. */
  bothArrived?: boolean;
  youReceive: string[];
  youGive: string[];
}
export interface TradeOutcomeStats {
  days: number;
  accepted: number;
  completed: number;
  notCompleted: number;
  awaiting: number;
  awaitingOneConfirmation: number;
  completionRate: number;
  disputed: number;
  byReason: { reason: TradeFailureReason; count: number }[];
}

export const tradeOffers = {
  getMine: (params?: { page?: number; pageSize?: number; status?: TradeOfferStatus }) =>
    client.get<{ items: TradeOffer[]; totalCount: number }>('/tradeoffers', { params }),
  getById: (id: number) =>
    client.get<TradeOffer>(`/tradeoffers/${id}`),
  create: (data: CreateTradeOfferRequest) =>
    client.post<TradeOffer>('/tradeoffers', data),
  /** Accettare richiede già luogo e data dell'incontro: nasce insieme la proposta di appuntamento. */
  accept: (id: number, meetup: { scheduledAt: string; locationName: string; address?: string; latitude?: number; longitude?: number; notes?: string; storeId?: number; broadcastId?: number }) =>
    client.post<TradeOffer>(`/tradeoffers/${id}/accept`, { meetup }),
  reject: (id: number) =>
    client.post<TradeOffer>(`/tradeoffers/${id}/reject`),
  cancel: (id: number) =>
    client.post<TradeOffer>(`/tradeoffers/${id}/cancel`),
  counter: (id: number, data: Omit<CreateTradeOfferRequest, 'receiverId'>) =>
    client.post<TradeOffer>(`/tradeoffers/${id}/counter`, data),
  complete: (id: number) =>
    client.post<TradeOffer>(`/tradeoffers/${id}/complete`),
  review: (id: number, data: { rating: number; comment?: string; cardAsDescribed: boolean; timelyShipping: boolean; goodCommunication: boolean }) =>
    client.post(`/tradeoffers/${id}/review`, data),
  reviewsByUser: (userId: number, page = 1) =>
    client.get<import('../types').UserReviewsPage>(`/tradeoffers/reviews/user/${userId}`, { params: { page, pageSize: 20 } }),
  evaluate: (offeredCards: { cardId: number; quantity: number }[], requestedCards: { cardId: number; quantity: number }[]) =>
    client.post<import('../types').TradeEvaluation>('/tradeoffers/evaluate', { offeredCards, requestedCards }),
  suggest: (receiverId: number, requestedCards: { cardId: number; quantity: number }[]) =>
    client.post<import('../types').TradeSuggestion>('/tradeoffers/suggest', { receiverId, requestedCards }),
  /** "Completa lo scambio": carte dei negozi vicini che l'altro cerca, se si offre meno di quanto si chiede. */
  storeFillers: (data: { receiverId: number; offeredCards: { cardId: number; quantity: number }[]; requestedCards: { cardId: number; quantity: number }[]; storeCardIds: number[] }) =>
    client.post<{ gapEur: number; items: import('../types').StoreFiller[] }>('/tradeoffers/store-fillers', data),
  /** Scambi accettati da più di 48 ore (o dopo l'appuntamento) su cui dire se sono avvenuti. */
  awaitingOutcome: () => client.get<AwaitingOutcome[]>('/tradeoffers/awaiting-outcome'),
  notCompleted: (id: number, reason: TradeFailureReason, details?: string) =>
    client.post<{ status: string }>(`/tradeoffers/${id}/not-completed`, { reason, details }),
  outcomeStats: (days = 90) => client.get<TradeOutcomeStats>('/admin/trade-outcomes', { params: { days } }),
  reserveStoreCard: (offerId: number, itemId: number) =>
    client.post<{ reservationId: number; pickupCode: string; expiresAt: string }>(`/tradeoffers/${offerId}/store-cards/${itemId}/reserve`),
};

// === Messages / Chat ===
export const messages = {
  getConversations: () =>
    client.get<import('../types').ConversationPreview[]>('/messages/conversations'),
  getMessages: (conversationId: number, page = 1, pageSize = 50) =>
    client.get<{ totalCount: number; page: number; pageSize: number; messages: import('../types').ChatMessage[] }>(
      `/messages/conversations/${conversationId}`, { params: { page, pageSize } }),
  send: (recipientId: number, content: string, tradeOfferId?: number) =>
    client.post<{ messageId: number; conversationId: number; sentAt: string }>(
      '/messages/send', { recipientId, content, tradeOfferId }),
  getUnreadCount: () =>
    client.get<{ unreadCount: number }>('/messages/unread-count'),
};

// === Notifications ===
export const notifications = {
  getAll: (params?: { unreadOnly?: boolean; page?: number; pageSize?: number }) =>
    client.get<{ totalCount: number; page: number; pageSize: number; notifications: Notification[] }>('/notifications', { params }),
  markAsRead: (id: number) =>
    client.put(`/notifications/${id}/read`),
  markAllAsRead: () =>
    client.put('/notifications/read-all'),
  getUnreadCount: () =>
    client.get<{ unreadCount: number }>('/notifications/unread-count'),
  delete: (id: number) =>
    client.delete(`/notifications/${id}`),
  getPreferences: () =>
    client.get<{ preferences: NotificationPreference[] }>('/notifications/preferences'),
  updatePreferences: (preferences: { typeId: number; isEnabled: boolean }[]) =>
    client.put('/notifications/preferences', { preferences }),
};

// === Favorites ===
export const favorites = {
  getAll: () =>
    client.get<{ count: number; favorites: any[] }>('/favorites'),
  add: (cardId: number) =>
    client.post(`/favorites/${cardId}`),
  remove: (cardId: number) =>
    client.delete(`/favorites/${cardId}`),
  check: (cardId: number) =>
    client.get<{ isFavorite: boolean }>(`/favorites/check/${cardId}`),
  getCardIds: () =>
    client.get<{ cardIds: number[] }>('/favorites/card-ids'),
};

// === Games ===
export const games = {
  getAll: () => client.get<{ id: number; name: string; description?: string; publisher: string; isActive: boolean }[]>('/games'),
};

// === Matchmaking ===
export const matchmaking = {
  getMatches: (params?: { radiusKm?: number; latitude?: number; longitude?: number; gameId?: number | null; limit?: number; mutualOnly?: boolean }) => {
    const { gameId, ...rest } = params ?? {};
    return client.get<import('../types').MatchmakingResponse>('/matchmaking', {
      params: { ...rest, ...(gameId ? { gameId } : {}) },
    });
  },
};

// === Price Tracking ===
export const priceTracking = {
  portfolio: () => client.get('/pricetracking/portfolio'),
  movers: (limit = 10) =>
    client.get('/pricetracking/portfolio/movers', { params: { limit } }),
  analyzeTrade: (offeredCardIds: number[], requestedCardIds: number[]) =>
    client.post('/pricetracking/analyze-trade', {
      offeredCardIds,
      requestedCardIds,
    }),
  history: (cardInfoId: number, days = 90) =>
    client.get<import('../types').PriceHistoryData>(`/pricetracking/history/${cardInfoId}`, { params: { days } }),
  getSpikes: (gameId?: number | null) =>
    client.get<import('../types').PriceSpike[]>('/pricetracking/spikes', { params: gameId ? { gameId } : undefined }),
  checkSpikes: () =>
    client.post<{ spikeCount: number; message: string }>('/pricetracking/spikes/check'),
  getSpikeSettings: () =>
    client.get<import('../types').SpikeSettings>('/pricetracking/spike-settings'),
  updateSpikeSettings: (thresholdPercentage: number) =>
    client.put('/pricetracking/spike-settings', { thresholdPercentage }),
};

// === Import collezione (CSV, Magic) ===
export const collectionImport = {
  preview: (csv: string, catalogKey?: string) =>
    client.post<import('../types').ImportPreview>('/import/collection/preview', { csv, catalogKey }, { timeout: 300_000 }),
  commit: (rows: import('../types').ImportCommitRow[], isAvailableForTrade: boolean) =>
    client.post<import('../types').ImportCommitResult>('/import/collection/commit', { rows, isAvailableForTrade }, { timeout: 300_000 }),
};

// === Sicurezza: blocchi, segnalazioni, moderazione ===
export const safety = {
  block: (userId: number) => client.post<{ message: string }>(`/users/${userId}/block`),
  unblock: (userId: number) => client.delete<{ message: string }>(`/users/${userId}/block`),
  blocked: () => client.get<{ userId: number; username: string; blockedAt: string }[]>('/users/blocked'),
  report: (data: { reportedUserId: number; reason: number; details?: string; tradeOfferId?: number }) =>
    client.post<{ message: string }>('/reports', data),
};

export const moderation = {
  reports: (status: 'open' | 'closed' | 'all' = 'open', page = 1) =>
    client.get<{ total: number; page: number; pageSize: number; items: import('../types').ModerationReport[] }>(
      '/moderation/reports', { params: { status, page } }),
  resolve: (id: number, data: { outcome: 'resolved' | 'dismissed'; note?: string; suspendUser?: boolean }) =>
    client.post<{ message: string }>(`/moderation/reports/${id}/resolve`, data),
};

// === Appuntamenti di scambio ===
export const meetups = {
  list: (tradeOfferId: number) =>
    client.get<import('../types').TradeMeetup[]>(`/tradeoffers/${tradeOfferId}/meetups`),
  suggestions: (tradeOfferId: number) =>
    client.get<MeetupSpot[]>(`/tradeoffers/${tradeOfferId}/meetups/suggestions`),
  propose: (tradeOfferId: number, data: { scheduledAt: string; locationName: string; address?: string; latitude?: number; longitude?: number; notes?: string; storeId?: number; broadcastId?: number }) =>
    client.post<import('../types').TradeMeetup>(`/tradeoffers/${tradeOfferId}/meetups`, data),
  accept: (tradeOfferId: number, meetupId: number) =>
    client.post<import('../types').TradeMeetup>(`/tradeoffers/${tradeOfferId}/meetups/${meetupId}/accept`),
  decline: (tradeOfferId: number, meetupId: number) =>
    client.post<import('../types').TradeMeetup>(`/tradeoffers/${tradeOfferId}/meetups/${meetupId}/decline`),
  cancel: (tradeOfferId: number, meetupId: number) =>
    client.post<import('../types').TradeMeetup>(`/tradeoffers/${tradeOfferId}/meetups/${meetupId}/cancel`),
  /** "Sono arrivato": il server confronta la posizione col luogo e salva solo l'esito. */
  arrived: (tradeOfferId: number, meetupId: number, position: { latitude: number; longitude: number; accuracy?: number }) =>
    client.post<import('../types').TradeMeetup>(`/tradeoffers/${tradeOfferId}/meetups/${meetupId}/arrived`, position),
};

// === Notifiche push (Web Push) ===
export const pushApi = {
  publicKey: () => client.get<{ enabled: boolean; publicKey?: string }>('/push/public-key'),
  subscribe: (data: { endpoint: string; keys: { p256dh: string; auth: string } }) =>
    client.post<{ message: string }>('/push/subscribe', data),
  unsubscribe: (endpoint: string) => client.post<{ message: string }>('/push/unsubscribe', { endpoint }),
  test: () => client.post<{ message: string }>('/push/test'),
};

// === Negozi ===
export const buyList = {
  list: (storeId: number) => client.get<import('../types').StoreBuyOrder[]>(`/stores/${storeId}/buy-orders`),
  create: (storeId: number, data: import('../types').BuyOrderInput) => client.post<{ id: number }>(`/stores/${storeId}/buy-orders`, data),
  update: (storeId: number, orderId: number, data: import('../types').BuyOrderInput) => client.put<{ id: number }>(`/stores/${storeId}/buy-orders/${orderId}`, data),
  accept: (offerId: number, note?: string) => client.post(`/buy-offers/${offerId}/accept`, { note }),
  reject: (offerId: number, note?: string) => client.post(`/buy-offers/${offerId}/reject`, { note }),
  complete: (offerId: number) => client.post(`/buy-offers/${offerId}/complete`),
  forMe: () => client.get<import('../types').BuyOrderForMe[]>('/buy-orders/for-me'),
  propose: (orderId: number, cardId: number, quantity: number) => client.post(`/buy-orders/${orderId}/offers`, { cardId, quantity }),
  withdraw: (offerId: number) => client.post(`/buy-offers/${offerId}/withdraw`),
};

// === Vetrina del negozio (pubblica, anche da incorporare nel sito del negozio) ===
export const storeShowcase = {
  /** Vetrina pubblica, senza accesso. count=false: anteprima del titolare, non conta come visualizzazione */
  publicView: (slug: string, count = true) =>
    client.get<import('../types').PublicShowcase>(`/public/vetrina/${encodeURIComponent(slug)}`, { params: count ? undefined : { count: false } }),
  click: (slug: string) => client.post(`/public/vetrina/${encodeURIComponent(slug)}/click`),
  mine: (storeId: number) => client.get<import('../types').StoreShowcaseEdit>(`/stores/${storeId}/showcase`),
  save: (storeId: number, data: { slug: string; displayName: string; bio?: string | null; featuredCardIds: number[] }) =>
    client.put<{ message: string; slug: string }>(`/stores/${storeId}/showcase`, data),
  stats: (storeId: number) => client.get<import('../types').StoreShowcaseStats>(`/stores/${storeId}/showcase/stats`),
};

// === "Avvisami quando arriva" ===
export const cardRequests = {
  create: (storeId: number, cardInfoId: number) =>
    client.post<import('../types').StoreCardRequest>(`/stores/${storeId}/card-requests`, { cardInfoId }),
  mine: (storeId?: number) =>
    client.get<import('../types').StoreCardRequest[]>('/card-requests/mine', { params: storeId ? { storeId } : undefined }),
  cancel: (id: number) => client.delete(`/card-requests/${id}`),
  /** Per il titolare: carte richieste da almeno 3 persone (mai chi ha chiesto) */
  demand: (storeId: number) => client.get<import('../types').StoreCardRequestDemand>(`/stores/${storeId}/card-requests/demand`),
};

// === Tavoli da gioco ===
export const playTables = {
  day: (storeId: number, date?: string) =>
    client.get<import('../types').TablesDay>(`/stores/${storeId}/tables`, { params: date ? { date } : undefined }),
  save: (storeId: number, tables: { id?: number | null; name?: string | null; seats: number }[]) =>
    client.put<{ id: number; name: string; seats: number }[]>(`/stores/${storeId}/tables`, { tables }),
  book: (storeId: number, data: { tableId: number; date: string; start: string; durationMinutes: number; gameId?: number | null; format?: string; partySize: number; openToOthers: boolean }) =>
    client.post<{ id: number }>(`/stores/${storeId}/tables/bookings`, data),
  join: (bookingId: number) => client.post<{ seatId: number }>(`/tables/bookings/${bookingId}/join`),
  leave: (bookingId: number) => client.post(`/tables/bookings/${bookingId}/leave`),
  cancel: (bookingId: number) => client.post(`/tables/bookings/${bookingId}/cancel`),
  decide: (seatId: number, accept: boolean) => client.post(`/tables/seats/${seatId}/decide`, { accept }),
  mine: () => client.get<import('../types').MyTableBooking[]>('/tables/mine'),
};

export const reservations = {
  storeCards: (storeId: number, params?: { q?: string; gameId?: number; page?: number; pageSize?: number; wanted?: boolean; cardId?: number }) =>
    client.get<import('../types').StoreCardsPage>(`/stores/${storeId}/cards`, { params }),
  create: (storeId: number, cardId: number, quantity = 1, fromShowcase = false) =>
    client.post<import('../types').Reservation>(`/stores/${storeId}/reservations`, { cardId, quantity, fromShowcase }),
  mine: () => client.get<import('../types').Reservation[]>('/reservations/mine'),
  forStore: (storeId: number) => client.get<import('../types').Reservation[]>(`/stores/${storeId}/reservations`),
  /** Il negozio può indicare il prezzo che chiederà in cassa: se cambia, il cliente viene avvisato. */
  confirm: (id: number, priceEur?: number | null) =>
    client.post<import('../types').Reservation>(`/reservations/${id}/confirm`, priceEur != null ? { priceEur } : {}),
  setPrice: (id: number, priceEur: number) => client.post<import('../types').Reservation>(`/reservations/${id}/price`, { priceEur }),
  pickup: (id: number, code: string) => client.post<import('../types').Reservation>(`/reservations/${id}/pickup`, { code }),
  cancel: (id: number) => client.post<import('../types').Reservation>(`/reservations/${id}/cancel`),
  noShow: (id: number) => client.post<import('../types').Reservation>(`/reservations/${id}/no-show`),
  /** Il negozio chiude senza codice: ritirata o non ritirata. */
  close: (id: number, pickedUp: boolean) => client.post<import('../types').Reservation>(`/reservations/${id}/close`, { pickedUp }),
  /** Prenotazioni confermate e scadute su cui il negozio deve dire com'è andata. */
  storeAttention: () => client.get<import('../types').Reservation[]>('/reservations/store-attention'),
  topCards: (storeId: number) => client.get<import('../types').TopRequestedCard[]>(`/stores/${storeId}/reservations/top-cards`),
};

export const traderOffer = {
  get: (storeId: number) => client.get<import('../types').TraderOfferSettings>(`/stores/${storeId}/trader-offer`),
  set: (storeId: number, text: string, active: boolean) =>
    client.put<{ text?: string | null; active: boolean }>(`/stores/${storeId}/trader-offer`, { text, active }),
  redeem: (storeId: number, code: string, amountEur?: number | null) =>
    client.post<{ code: string; offerText: string; amountEur?: number | null }>(`/stores/${storeId}/trader-offer/redeem`, { code, amountEur }),
  /** 204 (data vuoto) se per l'incontro non c'è un'offerta. */
  forMeetup: (tradeOfferId: number, meetupId: number) =>
    client.get<import('../types').MeetupStoreOffer | ''>(`/tradeoffers/${tradeOfferId}/meetups/${meetupId}/store-offer`),
};

export interface HomeStore { id: number; name: string; city: string; slug?: string | null; address: string }

export const stores = {
  list: (params?: { latitude?: number; longitude?: number; radiusKm?: number; gameId?: number; meetupOnly?: boolean; q?: string }) =>
    client.get<import('../types').Store[]>('/stores', { params }),
  get: (id: number) => client.get<import('../types').Store>(`/stores/${id}`),
  mine: () => client.get<import('../types').Store[]>('/stores/mine'),
  bySlug: (slug: string) => client.get<{ id: number; name: string; city: string; slug: string }>(`/stores/by-slug/${encodeURIComponent(slug)}`),
  /** Per il titolare: cosa c'è da fare oggi e a che punto è l'avvio del negozio */
  dashboard: (id: number) => client.get<import('../types').StoreDashboard>(`/stores/${id}/dashboard`),
  attributions: (id: number) => client.get<{ total: number; last30Days: number; homeCustomers?: number | null }>(`/stores/${id}/attributions`),
  // Negozio di casa: visibile solo all'utente, proposto per primo come punto d'incontro tra i partner
  home: () => client.get<{ store?: HomeStore | null }>('/stores/home'),
  setHome: (id: number, onlyIfUnset = false) =>
    client.put<{ homeStoreId: number; changed: boolean }>(`/stores/${id}/home`, null, { params: onlyIfUnset ? { onlyIfUnset } : undefined }),
  clearHome: () => client.delete('/stores/home'),
  reports: (id: number) => client.get<import('../types').StoreReports>(`/stores/${id}/reports`),
  demand: (id: number) => client.get<import('../types').StoreDemand>(`/stores/${id}/demand`),
  notifyInterested: (id: number, cardInfoId: number) => client.post<{ sent: number; skipped: number }>(`/stores/${id}/demand/notify`, { cardInfoId }),
  meetups: (id: number) => client.get<{ upcoming: { id: number; scheduledAt: string }[]; completedLast30Days: number }>(`/stores/${id}/meetups`),
  create: (data: import('../types').StoreInput) => client.post<import('../types').Store>('/stores', data),
  update: (id: number, data: import('../types').StoreInput) => client.put<import('../types').Store>(`/stores/${id}`, data),
  pending: (status: 'pending' | 'verified' | 'rejected' | 'suspended' = 'pending') =>
    client.get<{ ownerUsername: string; createdAt: string; store: import('../types').Store }[]>('/moderation/stores', { params: { status } }),
  review: (id: number, decision: 'verify' | 'reject' | 'suspend', note?: string) =>
    client.post<{ message: string }>(`/moderation/stores/${id}/review`, { decision, note }),
};

// === Inviti ===
export const referrals = {
  mine: () => client.get<{
    code: string; link: string; invitedCount: number;
    invited: { username: string; joinedAt: string; completedTrades: number; active?: boolean }[];
    reward?: { qualified: number; towardsNext: number; perReward: number; monthsEarned: number; monthsThisYear: number; maxMonthsPerYear: number };
  }>('/referrals/me'),
  lookup: (code: string) => client.get<{ username: string }>(`/referrals/${code}`),
};


// === Abbonamenti alla piattaforma ===
export const commissions = {
  forStore: (storeId: number) => client.get<{
    rate: number; maturingEur: number; availableEur: number; creditedEur: number; thisMonthEur: number; thisMonthCount: number;
    recent: { paidAt: string; amountEur: number; status: string }[];
    payouts: { id: number; month: string; amountEur: number; method: string; status: string }[];
  }>(`/stores/${storeId}/commissions`),
};

export const purchases = {
  products: () => client.get<{ enabled: boolean; products: { code: string; type: string; name: string; quantity: number; priceEur: number }[] }>('/purchases/products'),
  checkout: (productCode: string, refId?: number) => client.post<{ url: string; purchaseId: number }>('/purchases/checkout', { productCode, refId }),
  mine: () => client.get<{ credits: number; purchases: { id: number; productCode: string; type: string; quantity: number; amountEur: number; status: string; createdAt: string; paidAt?: string | null; refundedAt?: string | null }[] }>('/purchases/mine'),
};

export const me = {
  entitlements: () => client.get<import('../types').Entitlements>('/me/entitlements'),
};

export const billing = {
  plans: () => client.get<import('../types').SubscriptionPlan[]>('/subscriptions/plans'),
  options: () => client.get<import('../types').BillingOptions>('/subscriptions/billing-options'),
  current: () => client.get<import('../types').SubscriptionState>('/subscriptions/current'),
  history: () => client.get<import('../types').UserSubscription[]>('/subscriptions/history'),
  bankTransfer: (planId: number) =>
    client.post<import('../types').BankTransferInstructions>('/subscriptions/bank-transfer', { planId }),
  cancelBankTransfer: (id: number) => client.delete<{ message: string }>(`/subscriptions/bank-transfer/${id}`),
  cancelRenewal: () => client.post<{ message: string; activeUntil: string }>('/subscriptions/cancel', {}),
  checkout: (planId: number) => client.post<{ url: string }>('/billing/stripe/checkout', { planId }),
  portal: () => client.post<{ url: string }>('/billing/stripe/portal'),
};

export const adminBilling = {
  list: (params: { status?: string; q?: string; page?: number }) =>
    client.get<{ total: number; page: number; items: import('../types').AdminSubscriptionRow[] }>('/admin/billing/subscriptions', { params }),
  confirm: (id: number, data: { amountPaid?: number; note?: string }) =>
    client.post<{ message: string }>(`/admin/billing/subscriptions/${id}/confirm`, data),
  revoke: (id: number, note?: string) =>
    client.post<{ message: string }>(`/admin/billing/subscriptions/${id}/revoke`, { note }),
  grant: (data: { user: string; planId: number; amountPaid: number; endDate?: string; paymentReference?: string; note?: string }) =>
    client.post<{ message: string }>('/admin/billing/grant', data),
};

// === Statistiche, export e ricerca avanzata (Premium) ===
export const statistics = {
  basic: () => client.get<import('../types').BasicStats>('/statistics/collection/basic'),
  insights: (days: number) => client.get<import('../types').CollectionInsights>('/statistics/collection/insights', { params: { days } }),
};

/** Scarica un file dall'API (con il token) e lo salva con il nome indicato dal server. */
export async function downloadExport(path: 'collection/csv' | 'collection/json' | 'wishlist/csv') {
  const res = await client.get<Blob>(`/export/${path}`, { responseType: 'blob' });
  const disposition = String(res.headers['content-disposition'] ?? '');
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
  const name = match ? decodeURIComponent(match[1]) : `cardexchange_${path.replace('/', '.')}`;
  const url = URL.createObjectURL(res.data);
  const a = document.createElement('a');
  a.href = url;
  a.download = name;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export const advancedSearch = {
  search: (params: import('../types').AdvancedSearchParams) =>
    client.post<import('../types').AdvancedSearchResponse>('/search/advanced', params),
};

// === Catalogo comune ai giochi gestiti da provider (es. Lorcana) ===
export interface CatalogCardDto {
  externalId: string;
  name: string;
  subtitle?: string;
  setCode?: string;
  setName?: string;
  number?: string;
  rarity?: string;
  imageSmall?: string;
  imageLarge?: string;
  priceEur?: number;
  priceEurFoil?: number;
  priceConverted?: boolean;
}

export const catalog = {
  /** Ultimo aggiornamento riuscito di carte e prezzi (recupero notturno); pricesUpdatedAt = il più vecchio tra i giochi. */
  syncStatus: () => client.get<{ pricesUpdatedAt?: string | null; games: { gameKey: string; lastSuccessAt?: string | null; cards: number; lastRunFailed: boolean }[] }>('/catalog/sync-status'),
  providers: () => client.get<{ key: string; gameName: string; importHint: string }[]>('/catalog/providers'),
  search: (key: string, q: string) => client.get<{ cards: CatalogCardDto[] }>(`/catalog/${key}/search`, { params: { q } }),
  importCard: (key: string, externalId: string) =>
    client.post<{ cardInfoId: number; isNew: boolean }>(`/catalog/${key}/import`, { externalId }),
};

// === "Segui" e avvisi "Sono qui" ===
export interface FollowStatus { following: boolean; followers: number }

export interface LiveBroadcast {
  id: number;
  author: { id: number; username: string; avatarUrl?: string };
  store?: { id: number; name: string } | null;
  event?: { id: number; title: string } | null;
  placeName: string;
  spotDetail?: string | null;
  message?: string | null;
  latitude: number;
  longitude: number;
  startsAt: string;
  endsAt: string;
  isLive: boolean;
  isMine: boolean;
  distanceKm?: number | null;
  recipientCount?: number | null;
}

export interface FollowingList {
  users: { id: number; username: string; avatarUrl?: string; city?: string; live?: { id: number; placeName: string } | null }[];
  stores: { id: number; name: string; city: string; live?: { id: number; placeName: string } | null }[];
  followers: number;
}

export interface CreateBroadcastPayload {
  storeId?: number;
  eventId?: number;
  placeName: string;
  spotDetail?: string;
  message?: string;
  latitude?: number;
  longitude?: number;
  durationMinutes: number;
}

export const follows = {
  list: () => client.get<FollowingList>('/follows'),
  userStatus: (id: number) => client.get<FollowStatus>(`/follows/users/${id}`),
  followUser: (id: number) => client.post<FollowStatus>(`/follows/users/${id}`),
  unfollowUser: (id: number) => client.delete<FollowStatus>(`/follows/users/${id}`),
  storeStatus: (id: number) => client.get<FollowStatus>(`/follows/stores/${id}`),
  followStore: (id: number) => client.post<FollowStatus>(`/follows/stores/${id}`),
  unfollowStore: (id: number) => client.delete<FollowStatus>(`/follows/stores/${id}`),
};

export const broadcasts = {
  create: (payload: CreateBroadcastPayload) => client.post<LiveBroadcast>('/broadcasts', payload),
  live: (coords?: { latitude: number; longitude: number }) => client.get<LiveBroadcast[]>('/broadcasts/live', { params: coords }),
  mine: () => client.get<{ items: LiveBroadcast[]; remainingToday: number; maxPerDay: number; followers: number }>('/broadcasts/mine'),
  get: (id: number) => client.get<LiveBroadcast>(`/broadcasts/${id}`),
  end: (id: number) => client.post<LiveBroadcast>(`/broadcasts/${id}/end`),
};

/** Negozio suggerito come punto di scambio sicuro per un appuntamento. */
export interface MeetupSpot {
  /** "store" = negozio; "stall" = bancarella/stand di uno dei due con "Sono qui" attivo (proposta per prima). */
  kind: 'store' | 'stall';
  storeId?: number | null;
  broadcastId?: number | null;
  /** Solo per la bancarella: quando c'è (UTC), se è la mia e di chi è. */
  availableFrom?: string | null;
  availableUntil?: string | null;
  isMine?: boolean;
  hostUsername?: string | null;
  name: string;
  address: string;
  city: string;
  latitude: number;
  longitude: number;
  openingHours?: string | null;
  isPartner: boolean;
  /** È il mio negozio di casa (quello dell'altro utente non viene mai indicato). */
  isMyHomeStore?: boolean;
  /** Negozio dove si compra la carta aggiunta per pareggiare lo scambio. */
  isTradeStore?: boolean;
  distanceFromMeKm?: number | null;
  distanceFromOtherKm?: number | null;
}

// === Account e privacy (GDPR) ===
export const account = {
  /** Tutti i dati personali in un file JSON. */
  exportData: () => client.get<Blob>('/account/export-data', { responseType: 'blob' }),
  /** Elimina l'account: serve lo username come conferma. */
  deleteAccount: (confirmUsername: string) => client.delete('/account/delete-account', { params: { confirmUsername } }),
  /** Fuso orario e lingua del dispositivo, per orari e testi di notifiche ed email. */
  setLocale: (data: { timeZone?: string; language?: string }) => client.put('/account/locale', data),
};

// === Monitoraggio (amministratori) ===
export interface MonitoringOverview {
  errors: { id: number; source: 'Server' | 'Client'; category: string; message: string; detail?: string | null; path?: string | null; count: number; firstSeenAt: string; lastSeenAt: string; isResolved: boolean }[];
  openGroups: number;
  seenLast24h: number;
  catalogs: { key: string; lastCheckAt?: string | null; lastOkAt?: string | null; lastFailAt?: string | null; consecutiveFailures: number; lastError?: string | null; isUp: boolean }[];
  localCopy?: { cards: number; sets: number; lastMirroredAt?: string | null };
}

export interface RateMetric { eligible: number; count: number; rate?: number | null }
export interface PlanMetricsResult {
  city: string | null;
  matchWithin48h: RateMetric;
  weeklyActiveUsers: number;
  tradesCompletedLastWeek: number;
  retentionAfter4Weeks: RateMetric;
  activeStores: number;
  broadcastsLastWeek: number;
  totalUsers: number;
  weeks: { from: string; activeUsers: number; newUsers: number; tradesCompleted: number; broadcasts: number }[];
  cities: { city: string; users: number }[];
}

export const planMetrics = {
  get: (city?: string) => client.get<PlanMetricsResult>('/admin/metrics', { params: { city: city || undefined } }),
};

export const monitoring = {
  overview: (includeResolved = false) => client.get<MonitoringOverview>('/admin/monitoring', { params: { includeResolved } }),
  resolve: (id: number) => client.post(`/admin/monitoring/errors/${id}/resolve`),
};

export type LoyaltyInfo = {
  active: boolean; hasPlan?: boolean; configured?: boolean; stampsRequired?: number; rewardDescription?: string; isActive?: boolean;
  myStamps?: number;
  stats?: { customers: number; withTwoOrMore: number; rewardsReady: number; redeemedThisMonth: number; stampsThisMonth: number } | null;
};
export type LoyaltyCardInfo = {
  storeId: number; storeName: string; storeSlug?: string; city: string; stamps: number; stampsRequired: number;
  reward: string; rewardReady: boolean; rewardsRedeemed: number; lastStampAt?: string;
};
export type LoyaltyScanResult = { message: string; stamped?: boolean; username?: string; stamps: number; stampsRequired: number; rewardReady: boolean };

export const loyalty = {
  forStore: (storeId: number) => client.get<LoyaltyInfo>(`/stores/${storeId}/loyalty`),
  configure: (storeId: number, body: { stampsRequired: number; rewardDescription: string; isActive: boolean }) =>
    client.put(`/stores/${storeId}/loyalty`, body),
  stamp: (storeId: number, token: string) => client.post<LoyaltyScanResult>(`/stores/${storeId}/loyalty/stamp`, { token }),
  redeem: (storeId: number, token: string) => client.post<LoyaltyScanResult>(`/stores/${storeId}/loyalty/redeem`, { token }),
  mine: () => client.get<LoyaltyCardInfo[]>('/me/loyalty'),
  pass: () => client.get<{ token: string; expiresAt: string }>('/me/loyalty/pass'),
};

export type ScanCandidate = {
  cardInfoId: number; externalId?: string; name: string; setName?: string; number?: string; rarity?: string;
  imageSmall?: string; imageLarge?: string; score: number; textMatch: boolean;
};
export type ScanMatch = { indexed: boolean; confident?: boolean; candidates: ScanCandidate[] };

export const scan = {
  match: (body: { gameId?: number | null; vectors: string[]; names?: string[]; number?: string | null }) =>
    client.post<ScanMatch>('/scan/match', body),
};

export type PromotionTypeName = 'FeaturedEvent' | 'SponsoredBroadcast' | 'StoreSlot' | 'ShowcaseSlot';
export const PROMOTION_TYPE: Record<PromotionTypeName, number> = { FeaturedEvent: 1, SponsoredBroadcast: 2, StoreSlot: 3, ShowcaseSlot: 4 };
export type Promotion = {
  id: number; type: PromotionTypeName; targetId: number; title?: string; radiusKm: number; startsAt: string; endsAt: string;
  status: 'PendingPayment' | 'Active' | 'Completed' | 'Rejected' | 'Cancelled' | 'Draft'; paidWith: string;
  priceCredits: number; priceEur: number; reach: number; impressions: number; clicks: number; deliveredAt?: string; rejectionReason?: string;
};
export type PromotionPricing = {
  creditPriceEur: number; minRadiusKm: number; maxRadiusKm: number; balance: number; monthlyCredits: number;
  types: { type: PromotionTypeName; prices: { upToKm: number; credits: number; eur: number }[] }[];
};
export type PromotionEstimate = { inRadius: number; reachable: number; priceCredits: number; priceEur: number };
export type SponsoredEvent = {
  promotionId: number; sponsored: true; sponsor: string; id: number; title: string; type: string; startDate: string;
  city: string; address: string; imageUrl?: string; storeId?: number;
};

export const promotions = {
  pricing: () => client.get<PromotionPricing>('/promotions/pricing'),
  targets: () => client.get<{ events: { id: number; title: string; city: string; startsAt: string; hasLocation: boolean }[]; broadcasts: { id: number; title: string; endsAt: string }[]; stores: { id: number; title: string; city: string }[]; showcases: { id: number; title: string; slug: string }[] }>('/promotions/targets'),
  estimate: (type: PromotionTypeName, targetId: number, radiusKm: number) =>
    client.get<PromotionEstimate>('/promotions/estimate', { params: { type: PROMOTION_TYPE[type], targetId, radiusKm } }),
  create: (type: PromotionTypeName, targetId: number, radiusKm: number, days?: number, slot?: { title: string; body?: string }) =>
    client.post<Promotion>('/promotions', { type: PROMOTION_TYPE[type], targetId, radiusKm, days, slotTitle: slot?.title, slotBody: slot?.body }),
  pay: (id: number, method: 'credits' | 'card') => client.post<{ message?: string; url?: string; promotion?: Promotion }>(`/promotions/${id}/pay`, { method }),
  cancel: (id: number) => client.post(`/promotions/${id}/cancel`),
  mine: () => client.get<Promotion[]>('/promotions/mine'),
  featuredEvents: (coords?: { latitude: number; longitude: number } | null) =>
    client.get<SponsoredEvent[]>('/promotions/featured-events', { params: coords ?? {} }),
  click: (id: number) => client.post(`/promotions/${id}/click`),
  report: (id: number, reason?: string) => client.post(`/promotions/${id}/report`, { reason }),
};

export type ShowcaseCard = {
  id: number; cardInfoId: number; name: string; setName?: string; number?: string; imageUrl?: string;
  condition: string; finish: string; language?: string; price?: number; priceKind: 'asking' | 'market'; quantity: number;
};
export type Showcase = {
  id: number; slug: string; displayName: string; bio?: string; coverImageUrl?: string; isOwner: boolean;
  seller: { id: number; username: string; avatarUrl?: string; reputationScore: number; totalTradesCompleted: number; followers: number };
  live?: { id: number; placeName: string; spotDetail?: string; endsAt: string; approxKm?: number } | null;
  featured: ShowcaseCard[]; cards: ShowcaseCard[]; totalCards: number;
};
export type MyShowcase = {
  hasPlan: boolean; exists: boolean; slug: string; displayName: string; bio?: string; coverImageUrl?: string;
  featuredCardIds: number[]; cards: ShowcaseCard[];
};
export type ShowcaseStats = { visits: number; savedCards: number; contacts: number; broadcasts: number; reached: number; followers: number };

export const showcase = {
  get: (slug: string) => client.get<Showcase>(`/showcase/${encodeURIComponent(slug)}`),
  mine: () => client.get<MyShowcase>('/me/showcase'),
  save: (body: { slug: string; displayName: string; bio?: string; coverImageUrl?: string; featuredCardIds: number[] }) =>
    client.put<{ message: string; slug: string }>('/me/showcase', body),
  stats: () => client.get<ShowcaseStats>('/me/showcase/stats'),
};

export const SLOT_PLACEMENT = { HomeFeed: 1, ExploreCards: 2, ExploreStores: 3 } as const;
export type SlotPlacementName = keyof typeof SLOT_PLACEMENT;
export type SponsoredSlotView = {
  id: number; title: string; body: string; imageUrl?: string; targetUrl: string; sponsor: string; brand: boolean;
  why: { zone: 'Italia' | 'Zona'; city?: string; radiusKm?: number; game?: string };
};
export type SponsorInfo = { id: number; name: string; logoUrl?: string; description?: string; hasWebsite: boolean };
export type AdminSponsorship = {
  id: number; scope: 'Event' | 'CityTradeNights' | 'Month'; scopeRef?: string; placement: 'EventPage' | 'TradeNightBanner' | 'Slot';
  startsAt: string; endsAt: string; slotPlacement?: SlotPlacementName; slotTitle?: string; slotBody?: string; gameId?: number;
  impressions: number; clicks: number;
};
export type AdminSponsor = {
  id: number; name: string; logoUrl?: string; websiteUrl?: string; contactEmail?: string; description?: string; isActive: boolean;
  websiteClicks: number; sponsorships: AdminSponsorship[];
};

export const sponsored = {
  slot: (placement: SlotPlacementName, params: { lat?: number; lon?: number; gameId?: number | null }) =>
    client.get<SponsoredSlotView | ''>('/slots', { params: { placement: SLOT_PLACEMENT[placement], lat: params.lat, lon: params.lon, gameId: params.gameId ?? undefined } }),
  click: (id: number) => client.post(`/slots/${id}/click`),
  sponsor: (id: number) => client.get<SponsorInfo>(`/sponsors/${id}`),
  adminList: () => client.get<AdminSponsor[]>('/admin/sponsors'),
  adminSave: (body: { name: string; logoUrl?: string; websiteUrl?: string; contactEmail?: string; description?: string; isActive: boolean }, id?: number) =>
    id ? client.put(`/admin/sponsors/${id}`, body) : client.post('/admin/sponsors', body),
  adminSaveShip: (body: {
    sponsorId: number; scope: number; scopeRef?: string; placement: number; startsAt: string; endsAt: string;
    slotPlacement?: number; slotTitle?: string; slotBody?: string; gameId?: number;
  }) => client.post('/admin/sponsorships', body),
  adminDeleteShip: (id: number) => client.delete(`/admin/sponsorships/${id}`),
};

export type PackageTier = 'Base' | 'Plus' | 'Region';
export const PACKAGE_TIER: Record<PackageTier, number> = { Base: 1, Plus: 2, Region: 3 };
export type EventPackageInfo = {
  active: boolean; tier?: PackageTier; floorPlanImageUrl?: string; canBuyByCard: boolean;
  /** Espositori inclusi nel profilo (Negozio, Organizzatore), senza acquisto. */
  byProfile?: boolean;
  /** Piantina disponibile. */
  floorPlan?: boolean;
  tiers: { tier: PackageTier; priceEur: number; featuredRadiusKm?: number }[];
  results?: { pageViews: number; exhibitors: number; accepted: number; broadcasts: number; newFollowers: number } | null;
};
export type ManagedExhibitor = { id: number; name: string; boothCode: string; description?: string; inviteToken: string; acceptedAt?: string; acceptedAs?: string };
export type PublicExhibitor = { id: number; name: string; userId: number; storeId?: number; boothCode: string; description?: string; liveBroadcastId?: number; wantedCards: number };

export const eventPackages = {
  get: (eventId: number) => client.get<EventPackageInfo>(`/events/${eventId}/package`),
  buy: (eventId: number, tier: PackageTier) => client.post<{ url: string }>(`/events/${eventId}/package`, { tier: PACKAGE_TIER[tier] }),
  floorPlan: (eventId: number, url: string) => client.put(`/events/${eventId}/package/floorplan`, { url }),
  manage: (eventId: number) => client.get<ManagedExhibitor[]>(`/events/${eventId}/exhibitors/manage`),
  add: (eventId: number, body: { name: string; boothCode: string; description?: string }) => client.post<ManagedExhibitor>(`/events/${eventId}/exhibitors`, body),
  remove: (eventId: number, id: number) => client.delete(`/events/${eventId}/exhibitors/${id}`),
  list: (eventId: number, gameId?: number | null) =>
    client.get<{ active: boolean; tier?: PackageTier; floorPlanImageUrl?: string; exhibitors?: PublicExhibitor[] }>(`/events/${eventId}/exhibitors`, { params: { gameId: gameId ?? undefined } }),
  invite: (token: string) => client.get<{ eventId: number; eventTitle: string; startDate: string; city: string; name: string; boothCode: string; description?: string; accepted: boolean; mine: boolean; stores: { id: number; name: string }[] }>(`/exhibitor-invites/${token}`),
  accept: (token: string, storeId?: number) => client.post<{ message: string; eventId: number }>(`/exhibitor-invites/${token}/accept`, { storeId }),
};

export type SafetyFlagItem = {
  id: number; kind: 'Grooming' | 'Illegal' | 'ContactToMinor' | 'ManyMinors' | 'PaymentWithMinor' | 'UserReport';
  blocked: boolean; involvesMinor: boolean; excerpt?: string; createdAt: string; status: string; reviewNote?: string;
  sender: { id: number; username: string; isActive: boolean; chatSuspendedUntil?: string; flags30Days: number };
  recipient?: { id: number; username?: string } | null; conversationId?: number;
};
export const safetyModeration = {
  list: (status: 'open' | 'all' = 'open') => client.get<SafetyFlagItem[]>('/moderation/safety-flags', { params: { status } }),
  resolve: (id: number, body: { action: 'dismiss' | 'confirm' | 'lift'; deactivateAccount?: boolean; note?: string }) =>
    client.post<{ message: string }>(`/moderation/safety-flags/${id}/resolve`, body),
};

export type ProfileTypeName = 'Collector' | 'Seller' | 'Store' | 'Organizer';
export const PROFILE_TYPE: Record<ProfileTypeName, number> = { Collector: 0, Seller: 1, Store: 2, Organizer: 3 };
export type AdminUserRow = {
  id: number; username: string; email: string; city?: string; profileType: ProfileTypeName; createdAt: string;
  isActive: boolean; chatSuspended: boolean; storeName?: string;
};
export type AdminUserDetail = {
  id: number; username: string; email: string; city?: string; createdAt: string; lastLoginAt?: string;
  profileType: ProfileTypeName; ageGroup: 'adult' | 'minor' | 'unknown'; isActive: boolean; chatSuspendedUntil?: string | null;
  safety: { flags30Days: number; openFlags: number };
  activity: { cards: number; tradesCompleted: number; reputation: number };
  stores: { id: number; name: string; city: string; status: string }[];
  audit: { id: number; action: string; detail?: string; note?: string; createdAt: string; admin?: string | null }[];
};
/** Home del collezionista: primi passi e consiglio del momento */
export const gettingStarted = {
  get: () => client.get<import('../types').GettingStarted>('/me/getting-started'),
};

export const adminFeatures = {
  /** Uso delle funzioni negli ultimi giorni (solo amministrazione) */
  get: (days = 30) => client.get<{ days: number; features: import('../types').FeatureUsageRow[] }>('/admin/features', { params: { days } }),
};

export const adminUsers = {
  list: (params: { q?: string; profileType?: ProfileTypeName; status?: string; page?: number }) =>
    client.get<{ total: number; page: number; pageSize: number; items: AdminUserRow[] }>('/admin/users', {
      params: { ...params, profileType: params.profileType != null ? PROFILE_TYPE[params.profileType] : undefined },
    }),
  get: (id: number) => client.get<AdminUserDetail>(`/admin/users/${id}`),
  setProfileType: (id: number, profileType: ProfileTypeName, note?: string) =>
    client.put<{ message: string }>(`/admin/users/${id}/profile-type`, { profileType: PROFILE_TYPE[profileType], note }),
  liftChat: (id: number, note?: string) => client.post<{ message: string }>(`/admin/users/${id}/chat/lift`, { note }),
  setActive: (id: number, active: boolean, note?: string) => client.post<{ message: string }>(`/admin/users/${id}/active`, { active, note }),
};
