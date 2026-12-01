using System.ComponentModel.DataAnnotations;

namespace CardExchange.API.DTOs.Requests
{
    public class CreateTradeOfferRequest
    {
        [Required(ErrorMessage = "Il destinatario è obbligatorio")]
        public int ReceiverId { get; set; }

        [MaxLength(1000)]
        public string? Message { get; set; }

        [Required(ErrorMessage = "Le carte offerte sono obbligatorie")]
        [MinLength(1, ErrorMessage = "Devi offrire almeno una carta")]
        public List<TradeOfferItemRequest> OfferedCards { get; set; } = new();

        [Required(ErrorMessage = "Le carte richieste sono obbligatorie")]
        [MinLength(1, ErrorMessage = "Devi richiedere almeno una carta")]
        public List<TradeOfferItemRequest> RequestedCards { get; set; } = new();

        /// <summary>Carte di un negozio vicino (id della copia del negozio) che chi propone comprerà per pareggiare.</summary>
        public List<int> StoreCardIds { get; set; } = new();
    }

    public class TradeOfferItemRequest
    {
        [Required]
        public int CardId { get; set; }

        [Range(1, 100, ErrorMessage = "La quantità deve essere tra 1 e 100")]
        public int Quantity { get; set; } = 1;
    }

    public class CounterOfferRequest
    {
        [MaxLength(1000)]
        public string? Message { get; set; }

        [Required(ErrorMessage = "Le carte offerte sono obbligatorie")]
        [MinLength(1)]
        public List<TradeOfferItemRequest> OfferedCards { get; set; } = new();

        [Required(ErrorMessage = "Le carte richieste sono obbligatorie")]
        [MinLength(1)]
        public List<TradeOfferItemRequest> RequestedCards { get; set; } = new();

        /// <summary>Carte di un negozio vicino che chi fa la contro-proposta comprerà per pareggiare.</summary>
        public List<int> StoreCardIds { get; set; } = new();
    }

    public class CreateTradeReviewRequest
    {
        [Required]
        [Range(1, 5, ErrorMessage = "Il rating deve essere tra 1 e 5")]
        public int Rating { get; set; }

        [MaxLength(1000)]
        public string? Comment { get; set; }

        public bool CardAsDescribed { get; set; } = true;
        public bool TimelyShipping { get; set; } = true;
        public bool GoodCommunication { get; set; } = true;
    }

    public class TradeEvaluateRequest
    {
        public List<TradeOfferItemRequest> OfferedCards { get; set; } = new();
        public List<TradeOfferItemRequest> RequestedCards { get; set; } = new();
    }

    /// <summary>Accettazione di uno scambio: luogo e data dell'incontro si decidono già qui.</summary>
    public class AcceptOfferRequest
    {
        public CardExchange.API.Controllers.MeetupsController.ProposeMeetupRequest? Meetup { get; set; }
    }

    public class StoreFillersRequest
    {
        [Required]
        public int ReceiverId { get; set; }
        public List<TradeOfferItemRequest> OfferedCards { get; set; } = new();
        public List<TradeOfferItemRequest> RequestedCards { get; set; } = new();
        /// <summary>Carte di negozio già aggiunte (contano nel valore offerto e non si ripropongono).</summary>
        public List<int> StoreCardIds { get; set; } = new();
    }

    public class TradeSuggestRequest
    {
        [Required]
        public int ReceiverId { get; set; }

        [MinLength(1, ErrorMessage = "Indica almeno una carta richiesta")]
        public List<TradeOfferItemRequest> RequestedCards { get; set; } = new();
    }
}
