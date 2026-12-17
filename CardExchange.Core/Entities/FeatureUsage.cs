namespace CardExchange.Core.Entities
{
    /// <summary>
    /// Uso di una funzione: una riga per persona, funzione e giorno, con il numero di volte. Serve solo a sapere quali funzioni
    /// si usano davvero (pagina di amministrazione, solo numeri aggregati); le righe si cancellano dopo 180 giorni.
    /// </summary>
    public class FeatureUsage
    {
        public long Id { get; set; }
        public DateOnly Day { get; set; }
        public string Feature { get; set; } = string.Empty;
        public int UserId { get; set; }
        public int Count { get; set; }
    }

    /// <summary>Consiglio già mandato come notifica al titolare di un negozio: si ripete al massimo ogni 30 giorni.</summary>
    public class StoreTipSent
    {
        public long Id { get; set; }
        public int StoreId { get; set; }
        public string TipKey { get; set; } = string.Empty;
        public DateTime SentAt { get; set; }
    }
}
