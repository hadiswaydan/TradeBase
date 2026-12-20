namespace TradeBase.Identity.Application.Abstractions;

/// <summary>
/// Creates the signed access token a client sends with every request (ID4). Infrastructure
/// implements it as a JWT; the use case only decides <em>whether</em> a user gets one.
/// </summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(UserInfo user);
}

/// <param name="Value">The encoded token, sent as <c>Authorization: Bearer &lt;value&gt;</c>.</param>
/// <param name="ExpiresAt">After this the API rejects it and the client must sign in again.</param>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
