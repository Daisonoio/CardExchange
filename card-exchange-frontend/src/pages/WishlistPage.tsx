import { useState, useEffect, useCallback } from 'react';
import { useTranslation } from 'react-i18next';
import { useFormat } from '../i18n/format';
import { Plus, Heart, ChevronDown, Loader2 } from 'lucide-react';
import { wishlist, scryfall } from '../api';
import { useAuth } from '../context/AuthContext';
import { useGame } from '../context/GameContext';
import type { WishlistItem, ScryfallCard, GameCard, CardCondition, CardFinish } from '../types';
import { CONDITION_LABELS } from '../types';
import GameCardSearch, { importPickedCard, isMagicCard } from '../components/cards/GameCardSearch';
import WishlistGridItem from '../components/cards/WishlistGridItem';
import EditWishlistSheet from '../components/cards/EditWishlistSheet';
import LanguageFinishPicker from '../components/cards/LanguageFinishPicker';
import Button from '../components/ui/Button';
import EmptyState from '../components/ui/EmptyState';
import BottomSheet from '../components/ui/BottomSheet';

const PRIORITY_COLORS = {
  1: 'bg-red-50 text-red-600',
  2: 'bg-amber-50 text-amber-600',
  3: 'bg-blue-50 text-blue-600',
} as const;

