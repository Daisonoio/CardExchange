namespace CardExchange.Core.Entities
{
    /// <summary>
    /// Un recupero notturno del catalogo completo di un gioco (carte e prezzi) dalla sua fonte esterna.
    /// L'ultimo riuscito dice fino a quando i prezzi sono aggiornati: lo mostra l'avviso sui prezzi.
    /// </summary>
    public class CatalogSyncRun
    {
        public int Id { get; set; }
        /// <summary>Chiave del gioco: magic, pokemon, yugioh, onepiece, lorcana.</summary>
        public string GameKey { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
        public bool Succeeded { get; set; }
        /// <summary>Carte lette dalla fonte.</summary>
        public int Cards { get; set; }
        public int Created { get; set; }
        /// <summary>Carte con un prezzo diverso da quello della notte prima.</summary>
        public int PricesChanged { get; set; }
        public string? Error { get; set; }
    }
}
