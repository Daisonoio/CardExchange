namespace CardExchange.Core.Rules
{
    /// <summary>
    /// "Completa lo scambio": quando chi propone offre meno di quanto chiede, si cercano nei negozi vicini
    /// le carte che l'altro ha in wishlist e che colmano la differenza. Chi propone le compra in negozio.
    /// </summary>
    public static class StoreFillRules
    {
        /// <summary>Negozi entro questa distanza dal punto medio tra i due, e da ciascuno dei due.</summary>
        public const double MaxDistanceKm = 30;
        public const int MaxSuggestions = 3;
        /// <summary>Carte di negozio aggiungibili a una proposta.</summary>
        public const int MaxStoreItemsPerOffer = 3;

        public record Candidate(int StoreId, int CardId, decimal ValueEur, double DistanceKm, bool IsHomeStore, int WishlistPriority);

        /// <summary>
        /// Prima il negozio di casa di chi propone; poi la carta che più si avvicina alla differenza;
        /// poi la priorità in wishlist (1 = alta) e la distanza. Fuori le carte che costano più del doppio della differenza.
        /// </summary>
        public static IReadOnlyList<Candidate> Rank(IEnumerable<Candidate> candidates, decimal gapEur) =>
            gapEur <= 0 ? Array.Empty<Candidate>() : candidates
                .Where(c => c.ValueEur > 0 && c.ValueEur <= gapEur * 2 && c.DistanceKm <= MaxDistanceKm)
                .GroupBy(c => c.CardId).Select(g => g.First())
                .OrderByDescending(c => c.IsHomeStore)
                .ThenBy(c => Math.Abs(c.ValueEur - gapEur))
                .ThenBy(c => c.WishlistPriority)
                .ThenBy(c => c.DistanceKm)
                .Take(MaxSuggestions)
                .ToList();
    }
}
