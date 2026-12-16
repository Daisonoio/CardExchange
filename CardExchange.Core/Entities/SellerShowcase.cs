namespace CardExchange.Core.Entities
{
    /// <summary>
    /// Vetrina pubblica: di chi vende a mercatini e fiere (piano Banco) oppure, con <see cref="StoreId"/>, di un negozio.
    /// Indirizzo pubblico unico /vetrina/{slug} (senza accesso, anche da incorporare nel sito del negozio).
    /// </summary>
    public class SellerShowcase : BaseEntity
    {
        /// <summary>Titolare: il venditore, o il titolare del negozio.</summary>
        public int UserId { get; set; }
        /// <summary>Vetrina di questo negozio (una per negozio); null per la vetrina di un venditore.</summary>
        public int? StoreId { get; set; }
        /// <summary>Indirizzo della vetrina: /vetrina/{slug} (per i venditori anche /v/{slug} nell'app).</summary>
        public string Slug { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Bio { get; set; }
        public string? CoverImageUrl { get; set; }
        /// <summary>Fino a 20 carte in evidenza (id separati da virgola, nell'ordine scelto).</summary>
        public string? FeaturedCardIds { get; set; }

        public virtual User User { get; set; } = null!;
        public virtual Store? Store { get; set; }
    }

    /// <summary>Visualizzazioni della vetrina pubblica e clic su "Prenota", per giorno: solo numeri, nessun cookie né identità.</summary>
    public class ShowcaseDailyStat
    {
        public long Id { get; set; }
        public int ShowcaseId { get; set; }
        public DateOnly Day { get; set; }
        public int Views { get; set; }
        public int ReserveClicks { get; set; }
    }

    /// <summary>Visita alla vetrina: una per persona al giorno, per le statistiche (mai mostrata con l'identità).</summary>
    public class ShowcaseVisit
    {
        public long Id { get; set; }
        public int ShowcaseId { get; set; }
        public int ViewerId { get; set; }
        public DateOnly Day { get; set; }
    }
}
