import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  ArrowLeftRight, Loader2, Check, X, Clock, MessageSquare,
  ChevronRight, RotateCcw, ExternalLink,
} from 'lucide-react';
import { cards, tradeOffers, users } from '../api';
import { useAuth } from '../context/AuthContext';
import { useTrades } from '../hooks/useTrades';
import type { TradeOffer, TradeOfferStatus, User } from '../types';
import Button from '../components/ui/Button';
import EmptyState from '../components/ui/EmptyState';
import EmptyStateLink from '../components/ui/EmptyStateLink';
import BottomSheet from '../components/ui/BottomSheet';
import ReviewFormSheet from '../components/users/ReviewFormSheet';
import UserSafetyMenu from '../components/users/UserSafetyMenu';
import { TradeStoreCards } from '../components/trades/StoreFillers';
import MeetupPanel from '../components/trades/MeetupPanel';
import MeetupForm, { type MeetupProposal } from '../components/trades/MeetupForm';
import OfflineDealNotice from '../components/trades/OfflineDealNotice';
import { useFormat } from '../i18n/format';
import { apiErrorMessage } from '../utils/apiError';

const STATUS_CONFIG: Record<TradeOfferStatus, { labelKey: string; color: string; icon: typeof Check }> = {
  Pending: { labelKey: 'status.Pending', color: 'bg-amber-50 text-amber-600', icon: Clock },
  Accepted: { labelKey: 'status.Accepted', color: 'bg-green-50 text-green-600', icon: Check },
  Rejected: { labelKey: 'status.Rejected', color: 'bg-red-50 text-red-600', icon: X },
  Cancelled: { labelKey: 'status.Cancelled', color: 'bg-gray-100 text-gray-500', icon: X },
  Completed: { labelKey: 'status.Completed', color: 'bg-blue-50 text-blue-600', icon: Check },
  CounterOffer: { labelKey: 'status.CounterOffer', color: 'bg-purple-50 text-purple-600', icon: RotateCcw },
  Expired: { labelKey: 'status.Expired', color: 'bg-gray-100 text-gray-500', icon: Clock },
  NotCompleted: { labelKey: 'status.NotCompleted', color: 'bg-red-50 text-red-600', icon: X },
};

type TabFilter = 'all' | 'received' | 'sent';

