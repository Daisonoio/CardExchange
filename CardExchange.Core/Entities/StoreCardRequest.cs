namespace CardExchange.Core.Entities
{
    /// <summary>
    /// "Avvisami quando arriva": un collezionista chiede a un negozio una carta che oggi non ha disponibile.
    /// Quando il negozio la rende disponibile la persona riceve una notifica (una sola) e la richiesta si chiude.
    /// Il negozio vede solo dati aggregati (almeno 3 persone per carta), mai chi ha chiesto.
    /// </summary>
    public class StoreCardRequest : BaseEntity
    {
        public int StoreId { get; set; }
        public int UserId { get; set; }
        public int CardInfoId { get; set; }
        /// <summary>Scadenza: dopo questa data la richiesta non vale più (la persona può rinnovarla).</summary>
        public DateTime ExpiresAt { get; set; }
        /// <summary>Quando la carta è arrivata ed è partita la notifica: la richiesta è soddisfatta.</summary>
        public DateTime? NotifiedAt { get; set; }
        /// <summary>Annullata dalla persona.</summary>
        public DateTime? CancelledAt { get; set; }

        public virtual Store Store { get; set; } = null!;
        public virtual User User { get; set; } = null!;
        public virtual CardInfo CardInfo { get; set; } = null!;
    }
}
