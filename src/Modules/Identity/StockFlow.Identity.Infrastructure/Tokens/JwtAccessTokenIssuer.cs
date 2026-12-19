using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Contracts;

namespace StockFlow.Identity.Infrastructure.Tokens;

/// <summary>
/// Issues a signed JWT (ID4). The token carries everything the API needs to authorize a
/// request without a database call: user ID, email, role, and the customer ID for customers.
/// </summary>
/// <remarks>
/// Signed with a shared secret (HMAC-SHA256): the API that checks tokens is the same app that
/// issues them. If other services ever validate them, switch to an asymmetric key so they
/// don't need the secret.
/// </remarks>
internal sealed class JwtAccessTokenIssuer(JwtSettings settings, TimeProvider clock) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials = new(settings.CreateSigningKey(), SecurityAlgorithms.HmacSha256);

    public AccessToken Issue(UserInfo user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = clock.GetUtcNow();
        var expiresAt = now + settings.AccessTokenLifetime;

        var claims = new Dictionary<string, object>
        {
            [IdentityClaims.UserId] = user.Id.Value.ToString(),
            [IdentityClaims.Email] = user.Email,
            [IdentityClaims.Role] = user.Role,

            // A unique token ID, for logs and for a revocation list later.
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
        };
        if (user.CustomerId is { } customerId)
        {
            claims[IdentityClaims.CustomerId] = customerId.Value.ToString();
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Claims = claims,

            // Set from TimeProvider (F3); otherwise the handler reads the system clock itself.
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = _credentials,
        });

        return new AccessToken(token, expiresAt);
    }
}
