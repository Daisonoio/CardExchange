using System.ComponentModel.DataAnnotations;

namespace CardExchange.Core.Entities
{
    /// <summary>
    /// Tutti i testi legali modificabili in un'unica tabella: documenti (privacy, termini, cookie, condizioni di vendita,
    /// note legali, DSA, regole della community, accessibilità), dati del titolare usati come segnaposto
    /// ("value": {{company.name}}…) e brevi testi dell'interfaccia ("snippet", es. il banner dei cookie).
    /// Ogni versione di un documento è una riga a sé: le precedenti restano, così si sa cosa ha accettato ciascuno.
    /// </summary>
    public class LegalText
    {
        public int Id { get; set; }

        /// <summary>Es. "privacy", "terms", "company.email", "cookie-banner".</summary>
        [Required, MaxLength(64)]
        public string Key { get; set; } = string.Empty;

        /// <summary>"it" o "en"; se manca una lingua si usa l'italiano.</summary>
        [Required, MaxLength(5)]
        public string Language { get; set; } = "it";

        /// <summary>"document", "value" o "snippet".</summary>
        [Required, MaxLength(16)]
        public string Kind { get; set; } = "document";

        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        /// <summary>Testo con "## " per i titoli di sezione, righe vuote tra paragrafi, "- " per gli elenchi, segnaposto {{company.*}}.</summary>
        public string Body { get; set; } = string.Empty;

        /// <summary>Versione del documento (es. "2026-12"). Per i termini, cambiarla chiede a tutti di accettarli di nuovo.</summary>
        [Required, MaxLength(20)]
        public string Version { get; set; } = "1";

        public bool IsPublished { get; set; } = true;
        public bool ShowInFooter { get; set; } = true;
        /// <summary>Documento da accettare (i termini d'uso).</summary>
        public bool RequiresAcceptance { get; set; }
        public int SortOrder { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public int? UpdatedById { get; set; }
    }
}