export default function TradesPage() {
  const { t } = useTranslation('trades');
  const { date } = useFormat();
  const { user } = useAuth();
  const navigate = useNavigate();
  const { offers, isLoading, refresh: refreshTrades } = useTrades(!!user);
  const [tab, setTab] = useState<TabFilter>('all');
  const [selectedOffer, setSelectedOffer] = useState<TradeOffer | null>(null);
  const [actionLoading, setActionLoading] = useState<number | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  // Accettazione: prima si sceglie dove e quando incontrarsi, poi si accetta (insieme)
  const [accepting, setAccepting] = useState<TradeOffer | null>(null);
  const [acceptError, setAcceptError] = useState<string | null>(null);
  const [acceptBusy, setAcceptBusy] = useState(false);

  const checkOfferCardsAvailability = async (offer: TradeOffer) => {
    const cardIds = new Set<number>([
      ...offer.requestedCards.map((c) => c.cardId),
      ...offer.offeredCards.map((c) => c.cardId),
    ]);

    await Promise.all(Array.from(cardIds).map(async (cardId) => {
      const { data } = await cards.getById(cardId);
      if (!data || data.quantity < 1 || data.isAvailableForTrade === false) {
        throw new Error(t('list.cardsUnavailable'));
      }
    }));
  };

  const filteredOffers = offers.filter((o) => {
    if (tab === 'received') return o.receiverId === user?.id;
    if (tab === 'sent') return o.senderId === user?.id;
    return true;
  });

  const handleAction = async (offerId: number, action: 'accept' | 'reject' | 'cancel' | 'complete') => {
    setActionError(null);
    setActionLoading(offerId);
    try {
      if (action === 'accept') {
        const target = offers.find((o) => o.id === offerId);
        if (target) {
          await checkOfferCardsAvailability(target);
          // Si apre la scelta di luogo e data: l'accettazione parte da lì
          setAcceptError(null);
          setSelectedOffer(null);
          setAccepting(target);
        }
        return;
      }
      if (action === 'reject') await tradeOffers.reject(offerId);
      else if (action === 'cancel') await tradeOffers.cancel(offerId);
      else if (action === 'complete') await tradeOffers.complete(offerId);
      setSelectedOffer(null);
      refreshTrades();
    } catch (err: any) {
      setActionError(err?.response?.data?.message || err?.message || t('list.actionError'));
      console.error('Errore azione:', err);
    } finally {
      setActionLoading(null);
    }
  };

  return (
    <div>
      <h1 className="text-xl font-bold text-text mb-1">{t('list.title')}</h1>
      <p className="text-sm text-text-secondary mb-4">{t('list.subtitle')}</p>

      {/* Filter tabs */}
      <div className="flex gap-2 mb-4">
        {([
          { key: 'all' as const, label: t('list.tabs.all') },
          { key: 'received' as const, label: t('list.tabs.received') },
          { key: 'sent' as const, label: t('list.tabs.sent') },
        ]).map(({ key, label }) => (
          <button
            key={key}
            onClick={() => setTab(key)}
            className={`flex-1 py-2.5 rounded-xl text-sm font-semibold transition-colors ${
              tab === key
                ? 'bg-primary text-on-primary shadow-sm'
                : 'bg-surface-card text-text-secondary border border-border'
            }`}
          >
            {label}
          </button>
        ))}
      </div>

      {/* List */}
      {isLoading ? (
        <div className="flex justify-center py-12">
          <Loader2 size={28} className="animate-spin text-primary" />
        </div>
      ) : filteredOffers.length === 0 ? (
        <EmptyState
          icon={ArrowLeftRight}
          title={t('list.empty.title')}
          description={tab === 'received'
            ? t('list.empty.received')
            : tab === 'sent'
            ? t('list.empty.sent')
            : t('list.empty.all')
          }
          action={<EmptyStateLink to="/matchmaking" label={t('list.empty.action')} />}
        />
      ) : (
        <div className="space-y-2">
          {actionError && (
            <div className="mb-2 p-3 bg-red-50 border border-red-200 rounded-xl text-sm text-red-700">
              {actionError}
            </div>
          )}
          {filteredOffers.map((offer) => {
            const isSender = offer.senderId === user?.id;
            const otherUser = isSender ? offer.receiverUsername : offer.senderUsername;
            const statusCfg = STATUS_CONFIG[offer.status] || STATUS_CONFIG.Pending;
            const StatusIcon = statusCfg.icon;

            return (
              <button
                key={offer.id}
                onClick={() => setSelectedOffer(offer)}
                className="w-full bg-surface-card rounded-2xl p-4 shadow-sm border border-border/50 text-left hover:border-primary/30 transition-colors"
              >
                <div className="flex items-start gap-3">
                  <div className="w-10 h-10 rounded-full bg-primary/10 flex items-center justify-center shrink-0">
                    <ArrowLeftRight size={18} className="text-primary" />
                  </div>
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center gap-2 mb-1">
                      <span className="text-sm font-semibold truncate">
                        {isSender ? t('list.to', { username: otherUser }) : t('list.from', { username: otherUser })}
                      </span>
                      <span className={`px-2 py-0.5 rounded-full text-[10px] font-semibold ${statusCfg.color}`}>
                        <StatusIcon size={10} className="inline mr-0.5" />
                        {t(statusCfg.labelKey)}
                      </span>
                    </div>
                    <div className="flex gap-4 text-xs text-text-muted">
                      <span>{t('list.requestedCount', { count: offer.requestedCards.length })}</span>
                      <span>{t('list.offeredCount', { count: offer.offeredCards.length })}</span>
                    </div>
                    {offer.message && (
                      <p className="text-xs text-text-secondary mt-1 truncate flex items-center gap-1">
                        <MessageSquare size={10} /> {offer.message}
                      </p>
                    )}
                    <p className="text-[10px] text-text-muted mt-1">
                      {date(offer.createdAt, {
                        day: 'numeric', month: 'short', year: 'numeric',
                      })}
                    </p>
                  </div>
                  <ChevronRight size={16} className="text-text-muted shrink-0 mt-2" />
                </div>
              </button>
            );
          })}
        </div>
      )}

      {/* Accetta: dove e quando vi incontrate (luogo consigliato già scelto) */}
      <BottomSheet open={!!accepting} onClose={() => setAccepting(null)} title={t('accept.title')}>
        {accepting && (
          <div className="space-y-3">
            <p className="text-sm text-text-secondary">{t('accept.intro', { username: `@${accepting.senderUsername}` })}</p>
            <MeetupForm
              tradeOfferId={accepting.id}
              otherUsername={accepting.senderUsername}
              busy={acceptBusy}
              submitLabel={t('accept.submit')}
              onCancel={() => setAccepting(null)}
              onSubmit={async (proposal: MeetupProposal) => {
                setAcceptBusy(true);
                setAcceptError(null);
                try {
                  await tradeOffers.accept(accepting.id, proposal);
                  setAccepting(null);
                  refreshTrades();
                } catch (err) {
                  setAcceptError(apiErrorMessage(err, t('list.actionError')));
                } finally {
                  setAcceptBusy(false);
                }
              }}
            />
            {acceptError && <p role="alert" className="text-sm text-danger">{acceptError}</p>}
          </div>
        )}
      </BottomSheet>

      {/* Detail Bottom Sheet */}
      <BottomSheet
        open={!!selectedOffer}
        onClose={() => setSelectedOffer(null)}
        title={t('detail.title', { id: selectedOffer?.id ?? '' })}
      >
        {selectedOffer && (
          <OfferDetail
            offer={selectedOffer}
            userId={user?.id ?? 0}
            onAction={handleAction}
            actionLoading={actionLoading}
            actionError={actionError}
            onClose={() => setSelectedOffer(null)}
            onNavigateToCounter={(offerId) => {
              const otherUserId = selectedOffer.senderId;
              setSelectedOffer(null);
              navigate(`/trades/new/${otherUserId}`, { state: { counterOfferId: offerId } });
            }}
          />
        )}
      </BottomSheet>
    </div>
  );
}

