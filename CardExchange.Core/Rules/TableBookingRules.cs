using CardExchange.Core.Entities;

namespace CardExchange.Core.Rules
{
    /// <summary>Regole dei tavoli da gioco: orari, posti liberi, accettazione automatica, minorenni.</summary>
    public static class TableBookingRules
    {
        public const int MinSeats = 2;
        public const int MaxSeats = 12;
        public const int MaxTables = 50;
        public static readonly TimeSpan MinDuration = TimeSpan.FromMinutes(30);
        public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(6);
        /// <summary>Quanto in anticipo si può prenotare.</summary>
        public const int MaxDaysAhead = 14;
        /// <summary>Prenotazioni future attive che una persona può avere come organizzatore.</summary>
        public const int MaxActiveBookingsPerHost = 3;
        /// <summary>Le prenotazioni iniziano a ore e quarti (10:00, 10:15…).</summary>
        public const int SlotMinutes = 15;
        /// <summary>Senza risposta di chi ha prenotato, la richiesta di unirsi è accettata dopo questo tempo.</summary>
        public static readonly TimeSpan AutoAcceptAfter = TimeSpan.FromHours(1);
        public const int MaxFormatLength = 60;

        /// <summary>Quando una richiesta in attesa diventa accettata da sola: dopo un'ora, o all'inizio della partita se prima.</summary>
        public static DateTime AutoAcceptAt(DateTime requestedAtUtc, DateTime bookingStartsAtUtc)
        {
            var afterHour = requestedAtUtc + AutoAcceptAfter;
            return afterHour < bookingStartsAtUtc ? afterHour : (requestedAtUtc > bookingStartsAtUtc ? requestedAtUtc : bookingStartsAtUtc);
        }

        /// <summary>Stato effettivo di una richiesta: una "in attesa" scaduta conta già come accettata.</summary>
        public static TableSeatStatus EffectiveStatus(TableSeatStatus stored, DateTime requestedAtUtc, DateTime bookingStartsAtUtc, DateTime nowUtc) =>
            stored == TableSeatStatus.Pending && nowUtc >= AutoAcceptAt(requestedAtUtc, bookingStartsAtUtc) ? TableSeatStatus.Accepted : stored;

        /// <summary>Le richieste in attesa tengono il posto: così l'accettazione automatica non supera mai i posti del tavolo.</summary>
        public static bool HoldsSeat(TableSeatStatus s) => s is TableSeatStatus.Pending or TableSeatStatus.Accepted;

        public static int FreeSeats(int tableSeats, int partySize, int heldSeats) => Math.Max(0, tableSeats - partySize - heldSeats);

        public static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) => aStart < bEnd && bStart < aEnd;

        /// <summary>Controlli su orario e durata di una nuova prenotazione. Null se va bene, altrimenti il messaggio.</summary>
        public static string? ValidateTimes(DateTime startUtc, DateTime endUtc, DateTime nowUtc)
        {
            if (startUtc.Minute % SlotMinutes != 0 || startUtc.Second != 0)
                return $"Scegli un orario a intervalli di {SlotMinutes} minuti.";
            if (startUtc < nowUtc.AddMinutes(-SlotMinutes))
                return "L'orario scelto è già passato.";
            if (startUtc > nowUtc.AddDays(MaxDaysAhead))
                return $"Si può prenotare al massimo {MaxDaysAhead} giorni prima.";
            var length = endUtc - startUtc;
            if (length < MinDuration || length > MaxDuration)
                return $"La prenotazione può durare da {(int)MinDuration.TotalMinutes} minuti a {(int)MaxDuration.TotalHours} ore.";
            return null;
        }

        /// <summary>
        /// Con un minorenne (o chi non ha indicato l'età) al tavolo la partita deve stare tra le 9 e le 20, ora italiana,
        /// come gli incontri di scambio. Gli orari si confrontano in ora locale.
        /// </summary>
        public static bool WithinMinorHours(DateTime startUtc, DateTime endUtc, TimeZoneInfo zone, int fromHour, int toHour)
        {
            var s = TimeZoneInfo.ConvertTimeFromUtc(startUtc, zone);
            var e = TimeZoneInfo.ConvertTimeFromUtc(endUtc, zone);
            if (s.Date != e.Date && !(e.TimeOfDay == TimeSpan.Zero && e.Date == s.Date.AddDays(1))) return false;
            var endLimit = s.Date.AddHours(toHour);
            return s.Hour >= fromHour && e <= endLimit;
        }

        /// <summary>Formato della partita: testo breve, senza numeri di telefono, email, social o link.</summary>
        public static string? CleanFormat(string? format, out string? error)
        {
            error = null;
            var f = format?.Trim();
            if (string.IsNullOrEmpty(f)) return null;
            if (f.Length > MaxFormatLength) { error = $"Il formato può avere al massimo {MaxFormatLength} caratteri."; return null; }
            var signal = ChatSafetyRules.Detect(f);
            if ((signal & (ChatSignal.Contact | ChatSignal.Link)) != 0)
            {
                error = "Nel formato non si possono inserire contatti o link.";
                return null;
            }
            if (signal != ChatSignal.None) { error = "Testo non consentito."; return null; }
            return f;
        }
    }
}
