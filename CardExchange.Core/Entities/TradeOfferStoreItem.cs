namespace CardExchange.Core.Entities
{
    /// <summary>
    /// Carta di un negozio aggiunta da chi propone per pareggiare lo scambio: la compra (e la paga) in negozio
    /// prima dell'incontro e la consegna all'altro. L'app non vende nulla: indica solo dove trovarla.
    /// </summary>
    public class TradeOfferStoreItem : BaseEntity
    {
        public int TradeOfferId { get; set; }
        public int StoreId { get; set; }
        /// <summary>Copia del negozio (carta del titolare).</summary>
        public int CardId { get; set; }
        public int Quantity { get; set; } = 1;
        /// <summary>Prezzo indicato dal negozio quando è stata proposta (riferimento, si paga in negozio).</summary>
        public decimal? PriceEur { get; set; }
        /// <summary>Prenotazione "Prenota e ritira" fatta da chi propone, dopo che lo scambio è stato accettato.</summary>
        public int? ReservationId { get; set; }

        public virtual TradeOffer TradeOffer { get; set; } = null!;
        public virtual Store Store { get; set; } = null!;
        public virtual Card Card { get; set; } = null!;
        public virtual Reservation? Reservation { get; set; }
    }
}
