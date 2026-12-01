namespace CardExchange.Core.Rules
{
    /// <summary>Quando chiedere a chi ha accettato uno scambio se si è concluso.</summary>
    public static class TradeOutcomeRules
    {
        public static readonly TimeSpan AfterAcceptance = TimeSpan.FromHours(48);
        public static readonly TimeSpan AfterMeetup = TimeSpan.FromHours(2);
        public const int MaxDetailsLength = 1000;
        public const int MinOtherDetailsLength = 10;

        /// <summary>
        /// 48 ore dopo l'accettazione; se c'è un appuntamento confermato più avanti, 2 ore dopo l'appuntamento
        /// (prima di vedersi non ha senso chiedere se è andata).
        /// </summary>
        public static DateTime AskFrom(DateTime acceptedAtUtc, DateTime? confirmedMeetupUtc)
        {
            var fromAcceptance = acceptedAtUtc + AfterAcceptance;
            if (confirmedMeetupUtc == null) return fromAcceptance;
            var fromMeetup = confirmedMeetupUtc.Value + AfterMeetup;
            return fromMeetup > fromAcceptance ? fromMeetup : fromAcceptance;
        }

        /// <summary>
        /// Con "Sono arrivato" di entrambi non serve aspettare le 48 ore: ci si è visti davvero,
        /// si chiede 2 ore dopo l'appuntamento (con "Sì" già proposto).
        /// </summary>
        public static DateTime AskFrom(DateTime acceptedAtUtc, DateTime? confirmedMeetupUtc, bool bothArrived) =>
            bothArrived && confirmedMeetupUtc != null ? confirmedMeetupUtc.Value + AfterMeetup : AskFrom(acceptedAtUtc, confirmedMeetupUtc);
    }
}
