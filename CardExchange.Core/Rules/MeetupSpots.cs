namespace CardExchange.Core.Rules
{
    /// <summary>
    /// Negozi da proporre come punto di scambio, con le distanze misurate dal punto medio tra i due utenti
    /// (così nessuno dei due deve fare tutta la strada). Il primo è quello preselezionato:
    /// il negozio di casa di uno dei due se è entro 3 km (se sono due diversi, quello con più carte disponibili),
    /// altrimenti il partner più vicino (senza partner, il negozio più vicino).
    /// </summary>
    public static class MeetupSpots
    {
        public const double MaxDistanceKm = 30;
        public const int MaxSuggestions = 5;
        /// <summary>Entro questa distanza dal punto medio il negozio di casa di uno dei due vince sul partner più vicino.</summary>
        public const double HomeStoreMaxKm = 3;

        public record Candidate(int StoreId, double Latitude, double Longitude, bool IsPartner, bool IsHome = false, bool HasTradeCard = false, int CardCount = 0);
        public record Ranked(int StoreId, bool IsPartner, double FromMidpointKm, bool IsHome = false, bool HasTradeCard = false, int CardCount = 0);

        /// <summary>
        /// Bancarella o stand con "Sono qui" attivo: si può proporre come punto d'incontro se l'avviso è in corso
        /// e dura ancora almeno quanto serve per fissare l'appuntamento.
        /// </summary>
        public static bool StallAvailable(DateTime startsAt, DateTime endsAt, DateTime? endedAt, DateTime nowUtc, TimeSpan minLead) =>
            endedAt == null && startsAt <= nowUtc && endsAt >= nowUtc + minLead;

        /// <summary>L'orario scelto deve cadere mentre la bancarella è lì.</summary>
        public static bool WithinStall(DateTime scheduledUtc, DateTime startsAt, DateTime endsAt) =>
            scheduledUtc >= startsAt && scheduledUtc <= endsAt;

        public static (double Lat, double Lon) Midpoint(double lat1, double lon1, double lat2, double lon2) =>
            ((lat1 + lat2) / 2, (lon1 + lon2) / 2);

        /// <summary>
        /// Il primo è il negozio consigliato (vedi <see cref="Pick"/>); poi gli altri partner, il negozio di casa,
        /// il negozio dove c'è la carta da comprare per pareggiare lo scambio, infine per distanza dal punto medio.
        /// Il negozio con la carta resta sempre in elenco (se è entro la distanza utile), anche oltre i primi cinque.
        /// </summary>
        public static IReadOnlyList<Ranked> Rank(IEnumerable<Candidate> stores, double midLat, double midLon)
        {
            var inRange = stores
                .Select(s => new Ranked(s.StoreId, s.IsPartner, Geo.DistanceKm(midLat, midLon, s.Latitude, s.Longitude), s.IsHome, s.HasTradeCard, s.CardCount))
                .Where(r => r.FromMidpointKm <= MaxDistanceKm)
                .ToList();
            var first = Pick(inRange);
            var ordered = inRange
                .Where(r => r != first)
                .OrderByDescending(r => r.IsPartner)
                .ThenByDescending(r => r.IsHome)
                .ThenByDescending(r => r.HasTradeCard)
                .ThenBy(r => r.FromMidpointKm)
                .ToList();
            if (first != null) ordered.Insert(0, first);
            var top = ordered.Take(MaxSuggestions).ToList();
            top.AddRange(ordered.Skip(MaxSuggestions).Where(r => r.HasTradeCard));
            return top;
        }

        /// <summary>
        /// Negozio consigliato: il negozio di casa di uno dei due entro 3 km dal punto medio; se entrambi ne hanno uno
        /// diverso entro 3 km, quello con più carte disponibili (a parità, il più vicino). Altrimenti il partner più vicino,
        /// e senza partner il negozio più vicino.
        /// </summary>
        public static Ranked? Pick(IReadOnlyList<Ranked> inRange)
        {
            var home = inRange.Where(r => r.IsHome && r.FromMidpointKm <= HomeStoreMaxKm)
                .OrderByDescending(r => r.CardCount).ThenBy(r => r.FromMidpointKm)
                .FirstOrDefault();
            return home
                   ?? inRange.Where(r => r.IsPartner).OrderBy(r => r.FromMidpointKm).FirstOrDefault()
                   ?? inRange.OrderBy(r => r.FromMidpointKm).FirstOrDefault();
        }
    }
}
