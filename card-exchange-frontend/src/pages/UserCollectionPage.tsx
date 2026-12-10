import { useState, useEffect, useCallback } from 'react';
import { useTranslation } from 'react-i18next';
import { useFormat } from '../i18n/format';
import { useParams, useNavigate, useLocation } from 'react-router-dom';
import { ArrowLeft, Search, Library, MapPin, ArrowLeftRight } from 'lucide-react';
import { cards, users, favorites } from '../api';
import { useAuth } from '../context/AuthContext';
import type { Card, User } from '../types';
import CardGridItem from '../components/cards/CardGridItem';
import EditCardSheet from '../components/cards/EditCardSheet';
import ReviewsSheet from '../components/users/ReviewsSheet';
import UserSafetyMenu from '../components/users/UserSafetyMenu';
import StarRating from '../components/users/StarRating';
import EmptyState from '../components/ui/EmptyState';
import Button from '../components/ui/Button';
import PlanBadge from '../components/users/PlanBadge';
import FollowButton from '../components/social/FollowButton';
import { useGoBack } from '../components/ui/BackButton';

export default function UserCollectionPage() {
  const { t } = useTranslation('collection');
  const { euro, number } = useFormat();
  const { userId } = useParams<{ userId: string }>();
  const { user: currentUser } = useAuth();
  const navigate = useNavigate();
  // Indietro: alla pagina di provenienza, o a Esplora se il profilo è stato aperto da un link
  const goBack = useGoBack('/explore');
  const location = useLocation();

  const [owner, setOwner] = useState<User | null>(null);
  const [showReviews, setShowReviews] = useState(false);
  const [userCards, setUserCards] = useState<Card[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [filterText, setFilterText] = useState('');
  const [selectedCards, setSelectedCards] = useState<Card[]>([]);
  const [selectionMode, setSelectionMode] = useState(true);

  // Photo viewer
  const [viewingCard, setViewingCard] = useState<Card | null>(null);

  // Favorites
  const [favoriteIds, setFavoriteIds] = useState<Set<number>>(new Set());

  const preselectCardId = (location.state as any)?.preselectCardId as number | undefined;
  const preselectCardInfoId = (location.state as any)?.preselectCardInfoId as number | undefined;

  const numericId = Number(userId);
  const isOwnCollection = currentUser?.id === numericId;

  useEffect(() => {
    if (isOwnCollection) {
      navigate('/collection', { replace: true });
      return;
    }
  }, [isOwnCollection, navigate]);

  const load = useCallback(async () => {
    if (!userId || isOwnCollection) return;
    setIsLoading(true);
    try {
      const [cardsRes, userRes] = await Promise.all([
        cards.getByUser(numericId),
        users.getProfile(numericId),
      ]);
      const allCards: Card[] = Array.isArray(cardsRes.data)
        ? cardsRes.data
        : (cardsRes.data as any).cards ?? [];
      setUserCards(allCards.filter((c) => c.isAvailableForTrade));
      setOwner(userRes.data);

      // Load favorite IDs
      try {
        const { data: favData } = await favorites.getCardIds();
        const ids = favData?.cardIds ?? (favData as any)?.CardIds ?? [];
        setFavoriteIds(new Set(ids));
      } catch {
        // favorites may not be available
      }
    } catch (err) {
      console.error('Errore caricamento collezione utente:', err);
    } finally {
      setIsLoading(false);
    }
  }, [userId, numericId, isOwnCollection]);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    if (!selectionMode || userCards.length === 0) return;
    if (!preselectCardId && !preselectCardInfoId) return;
    const preselected = userCards.find((c) =>
      (preselectCardId != null && c.id === preselectCardId) ||
      (preselectCardInfoId != null && c.cardInfoId === preselectCardInfoId)
    );
    if (preselected) {
      setSelectedCards((prev) => (prev.some((c) => c.id === preselected.id) ? prev : [preselected]));
    }
  }, [selectionMode, userCards, preselectCardId, preselectCardInfoId]);

  const toggleCardSelection = (card: Card) => {
    setSelectedCards((prev) =>
      prev.find((c) => c.id === card.id)
        ? prev.filter((c) => c.id !== card.id)
        : [...prev, card]
    );
  };

  const handleGoToTradeRequest = () => {
    navigate(`/trades/new/${numericId}`, {
      state: { selectedCards },
    });
  };

  const handleFavoriteToggle = async (card: Card) => {
    const isFav = favoriteIds.has(card.id);
    try {
      if (isFav) {
        await favorites.remove(card.id);
        setFavoriteIds((prev) => { const s = new Set(prev); s.delete(card.id); return s; });
      } else {
        await favorites.add(card.id);
        setFavoriteIds((prev) => new Set(prev).add(card.id));
      }
    } catch (err) {
      console.error('Errore preferiti:', err);
    }
  };

  const handlePhotoClick = (card: Card) => {
    setViewingCard(card);
  };

  const filtered = userCards.filter((c) => {
    if (!filterText) return true;
    return (c.cardName || c.cardInfo?.name || '')
      .toLowerCase()
      .includes(filterText.toLowerCase());
  });

  // Sort: favorites first
  const sortedFiltered = [...filtered].sort((a, b) => {
    const aFav = favoriteIds.has(a.id) ? 0 : 1;
    const bFav = favoriteIds.has(b.id) ? 0 : 1;
    return aFav - bFav;
  });

  const totalValue = userCards.reduce(
    (sum, c) => sum + (c.marketValue ?? c.estimatedValue ?? c.cardInfo?.priceEur ?? 0) * c.quantity, 0
  );

  if (isOwnCollection) return null;

  return (
    <div className="pb-20">
      {/* Header: su telefono nome e dati in alto, azioni sotto; da computer tutto su una riga */}
      <div className="flex flex-col gap-3 mb-4 sm:flex-row sm:items-center">
        <div className="flex items-start gap-3 flex-1 min-w-0">
          <button
            onClick={goBack}
            aria-label={t('common:actions.back')}
            className="w-9 h-9 rounded-full bg-surface-card border border-border flex items-center justify-center hover:bg-surface-raised transition shrink-0 mt-0.5"
          >
            <ArrowLeft size={18} />
          </button>
          <div className="flex-1 min-w-0">
            <h1 className="text-xl font-bold text-text truncate">
              {owner ? t('user.title', { username: owner.username }) : t('user.titleFallback')}
            </h1>
            {owner?.planBadge && <PlanBadge badge={owner.planBadge} />}
            <p className="text-sm text-text-secondary">
              {t('user.available', { count: userCards.length })}
              {totalValue > 0 && <> &middot; {t('header.value', { value: euro(totalValue) })}</>}
            </p>
            {owner && (
              <button type="button" onClick={() => setShowReviews(true)} className="mt-0.5 inline-flex items-center gap-1 text-xs text-text-secondary hover:underline">
                <StarRating value={owner.reputationScore ?? 0} size={12} />
                {(owner.totalReviewsReceived ?? 0) > 0
                  ? t('user.reviews', { rating: number(owner.reputationScore ?? 0, { minimumFractionDigits: 1, maximumFractionDigits: 1 }), count: owner.totalReviewsReceived })
                  : t('user.noReviews')}
              </button>
            )}
          </div>
        </div>
        {(owner && owner.id !== currentUser?.id) || userCards.length > 0 ? (
          <div className="flex items-center gap-2 pl-12 sm:pl-0 shrink-0">
            {owner && owner.id !== currentUser?.id && (
              <FollowButton target={{ userId: owner.id }} />
            )}
            {userCards.length > 0 && (
              <button
                onClick={() => {  if (selectionMode) setSelectedCards([]); }}
                className={`px-3 py-1.5 rounded-xl text-xs font-semibold transition-colors shrink-0 border ${
                  selectedCards.length !== 0
                    ? 'border-primary/40 bg-primary/10 text-primary'
                    : 'border-border bg-surface-card text-text-secondary hover:bg-surface-raised'
                }`}
              >
                {selectedCards.length!=0 ? t('common:actions.cancel') : t('user.select')}
              </button>
            )}
            {owner && owner.id !== currentUser?.id && (
              <span className="ml-auto sm:ml-0">
                <UserSafetyMenu userId={owner.id} username={owner.username} onBlockedChange={(b) => b && goBack()} />
              </span>
            )}
          </div>
        ) : null}
      </div>

      {/* Owner info */}
      {owner?.location && (
        <div className="flex items-center gap-1.5 text-xs text-text-muted mb-4">
          <MapPin size={12} />
          <span>
            {[owner.location.city, owner.location.province, owner.location.country]
              .filter(Boolean)
              .join(', ')}
          </span>
        </div>
      )}

      {/* Search */}
      {userCards.length > 0 && (
        <div className="relative mb-4">
          <Search size={16} className="absolute left-3 top-1/2 -translate-y-1/2 text-text-muted" />
          <input
            type="text"
            placeholder={t('user.searchPlaceholder')}
            value={filterText}
            onChange={(e) => setFilterText(e.target.value)}
            className="w-full pl-9 pr-4 py-2.5 rounded-xl border border-border bg-surface-card text-sm focus:outline-none focus:ring-2 focus:ring-primary/30"
          />
        </div>
      )}

      {/* Cards grid */}
      {isLoading ? (
        <div className="grid grid-cols-3 sm:grid-cols-4 gap-2">
          {[...Array(9)].map((_, i) => (
            <div key={i} className="aspect-[5/7] bg-surface-card rounded-xl animate-pulse" />
          ))}
        </div>
      ) : sortedFiltered.length === 0 ? (
        <EmptyState
          icon={Library}
          title={userCards.length === 0 ? t('user.noCards') : t('user.noResults')}
          description={
            userCards.length === 0
              ? t('user.noCardsDescription')
              : t('user.noResultsDescription')
          }
        />
      ) : (
        <div className="grid grid-cols-3 sm:grid-cols-4 gap-2">
          {sortedFiltered.map((card) => {
            const isSelected = !!selectedCards.find((c) => c.id === card.id);
            return (
              <CardGridItem
                key={card.id}
                card={card}
                onClick={selectionMode ? () => toggleCardSelection(card) : () => handlePhotoClick(card)}
                selected={selectionMode && isSelected}
                onPhotoClick={handlePhotoClick}
                showFavorite
                isFavorite={favoriteIds.has(card.id)}
                onFavoriteToggle={handleFavoriteToggle}
              />
            );
          })}
        </div>
      )}

      {/* Photo / detail viewer (read-only) */}
      <EditCardSheet
        card={viewingCard}
        onClose={() => setViewingCard(null)}
        onUpdated={() => {}}
        readOnly
      />

      {/* Floating action bar */}
      {selectionMode && selectedCards.length > 0 && (
        <div className="fixed bottom-16 md:bottom-0 left-0 right-0 bg-surface-card border-t border-border p-4 pb-10 md:pb-4 z-40 shadow-lg">
          <div className="flex items-center gap-3 max-w-lg mx-auto">
            <div className="flex-1 min-w-0">
              <p className="text-sm font-semibold">{t('user.selectedCount', { count: selectedCards.length })}</p>
              <p className="text-xs text-text-muted">
                {euro(selectedCards.reduce((s, c) => s + (c.price ?? c.estimatedValue ?? 0), 0))}
              </p>
            </div>
            <Button onClick={handleGoToTradeRequest} size="lg">
              <ArrowLeftRight size={16} />
              {t('user.request')}
            </Button>
          </div>
        </div>
      )}

      {/* Quick trade button when not in selection mode */}
      {!selectionMode && userCards.length > 0 && (
        <div className="fixed bottom-16 md:bottom-0 left-0 right-0 bg-night/90 backdrop-blur border-t border-border p-4 pb-10 md:pb-4 z-40">
          <Button
            onClick={() => setSelectionMode(true)}
            className="w-full max-w-lg mx-auto"
            size="lg"
          >
            <ArrowLeftRight size={16} />
            {t('user.selectForTrade')}
          </Button>
        </div>
      )}
      <ReviewsSheet userId={owner?.id ?? null} open={showReviews} onClose={() => setShowReviews(false)} />
    </div>
  );
}
