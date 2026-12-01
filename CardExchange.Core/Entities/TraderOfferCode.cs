namespace CardExchange.Core.Entities
{
    /// <summary>
    /// Codice personale dell'offerta "per chi scambia da te": lo riceve chi ha un incontro fissato in un negozio
    /// con un'offerta attiva, e il negozio lo riscatta in cassa solo quando vende. Si paga in negozio:
    /// l'importo, facoltativo, serve solo alle statistiche del negozio.
    /// </summary>
    public class TraderOfferCode : BaseEntity
    {
        public int StoreId { get; set; }
        public int UserId { get; set; }
        public int TradeMeetupId { get; set; }
        /// <summary>6 caratteri, da dire o mostrare in cassa.</summary>
        public string Code { get; set; } = string.Empty;
        /// <summary>Testo dell'offerta quando il codice è stato dato (il negozio può cambiarla dopo).</summary>
        public string OfferText { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public DateTime? RedeemedAt { get; set; }
        /// <summary>Spesa indicata dal negozio al riscatto (riferimento per le statistiche).</summary>
        public decimal? AmountEur { get; set; }

        public virtual Store Store { get; set; } = null!;
        public virtual User User { get; set; } = null!;
        public virtual TradeMeetup TradeMeetup { get; set; } = null!;
    }
}