export default function WishlistPage() {
  const { t } = useTranslation('wishlist');
  const { euro } = useFormat();
  const { user } = useAuth();
  const { selectedGameId, selectedGame } = useGame();
  const [items, setItems] = useState<WishlistItem[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [showAddModal, setShowAddModal] = useState(false);
  const [editItem, setEditItem] = useState<WishlistItem | null>(null);
  const [selectedCard, setSelectedCard] = useState<GameCard | null>(null);
  const [printings, setPrintings] = useState<ScryfallCard[]>([]);
  const [loadingPrintings, setLoadingPrintings] = useState(false);
  const [showPrintings, setShowPrintings] = useState(false);
  const [addForm, setAddForm] = useState({
    priority: 2 as 1 | 2 | 3,
    preferredCondition: undefined as CardCondition | undefined,
    preferredLanguage: '',
    preferredFinish: undefined as CardFinish | undefined,
    maxPrice: undefined as number | undefined,
    notes: '',
  });
  const [isSaving, setIsSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);

  const loadItems = useCallback(async () => {
    if (!user) return;
    setIsLoading(true);
    setLoadError(null);
    try {
      const resp = await wishlist.getByUser(user.id, selectedGameId);
      const data = resp.data;
      // Backend wraps in { userId, username, count, items: [...] }
      let list: WishlistItem[];
      if (Array.isArray(data)) {
        list = data;
      } else if (data && typeof data === 'object') {
        const obj = data as Record<string, unknown>;
        list = (obj.items ?? obj.Items ?? obj.wishlistItems ?? obj.WishlistItems ?? []) as WishlistItem[];
      } else {
        list = [];
      }
      if (!Array.isArray(list)) list = [];
      setItems(list);
    } catch (err: any) {
      const status = err?.response?.status;
      const msg = err?.response?.data?.message || err?.message || t('unknownError');
      setLoadError(t('loadError', { status: status || '?', message: msg }));
      console.error('Errore caricamento wishlist:', err?.response?.status, err?.response?.data, err);
    } finally {
      setIsLoading(false);
    }
  }, [user, selectedGameId, t]);

  useEffect(() => { loadItems(); }, [loadItems]);

  // Load all printings when card is selected
  const loadPrintings = useCallback(async (cardName: string) => {
    setLoadingPrintings(true);
    try {
      const { data } = await scryfall.search(`!"${cardName}" unique:prints`);
      const cards = data.data ?? data.cards ?? [];
      setPrintings(Array.isArray(cards) ? cards : []);
    } catch {
      setPrintings([]);
    } finally {
      setLoadingPrintings(false);
    }
  }, []);

  const handleSelectCard = (card: GameCard) => {
    setSelectedCard(card);
    setSaveError(null);
    if (isMagicCard(card, selectedGame?.name)) loadPrintings(card.name);
  };

  const handleSelectPrinting = (card: ScryfallCard) => {
    // Update selectedCard with the chosen printing's details
    setSelectedCard({
      externalId: card.scryfallId || card.id,
      name: card.name,
      setName: card.set_name || card.setName,
      rarity: card.rarity,
      imageSmall: card.image_uris?.small || card.images?.small || card.card_faces?.[0]?.image_uris?.small || '',
      imageLarge: card.image_uris?.normal || card.images?.normal || card.image_uris?.large || card.images?.large || card.card_faces?.[0]?.image_uris?.normal || '',
      priceEur: card.prices?.eur,
      subtitle: card.type_line || card.typeLine,
      game: selectedCard?.game,
    });
    setShowPrintings(false);
  };

  const getCardId = (card: ScryfallCard) => card.scryfallId || card.id;
  const getCardImageSmall = (card: ScryfallCard) =>
    card.image_uris?.small || card.images?.small ||
    card.card_faces?.[0]?.image_uris?.small || '';
  const getSetName = (card: ScryfallCard) => card.set_name || card.setName || '';
  const getSetCode = (card: ScryfallCard) => card.setCode || card.set || '';

  const handleAdd = async () => {
    if (!selectedCard) return;
    setIsSaving(true);
    setSaveError(null);
    try {
      const cardInfoId = await importPickedCard(selectedCard, selectedGame);

      await wishlist.create(user!.id, {
        cardInfoId,
        priority: addForm.priority,
        preferredCondition: addForm.preferredCondition,
        preferredLanguage: addForm.preferredLanguage || undefined,
        preferredFinish: addForm.preferredFinish,
        maxPrice: addForm.maxPrice,
        notes: addForm.notes || undefined,
      });

      setShowAddModal(false);
      setSelectedCard(null);
      setPrintings([]);
      setAddForm({ priority: 2, preferredCondition: undefined, preferredLanguage: '', preferredFinish: undefined, maxPrice: undefined, notes: '' });
      loadItems();
    } catch (err: any) {
      const msg = err?.response?.data?.message;
      setSaveError(msg || t('errors.save'));
      console.error('Errore aggiunta alla wishlist:', err);
    } finally {
      setIsSaving(false);
    }
  };

  const handleDelete = async (item: WishlistItem) => {
    try {
      await wishlist.delete(item.id);
      setItems((prev) => prev.filter((i) => i.id !== item.id));
    } catch (err) {
      console.error('Errore eliminazione:', err);
    }
  };

  const handleItemDeleted = (item: WishlistItem) => {
    setItems((prev) => prev.filter((i) => i.id !== item.id));
  };

  const closeModal = () => {
    setShowAddModal(false);
    setSelectedCard(null);
    setPrintings([]);
    setShowPrintings(false);
    setSaveError(null);
  };

  const getPriority = (p: number | undefined): 1 | 2 | 3 =>
    p === 1 || p === 2 || p === 3 ? p : 2;
  const grouped = {
    1: items.filter((i) => getPriority(i.priority) === 1),
    2: items.filter((i) => getPriority(i.priority) === 2),
    3: items.filter((i) => getPriority(i.priority) === 3),
  };

  return (
    <div>
      <div className="flex items-center justify-between mb-4">
        <div>
          <h1 className="text-xl font-bold text-text">{t('title')}</h1>
          <p className="text-sm text-text-secondary">{t('searchedCount', { count: items.length })}</p>
        </div>
        <Button onClick={() => setShowAddModal(true)} size="sm">
          <Plus size={16} />
          {t('add')}
        </Button>
      </div>

      {loadError && (
        <div className="mb-4 p-3 bg-red-50 border border-red-200 rounded-xl text-sm text-red-700">
          {loadError}
          <button onClick={loadItems} className="ml-2 underline font-medium">{t('common:actions.retry')}</button>
        </div>
      )}

      {isLoading ? (
              <div className="grid grid-cols-3 sm:grid-cols-4 gap-2">

          {[...Array(9)].map((_, i) => (
            <div key={i} className="aspect-[5/7] bg-surface-card rounded-xl animate-pulse" />
          ))}
        </div>
      ) : items.length === 0 && !loadError ? (
        <EmptyState
          icon={Heart}
          title={t('empty.title')}
          description={t('empty.description')}
          action={
            <Button onClick={() => setShowAddModal(true)} size="sm">
              <Plus size={16} /> {t('empty.action')}
            </Button>
          }
        />
      ) : (
        <div className="space-y-6">
          {([1, 2, 3] as const).map((priority) =>
            grouped[priority].length > 0 ? (
              <div key={priority}>
                <div className="flex items-center gap-2 mb-2">
                  <span className={`px-2.5 py-0.5 rounded-full text-xs font-semibold ${PRIORITY_COLORS[priority]}`}>
                    {t(`priority.${priority}`)}
                  </span>
                  <span className="text-xs text-text-muted">{t('groupCount', { count: grouped[priority].length })}</span>
                </div>
                      <div className="grid grid-cols-3 sm:grid-cols-4 gap-2">
                  {grouped[priority].map((item) => (
                    <WishlistGridItem
                      key={item.id}
                      item={item}
                      onClick={setEditItem}
                      onDelete={handleDelete}
                    />
                  ))}
                </div>
              </div>
            ) : null
          )}
        </div>
      )}

      <EditWishlistSheet
        item={editItem}
        onClose={() => setEditItem(null)}
        onUpdated={loadItems}
        onDeleted={handleItemDeleted}
      />

      {/* Add Bottom Sheet */}
      <BottomSheet open={showAddModal} onClose={closeModal} title={t('addSheet.title')}>
        {!selectedCard ? (
          <div>
            <p className="text-sm text-text-secondary mb-3">
              {t('addSheet.prompt')}
            </p>
            <GameCardSearch onSelect={handleSelectCard} placeholder={t('addSheet.searchPlaceholder')} />
          </div>
        ) : (
          <div>
            {/* Card image - hero section */}
            <div className="relative bg-gradient-to-b from-gray-900 to-gray-800 flex justify-center py-5 rounded-xl -mx-1">
              {(selectedCard.imageLarge || selectedCard.imageSmall) ? (
                <img
                  src={selectedCard.imageLarge || selectedCard.imageSmall}
                  alt={selectedCard.name}
                  className="h-64 rounded-xl shadow-2xl object-contain"
                />
              ) : (
                <div className="h-64 w-44 rounded-xl bg-gray-700 flex items-center justify-center">
                  <span className="text-white text-center text-sm font-bold px-3">{selectedCard.name}</span>
                </div>
              )}
            </div>

            {/* Card name + set selector */}
            <div className="pt-4">
              <h3 className="text-base font-bold">{selectedCard.name}</h3>

              {/* Set selector (printings only for Magic) */}
              {isMagicCard(selectedCard, selectedGame?.name) ? (
                <button
                  onClick={() => setShowPrintings(!showPrintings)}
                  className="mt-1.5 flex items-center gap-1.5 text-sm text-primary hover:underline"
                >
                  <span className="uppercase font-semibold text-xs bg-primary/10 px-1.5 py-0.5 rounded">
                    {selectedCard.setName}
                  </span>
                  <ChevronDown size={14} className={`transition-transform ${showPrintings ? 'rotate-180' : ''}`} />
                </button>
              ) : selectedCard.setName ? (
                <p className="mt-1.5 text-sm text-text-secondary">{selectedCard.setName}</p>
              ) : null}

              {/* Price */}
              {selectedCard.priceEur && (
                <p className="text-sm font-bold text-accent mt-1">{euro(Number(selectedCard.priceEur))}</p>
              )}

              {/* Printings dropdown (Magic only) */}
              {isMagicCard(selectedCard, selectedGame?.name) && showPrintings && (
                <div className="mt-2 max-h-48 overflow-y-auto border border-border rounded-xl bg-surface-dark">
                  {loadingPrintings ? (
                    <div className="flex justify-center py-4">
                      <Loader2 size={20} className="animate-spin text-primary" />
                    </div>
                  ) : (
                    <>
                      <div className="px-3 py-2 text-xs text-text-muted border-b border-border/50">
                        {t('addSheet.expansions', { count: printings.length })}
                      </div>
                      {printings.map((p) => {
                        const isSelected = getCardId(p) === (selectedCard?.externalId || '');
                        return (
                          <button
                            key={getCardId(p)}
                            onClick={() => handleSelectPrinting(p)}
                            className={`w-full flex items-center gap-3 px-3 py-2.5 text-left hover:bg-surface-raised transition-colors border-b border-border/30 last:border-0 ${
                              isSelected ? 'bg-primary/5' : ''
                            }`}
                          >
                            {getCardImageSmall(p) && (
                              <img src={getCardImageSmall(p)} alt="" className="w-8 h-11 rounded object-cover shrink-0" />
                            )}
                            <div className="min-w-0 flex-1">
                              <p className="text-xs font-semibold truncate">
                                <span className="uppercase text-text-muted">{getSetCode(p)}</span>
                                {' '}{getSetName(p)}
                              </p>
                              <p className="text-xs text-text-muted">
                                {p.rarity}{p.prices?.eur ? ` · ${euro(Number(p.prices.eur))}` : ''}
                              </p>
                            </div>
                            {isSelected && (
                              <span className="text-xs font-semibold text-primary shrink-0">{t('addSheet.selected')}</span>
                            )}
                          </button>
                        );
                      })}
                    </>
                  )}
                </div>
              )}
            </div>

            {/* Form options */}
            <div className="pt-4 space-y-4">
              {/* Priority */}
              <div>
                <label className="text-xs font-semibold text-text-secondary block mb-1.5">{t('form.priority')}</label>
                <div className="flex gap-2">
                  {([1, 2, 3] as const).map((p) => (
                    <button
                      key={p}
                      onClick={() => setAddForm({ ...addForm, priority: p })}
                      className={`flex-1 px-3 py-2 rounded-xl text-xs font-medium border transition-colors ${
                        addForm.priority === p
                          ? 'border-primary bg-primary/10 text-primary'
                          : 'border-border text-text-secondary hover:bg-surface-dark'
                      }`}
                    >
                      {t(`priority.${p}`)}
                    </button>
                  ))}
                </div>
              </div>

              {/* Preferred condition */}
              <div>
                <label className="text-xs font-semibold text-text-secondary block mb-1.5">{t('addSheet.minCondition')}</label>
                <div className="grid grid-cols-2 gap-1.5">
                  <button
                    onClick={() => setAddForm({ ...addForm, preferredCondition: undefined })}
                    className={`px-3 py-2 rounded-xl text-xs font-medium border transition-colors ${
                      addForm.preferredCondition === undefined
                        ? 'border-primary bg-primary/10 text-primary'
                        : 'border-border text-text-secondary hover:bg-surface-dark'
                    }`}
                  >
                    {t('form.any')}
                  </button>
                  {([1,2,3,4,5,6,7,8] as CardCondition[]).map((c) => (
                    <button
                      key={c}
                      onClick={() => setAddForm({ ...addForm, preferredCondition: c })}
                      className={`px-3 py-2 rounded-xl text-xs font-medium border transition-colors ${
                        addForm.preferredCondition === c
                          ? 'border-primary bg-primary/10 text-primary'
                          : 'border-border text-text-secondary hover:bg-surface-dark'
                      }`}
                    >
                      {CONDITION_LABELS[c]}
                    </button>
                  ))}
                </div>
              </div>

              <LanguageFinishPicker
                anyOption
                language={addForm.preferredLanguage}
                onLanguageChange={(preferredLanguage) => setAddForm({ ...addForm, preferredLanguage })}
                finish={addForm.preferredFinish}
                onFinishChange={(preferredFinish) => setAddForm({ ...addForm, preferredFinish })}
              />

              {/* Max price */}
              <div>
                <label className="text-xs font-semibold text-text-secondary block mb-1.5">{t('form.maxPrice')}</label>
                <input
                  type="number"
                  step="0.01"
                  min="0"
                  value={addForm.maxPrice ?? ''}
                  onChange={(e) => setAddForm({ ...addForm, maxPrice: e.target.value ? Number(e.target.value) : undefined })}
                  placeholder="0.00 EUR"
                  className="w-full px-4 py-2.5 rounded-xl border border-border text-sm focus:outline-none focus:ring-2 focus:ring-primary/30"
                />
              </div>

              {/* Notes */}
              <div>
                <label className="text-xs font-semibold text-text-secondary block mb-1.5">{t('form.notesOptional')}</label>
                <input
                  type="text"
                  value={addForm.notes}
                  onChange={(e) => setAddForm({ ...addForm, notes: e.target.value })}
                  placeholder={t('form.notesPlaceholder')}
                  className="w-full px-4 py-2.5 rounded-xl border border-border text-sm focus:outline-none focus:ring-2 focus:ring-primary/30"
                />
              </div>

              {saveError && (
                <p className="text-xs text-danger bg-red-50 px-3 py-2 rounded-lg">{saveError}</p>
              )}

              <div className="flex gap-2">
                <button
                  onClick={() => { setSelectedCard(null); setPrintings([]); setShowPrintings(false); }}
                  className="px-4 py-2.5 rounded-xl text-sm font-medium text-text-secondary border border-border hover:bg-surface-dark transition-colors"
                >
                  {t('addSheet.changeCard')}
                </button>
                <Button onClick={handleAdd} isLoading={isSaving} className="flex-1" size="lg">
                  {t('addSheet.submit')}
                </Button>
              </div>
            </div>
          </div>
        )}
      </BottomSheet>
    </div>
  );
}
