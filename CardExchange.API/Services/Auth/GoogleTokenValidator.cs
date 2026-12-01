using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace CardExchange.API.Services.Auth
{
    /// <summary>Configurazione "Authentication:Google". Il ClientId è pubblico (va anche nel frontend); niente segreti.</summary>
    public class GoogleAuthOptions
    {
        public string ClientId { get; set; } = string.Empty;
        public bool Enabled => !string.IsNullOrWhiteSpace(ClientId);
    }

    /// <summary>Dati dell'utente Google estratti da un ID token verificato.</summary>
    public record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? GivenName, string? FamilyName, string? Picture);

    public interface IGoogleTokenValidator
    {
        /// <summary>Verifica firma, scadenza, emittente e destinatario (il nostro ClientId); null se il token non è valido.</summary>
        Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken ct = default);
    }

    public class GoogleTokenValidator : IGoogleTokenValidator
    {
        private readonly GoogleAuthOptions _options;
        private readonly ILogger<GoogleTokenValidator> _logger;

        public GoogleTokenValidator(IOptions<GoogleAuthOptions> options, ILogger<GoogleTokenValidator> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        public async Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken ct = default)
        {
            if (!_options.Enabled || string.IsNullOrWhiteSpace(idToken)) return null;
            try
            {
                var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { _options.ClientId }
                });
                return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.GivenName, payload.FamilyName, payload.Picture);
            }
            catch (InvalidJwtException ex)
            {
                _logger.LogWarning("Token Google non valido: {Message}", ex.Message);
                return null;
            }
        }
    }
}
