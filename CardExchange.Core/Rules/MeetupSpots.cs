namespace CardExchange.Core.Rules
{
    /// <summary>
    /// Negozi da proporre come punto di scambio: i partner (piano Negozio attivo) per primi; dentro ciascun gruppo
    /// prima il negozio di casa di uno dei due utenti, poi per distanza dal punto medio tra i due,
    /// così nessuno dei due deve fare tutta la strada.
    /// </summary>
    public static class MeetupSpots
    {
        public const double MaxDistanceKm = 30;
        public const int MaxSuggestions = 5;

        public record Candidate(int StoreId, double Latitude, double Longitude, bool IsPartner, bool IsHome = false);
        public record Ranked(int StoreId, bool IsPartner, double FromMidpointKm, bool IsHome = false);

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

        public static IReadOnlyList<Ranked> Rank(IEnumerable<Candidate> stores, double midLat, double midLon) =>
            stores
                .Select(s => new Ranked(s.StoreId, s.IsPartner, Geo.DistanceKm(midLat, midLon, s.Latitude, s.Longitude), s.IsHome))
                .Where(r => r.FromMidpointKm <= MaxDistanceKm)
                .OrderByDescending(r => r.IsPartner)
                .ThenByDescending(r => r.IsHome)
                .ThenBy(r => r.FromMidpointKm)
                .Take(MaxSuggestions)
                .ToList();
    }
}
