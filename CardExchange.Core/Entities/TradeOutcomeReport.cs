namespace CardExchange.Core.Entities
{
    /// <summary>Perché uno scambio accettato non si è concluso.</summary>
    public enum TradeFailureReason
    {
        /// <summary>L'altro non si è presentato.</summary>
        OtherNoShow = 1,
        /// <summary>L'altro ha annullato o non ha più risposto.</summary>
        OtherWithdrew = 2,
        /// <summary>Le carte non erano come descritte (condizione, edizione, lingua).</summary>
        CardsNotAsDescribed = 3,
        /// <summary>Non ci siamo accordati di persona (valore, carte).</summary>
        NoAgreement = 4,
        /// <summary>Ho cambiato idea io / non sono potuto andare.</summary>
        IChangedMind = 5,
        /// <summary>Comportamento scorretto o mi sono sentito a disagio.</summary>
        Safety = 6,
        Other = 7
    }

    /// <summary>
    /// Esito dichiarato di uno scambio accettato che non si è concluso: serve alle statistiche e, per i motivi
    /// di sicurezza, ai moderatori. Uno per utente e scambio.
    /// </summary>
    public class TradeOutcomeReport : BaseEntity
    {
        public int TradeOfferId { get; set; }
        public int UserId { get; set; }
        public TradeFailureReason Reason { get; set; }
        public string? Details { get; set; }
        /// <summary>L'altro aveva già confermato lo scambio come avvenuto: versioni in contrasto.</summary>
        public bool OtherHadConfirmed { get; set; }

        public virtual TradeOffer TradeOffer { get; set; } = null!;
        public virtual User User { get; set; } = null!;
    }
}
