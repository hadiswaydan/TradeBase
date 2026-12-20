using System.Text;
using Microsoft.IdentityModel.Tokens;
using TradeBase.Identity.Contracts;

namespace TradeBase.Identity.Infrastructure.Tokens;

/// <summary>
/// How access tokens are signed and checked (ID4). Read from configuration section
/// <c>Identity:Jwt</c>. The issuer and audience can sit in appsettings.json; the signing key is
/// a secret and comes from user secrets locally and a secret store in production, never from a
/// committed file.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Identity:Jwt";

    /// <summary>HMAC-SHA256 needs a key of at least 256 bits.</summary>
    public const int MinimumSigningKeyBytes = 32;

    /// <summary>Who created the token (TradeBase's API).</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Who the token is for (TradeBase's API and frontend).</summary>
    public string Audience { get; set; } = string.Empty;

    public string SigningKey { get; set; } = string.Empty;

    /// <summary>
    /// Short on purpose: there are no refresh tokens and no revocation yet, so a token for a
    /// suspended account works until it expires (known gap, see the module doc).
    /// </summary>
    public int AccessTokenMinutes { get; set; } = 60;

    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(AccessTokenMinutes);

    /// <summary>Fails at startup, with a message saying what to fix, rather than on the first sign-in.</summary>
    public void EnsureValid()
    {
        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
        {
            throw new InvalidOperationException($"'{SectionName}:Issuer' and '{SectionName}:Audience' must be configured.");
        }

        if (Encoding.UTF8.GetByteCount(SigningKey) < MinimumSigningKeyBytes)
        {
            throw new InvalidOperationException(
                $"'{SectionName}:SigningKey' must be at least {MinimumSigningKeyBytes} bytes. Locally, set it with: " +
                $"dotnet user-secrets set \"{SectionName}:SigningKey\" \"<random text>\" --project src/Hosts/TradeBase.Api");
        }

        if (AccessTokenMinutes <= 0)
        {
            throw new InvalidOperationException($"'{SectionName}:AccessTokenMinutes' must be positive.");
        }
    }

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));

    /// <summary>
    /// The checks the API applies to every incoming token. Kept next to the issuing code so
    /// both sides can't drift apart; the integration tests use it too.
    /// </summary>
    public TokenValidationParameters CreateValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = CreateSigningKey(),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = IdentityClaims.UserId,
        RoleClaimType = IdentityClaims.Role,
    };
}
