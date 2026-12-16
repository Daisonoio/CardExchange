namespace CardExchange.Core.Entities
{
    /// <summary>Tavolo da gioco di un negozio, prenotabile dai collezionisti.</summary>
    public class PlayTable : BaseEntity
    {
        public int StoreId { get; set; }
        /// <summary>Nome mostrato (es. "Tavolo 1").</summary>
        public string Name { get; set; } = string.Empty;
        public int Seats { get; set; }
        public int SortOrder { get; set; }
        /// <summary>Tavolo tolto dal negozio: resta per lo storico, non si prenota più.</summary>
        public bool IsActive { get; set; } = true;

        public virtual Store Store { get; set; } = null!;
    }

    public enum TableBookingStatus
    {
        Active = 1,
        /// <summary>Annullata da chi l'aveva fatta.</summary>
        Cancelled = 2,
        /// <summary>Annullata dal negozio.</summary>
        CancelledByStore = 3
    }

    /// <summary>
    /// Prenotazione di un tavolo per una fascia oraria. Chi prenota (host) indica quante persone porta;
    /// se il tavolo è aperto, altri collezionisti possono chiedere di unirsi ai posti liberi.
    /// </summary>
    public class TableBooking : BaseEntity
    {
        public int StoreId { get; set; }
        public int TableId { get; set; }
        public int HostId { get; set; }
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }
        public int? GameId { get; set; }
        /// <summary>Formato o tipo di partita (es. "Commander"). Testo breve, senza contatti.</summary>
        public string? Format { get; set; }
        /// <summary>Persone che porta chi prenota, lui compreso.</summary>
        public int PartySize { get; set; } = 1;
        /// <summary>Altri collezionisti possono chiedere di unirsi ai posti liberi.</summary>
        public bool OpenToOthers { get; set; } = true;
        public TableBookingStatus Status { get; set; } = TableBookingStatus.Active;
        public DateTime? CancelledAt { get; set; }

        public virtual Store Store { get; set; } = null!;
        public virtual PlayTable Table { get; set; } = null!;
        public virtual User Host { get; set; } = null!;
        public virtual Game? Game { get; set; }
        public virtual ICollection<TableBookingSeat> Seats { get; set; } = new List<TableBookingSeat>();
    }

    public enum TableSeatStatus
    {
        /// <summary>In attesa della risposta di chi ha prenotato (accettata in automatico dopo un'ora).</summary>
        Pending = 1,
        Accepted = 2,
        Rejected = 3,
        /// <summary>La persona ha lasciato il tavolo.</summary>
        Left = 4
    }

    /// <summary>Richiesta di unirsi a un tavolo prenotato da un altro collezionista.</summary>
    public class TableBookingSeat : BaseEntity
    {
        public int BookingId { get; set; }
        public int UserId { get; set; }
        public TableSeatStatus Status { get; set; } = TableSeatStatus.Pending;
        public DateTime? DecidedAt { get; set; }
        /// <summary>Accettata in automatico perché chi ha prenotato non ha risposto in tempo.</summary>
        public bool AutoAccepted { get; set; }

        public virtual TableBooking Booking { get; set; } = null!;
        public virtual User User { get; set; } = null!;
    }
}
