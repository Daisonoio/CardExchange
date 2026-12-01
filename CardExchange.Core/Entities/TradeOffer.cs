using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CardExchange.Core.Entities
{
    public enum TradeOfferStatus
    {
        Pending = 1,
        Accepted = 2,
        Rejected = 3,
        Cancelled = 4,
        Completed = 5,
        CounterOffer = 6,
        /// <summary>Offerta in attesa non accettata entro ExpiresAt (chiusa dal job notturno).</summary>
        Expired = 7,
        /// <summary>Accettata ma non avvenuta: uno dei due ha detto che lo scambio non c'è stato (con il motivo).</summary>
        NotCompleted = 8
    }

    public class TradeOffer : BaseEntity
    {
        [Required]
        public int SenderId { get; set; }

        [Required]
        public int ReceiverId { get; set; }

        [Required]
        public TradeOfferStatus Status { get; set; } = TradeOfferStatus.Pending;

        [MaxLength(1000)]
        public string? Message { get; set; }

        public DateTime? ResponseDate { get; set; }
        public DateTime? CompletedDate { get; set; }
        public DateTime? ExpiresAt { get; set; }

        // Conferma a due parti: lo scambio si completa solo quando entrambi confermano
        public DateTime? SenderConfirmedAt { get; set; }
        public DateTime? ReceiverConfirmedAt { get; set; }

        // Counter-offer tracking
        public int? ParentOfferId { get; set; }

        // Relazioni
        [ForeignKey("SenderId")]
        public virtual User Sender { get; set; } = null!;

        [ForeignKey("ReceiverId")]
        public virtual User Receiver { get; set; } = null!;

        [ForeignKey("ParentOfferId")]
        public virtual TradeOffer? ParentOffer { get; set; }

        public virtual ICollection<TradeOfferItem> Items { get; set; } = new List<TradeOfferItem>();
        /// <summary>Carte di un negozio che chi propone compra in negozio per pareggiare lo scambio.</summary>
        public virtual ICollection<TradeOfferStoreItem> StoreItems { get; set; } = new List<TradeOfferStoreItem>();
        public virtual ICollection<TradeReview> Reviews { get; set; } = new List<TradeReview>();
        public virtual ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();
    }
}
