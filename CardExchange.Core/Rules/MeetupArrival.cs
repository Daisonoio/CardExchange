namespace CardExchange.Core.Rules
{
    /// <summary>
    /// "Sono arrivato": ognuno dei due conferma dal telefono di essere sul luogo dell'incontro, all'ora dell'incontro.
    /// Il server controlla la posizione e salva solo l'esito (arrivato sì/no e quando), mai le coordinate.
    /// Il negozio non deve fare nulla: conta come presenza verificata nelle sue statistiche.
    /// </summary>
    public static class MeetupArrival
    {
        /// <summary>Distanza massima dal luogo dell'incontro (il GPS in città sbaglia anche di 50–100 m).</summary>
        public const double RadiusMeters = 250;
        public static readonly TimeSpan OpensBefore = TimeSpan.FromHours(1);
        public static readonly TimeSpan ClosesAfter = TimeSpan.FromHours(3);
        /// <summary>Precisione oltre la quale la posizione non basta a dire che si è lì.</summary>
        public const double MaxAccuracyMeters = 500;

        public static bool IsOpen(DateTime scheduledAtUtc, DateTime nowUtc) =>
            nowUtc >= scheduledAtUtc - OpensBefore && nowUtc <= scheduledAtUtc + ClosesAfter;

        public static double DistanceMeters(decimal placeLat, decimal placeLon, double lat, double lon) =>
            Geo.DistanceKm((double)placeLat, (double)placeLon, lat, lon) * 1000;

        /// <summary>Vicino abbastanza: entro il raggio, allargato dall'incertezza dichiarata dal telefono (fino a 100 m).</summary>
        public static bool IsNear(decimal placeLat, decimal placeLon, double lat, double lon, double? accuracyMeters) =>
            DistanceMeters(placeLat, placeLon, lat, lon) <= RadiusMeters + Math.Clamp(accuracyMeters ?? 0, 0, 100);
    }
}
