using System.ComponentModel.DataAnnotations;

namespace CardExchange.API.DTOs.Requests
{
    public class RegisterRequest
    {
        [Required(ErrorMessage = "L'email è obbligatoria")]
        [EmailAddress(ErrorMessage = "Formato email non valido")]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Lo username è obbligatorio")]
        [MinLength(3, ErrorMessage = "Lo username deve essere di almeno 3 caratteri")]
        [MaxLength(50)]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Il nome è obbligatorio")]
        [MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Il cognome è obbligatorio")]
        [MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Bio { get; set; }

        /// <summary>Data di nascita (aaaa-mm-gg): serve per l'età minima.</summary>
        public DateOnly? BirthDate { get; set; }

        [Required(ErrorMessage = "La password è obbligatoria")]
        [MinLength(8, ErrorMessage = "La password deve essere di almeno 8 caratteri")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d\s]).{8,}$",
            ErrorMessage = "La password deve contenere almeno una maiuscola, una minuscola, un numero e un simbolo (es. ! # . - @)")]
        public string Password { get; set; } = string.Empty;

        /// <summary>Codice invito facoltativo (dal link /register?ref=CODICE).</summary>
        [MaxLength(12)]
        public string? ReferralCode { get; set; }

        /// <summary>Accettazione dei termini d'uso e presa visione dell'informativa privacy (obbligatoria).</summary>
        public bool AcceptTerms { get; set; }

        /// <summary>Negozio dal cui QR o link arriva la registrazione (es. "games-corner-milano").</summary>
        [MaxLength(80)]
        public string? StoreSlug { get; set; }

        /// <summary>Da dove arriva il collegamento al negozio: "showcase" se dalla sua vetrina, altrimenti QR o link.</summary>
        [MaxLength(20)]
        public string? StoreSource { get; set; }

        [Required(ErrorMessage = "La conferma password è obbligatoria")]
        [Compare("Password", ErrorMessage = "Le password non coincidono")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class LoginRequest
    {
        [Required(ErrorMessage = "Username o email obbligatorio")]
        public string UsernameOrEmail { get; set; } = string.Empty;

        [Required(ErrorMessage = "La password è obbligatoria")]
        public string Password { get; set; } = string.Empty;
    }

    public class RefreshTokenRequest
    {
        [Required(ErrorMessage = "L'access token è obbligatorio")]
        public string AccessToken { get; set; } = string.Empty;

        [Required(ErrorMessage = "Il refresh token è obbligatorio")]
        public string RefreshToken { get; set; } = string.Empty;
    }

    public class AssignRoleRequest
    {
        [Required(ErrorMessage = "L'ID utente è obbligatorio")]
        public int UserId { get; set; }

        [Required(ErrorMessage = "Il nome del ruolo è obbligatorio")]
        public string RoleName { get; set; } = string.Empty;
    }

    public class RemoveRoleRequest
    {
        [Required(ErrorMessage = "L'ID utente è obbligatorio")]
        public int UserId { get; set; }

        [Required(ErrorMessage = "Il nome del ruolo è obbligatorio")]
        public string RoleName { get; set; } = string.Empty;
    }

    public class BirthDateRequest
    {
        public DateOnly? BirthDate { get; set; }
    }

    /// <summary>Accesso con Google: ID token restituito da Google Identity Services.</summary>
    public class GoogleLoginRequest
    {
        [System.ComponentModel.DataAnnotations.Required]
        public string Credential { get; set; } = string.Empty;
    }

    /// <summary>Primo accesso con Google: i dati che Google non fornisce (username, data di nascita) e i termini.</summary>
    public class GoogleRegisterRequest
    {
        [System.ComponentModel.DataAnnotations.Required]
        public string Credential { get; set; } = string.Empty;

        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Lo username è obbligatorio")]
        [System.ComponentModel.DataAnnotations.StringLength(50, MinimumLength = 3, ErrorMessage = "Lo username deve avere tra 3 e 50 caratteri")]
        [System.ComponentModel.DataAnnotations.RegularExpression(@"^[a-zA-Z0-9._-]+$", ErrorMessage = "Lo username può contenere solo lettere, numeri, punto, trattino e underscore")]
        public string Username { get; set; } = string.Empty;

        public DateOnly? BirthDate { get; set; }
        public bool AcceptTerms { get; set; }
        public string? ReferralCode { get; set; }
        public string? StoreSlug { get; set; }
        public string? StoreSource { get; set; }
    }
}