/* ---- Offer Detail Component ---- */
function OfferDetail({
  offer, userId, onAction, actionLoading, actionError, onNavigateToCounter, onClose,
}: {
  offer: TradeOffer;
  userId: number;
  onAction: (id: number, action: 'accept' | 'reject' | 'cancel' | 'complete') => void;
  actionLoading: number | null;
  actionError: string | null;
  onNavigateToCounter: (offerId: number) => void;
  onClose: () => void;
}) {
  const { t } = useTranslation('trades');
  const { dateTime } = useFormat();
  const navigate = useNavigate();
  const [otherUserPayment, setOtherUserPayment] = useState<Pick<User, 'paypalUsername' | 'satispayUsername' | 'paymentQrCodeUrl'> | null>(null);
  const isSender = offer.senderId === userId;
  const isReceiver = offer.receiverId === userId;
  const isPending = offer.status === 'Pending';
  const isAccepted = offer.status === 'Accepted';
  const isCompleted = offer.status === 'Completed';
  const [showReview, setShowReview] = useState(false);
  const [reviewDone, setReviewDone] = useState(false);
  const alreadyReviewed = reviewDone || (offer.reviewerIds ?? []).includes(userId);
  const otherId = isSender ? offer.receiverId : offer.senderId;
  const otherName = isSender ? offer.receiverUsername : offer.senderUsername;
  const loading = actionLoading === offer.id;

  useEffect(() => {
    const loadOtherUserPayment = async () => {
      try {
        const username = isSender ? offer.receiverUsername : offer.senderUsername;
        const { data } = await users.getByUsername(username);
        setOtherUserPayment({
          paypalUsername: data.paypalUsername,
          satispayUsername: data.satispayUsername,
          paymentQrCodeUrl: data.paymentQrCodeUrl,
        });
      } catch {
        setOtherUserPayment(null);
      }
    };
    loadOtherUserPayment();
  }, [isSender, offer.receiverUsername, offer.senderUsername]);

  const openPaypal = () => {
    const username = otherUserPayment?.paypalUsername?.trim();
    if (!username) return;
    window.open(`https://www.paypal.me/${encodeURIComponent(username)}`, '_blank', 'noopener,noreferrer');
  };

  const openQr = () => {
    if (!otherUserPayment?.paymentQrCodeUrl) return;
    window.open(otherUserPayment.paymentQrCodeUrl, '_blank', 'noopener,noreferrer');
  };

  return (
    <div className="space-y-4">
      {/* Status */}
      <div className="flex items-center justify-between">
        <div>
          <p className="text-xs text-text-muted">
            {isSender ? t('detail.sentTo') : t('detail.receivedFrom')}{' '}
            <span className="font-semibold text-text">
              @{isSender ? offer.receiverUsername : offer.senderUsername}
            </span>
          </p>
          <p className="text-[10px] text-text-muted mt-0.5">
            {dateTime(offer.createdAt, {
              day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit',
            })}
          </p>
        </div>
        <span className={`px-2.5 py-1 rounded-full text-xs font-semibold ${STATUS_CONFIG[offer.status]?.color ?? ''}`}>
          {STATUS_CONFIG[offer.status] ? t(STATUS_CONFIG[offer.status].labelKey) : offer.status}
        </span>
      </div>

      {/* Message */}
      {offer.message && (
        <div className="bg-surface-dark rounded-xl p-3">
          <p className="text-xs font-semibold text-text-secondary mb-1">{t('detail.message')}</p>
          <p className="text-sm text-text">{offer.message}</p>
        </div>
      )}

      {/* Requested cards */}
      <div>
        <p className="text-xs font-semibold text-text-secondary mb-1.5 uppercase">
          {t('detail.requestedCards', { n: offer.requestedCards.length })}
        </p>
        <div className="space-y-1">
          {offer.requestedCards.map((item) => (
            <div key={item.id} className="flex items-center gap-2 p-2 bg-red-50/50 rounded-lg border border-red-100">
              <div className="flex-1 min-w-0">
                <p className="text-xs font-semibold truncate">{item.cardName}</p>
                <p className="text-[10px] text-text-muted">{item.cardSetName} · {item.condition}</p>
              </div>
              <span className="text-[10px] text-text-muted shrink-0">×{item.quantity}</span>
            </div>
          ))}
        </div>
      </div>

      {/* Offered cards */}
      {offer.offeredCards.length > 0 && (
        <div>
          <p className="text-xs font-semibold text-text-secondary mb-1.5 uppercase">
            {t('detail.offeredCards', { n: offer.offeredCards.length })}
          </p>
          <div className="space-y-1">
            {offer.offeredCards.map((item) => (
              <div key={item.id} className="flex items-center gap-2 p-2 bg-green-50/50 rounded-lg border border-green-100">
                <div className="flex-1 min-w-0">
                  <p className="text-xs font-semibold truncate">{item.cardName}</p>
                  <p className="text-[10px] text-text-muted">{item.cardSetName} · {item.condition}</p>
                </div>
                <span className="text-[10px] text-text-muted shrink-0">×{item.quantity}</span>
              </div>
            ))}
          </div>
        </div>
      )}

      <TradeStoreCards offerId={offer.id} items={offer.storeCards ?? []} buyerUsername={offer.senderUsername} isBuyer={isSender} isAccepted={isAccepted} />

      {isAccepted && (otherUserPayment?.paypalUsername || otherUserPayment?.satispayUsername || otherUserPayment?.paymentQrCodeUrl) && (
        <div className="bg-surface-dark rounded-xl p-3 space-y-2">
          <p className="text-xs font-semibold text-text-secondary uppercase">{t('detail.payment')}</p>
          {otherUserPayment?.paypalUsername && (
            <button
              onClick={openPaypal}
              className="w-full py-2.5 rounded-xl text-sm font-medium border border-border bg-surface-card hover:bg-surface-dark transition-colors"
            >
              <ExternalLink size={14} className="inline mr-1" />
              {t('detail.payWithPaypal', { username: otherUserPayment.paypalUsername })}
            </button>
          )}
          {otherUserPayment?.satispayUsername && (
            <p className="text-xs text-text-muted">Satispay: {otherUserPayment.satispayUsername}</p>
          )}
          {otherUserPayment?.paymentQrCodeUrl && (
            <button
              onClick={openQr}
              className="w-full py-2.5 rounded-xl text-sm font-medium border border-border bg-surface-card hover:bg-surface-dark transition-colors"
            >
              <ExternalLink size={14} className="inline mr-1" />
              {t('detail.openPaymentQr')}
            </button>
          )}
        </div>
      )}

      {actionError && (
        <div className="p-3 bg-red-50 border border-red-200 rounded-xl text-sm text-red-700">
          {actionError}
        </div>
      )}

      {/* Actions */}
      {isPending && isReceiver && (
        <div className="space-y-2 pt-2">
          <Button onClick={() => onAction(offer.id, 'accept')} className="w-full" isLoading={loading}>
            <Check size={16} /> {t('detail.accept')}
          </Button>
          <div className="flex gap-2">
            <button
              onClick={() => onNavigateToCounter(offer.id)}
              className="flex-1 py-2.5 rounded-xl text-sm font-medium border border-primary text-primary hover:bg-primary/5 transition-colors"
            >
              <RotateCcw size={14} className="inline mr-1" />
              {t('detail.counterOffer')}
            </button>
            <button
              onClick={() => onAction(offer.id, 'reject')}
              disabled={loading}
              className="flex-1 py-2.5 rounded-xl text-sm font-medium border border-red-300 text-red-600 hover:bg-red-50 transition-colors"
            >
              <X size={14} className="inline mr-1" />
              {t('detail.reject')}
            </button>
          </div>
        </div>
      )}

      {isPending && isSender && (
        <Button onClick={() => onAction(offer.id, 'cancel')} variant="outline" className="w-full" isLoading={loading}>
          <X size={16} /> {t('detail.cancelRequest')}
        </Button>
      )}

      {isAccepted && <OfflineDealNotice />}

      {isAccepted && <MeetupPanel tradeOfferId={offer.id} userId={userId} otherUsername={otherName} />}

      {isAccepted && (() => {
        const myConfirmed = isSender ? !!offer.senderConfirmedAt : !!offer.receiverConfirmedAt;
        const otherConfirmed = isSender ? !!offer.receiverConfirmedAt : !!offer.senderConfirmedAt;
        const otherUsername = isSender ? offer.receiverUsername : offer.senderUsername;
        if (myConfirmed) {
          return (
            <div className="p-3 rounded-xl bg-blue-50 border border-blue-100 text-sm text-blue-700 text-center">
              {t('detail.youConfirmed', { username: otherUsername })}
            </div>
          );
        }
        return (
          <div className="space-y-1.5">
            {otherConfirmed && (
              <p className="text-xs text-center text-text-secondary">
                {t('detail.otherConfirmed', { username: otherUsername })}
              </p>
            )}
            <Button onClick={() => onAction(offer.id, 'complete')} className="w-full" isLoading={loading}>
              <Check size={16} /> {t('detail.confirmCompleted')}
            </Button>
            <p className="text-[10px] text-center text-text-muted">
              {t('detail.completionInfo')}
            </p>
          </div>
        );
      })()}

      {isCompleted && (
        alreadyReviewed ? (
          <p className="text-xs text-center text-text-muted">{t('detail.alreadyReviewed')}</p>
        ) : (
          <Button onClick={() => setShowReview(true)} className="w-full">
            {t('detail.leaveReview', { username: otherName })}
          </Button>
        )
      )}

      <ReviewFormSheet
        offerId={offer.id}
        otherUsername={otherName}
        open={showReview}
        onClose={() => setShowReview(false)}
        onSubmitted={() => setReviewDone(true)}
      />

      <div className="flex justify-end">
        <UserSafetyMenu userId={otherId} username={otherName} tradeOfferId={offer.id} />
      </div>

      {/* Chat button — always visible */}
      <button
        onClick={() => {
          const otherId = isSender ? offer.receiverId : offer.senderId;
          onClose();
          navigate(`/chat?userId=${otherId}&tradeOfferId=${offer.id}`);
        }}
        className="w-full py-2.5 rounded-xl text-sm font-medium border border-border text-text-secondary hover:bg-surface-dark transition-colors flex items-center justify-center gap-1.5 mt-2"
      >
        <MessageSquare size={14} />
        {t('detail.chatWith', { username: isSender ? offer.receiverUsername : offer.senderUsername })}
      </button>
    </div>
  );
}
