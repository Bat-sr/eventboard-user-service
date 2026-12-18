using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using EventBoard.UserService.Models;

namespace EventBoard.UserService.Auth;

/// <summary>What a refresh needs from an old token: who it was for and which security stamp it carried.</summary>
public class RefreshInfo
{
    public string UserId { get; set; } = string.Empty;
    public string SecurityStamp { get; set; } = string.Empty;
}

/// <summary>
/// The only place that can create user tokens (RS256). The private key exists only in this service.
/// </summary>
public class UserTokenIssuer
{
    private readonly SigningCredentials _credentials;
    private readonly TokenValidationParameters _refreshParameters;
    private readonly int _accessTokenMinutes;
    private readonly int _refreshWindowDays;

    public UserTokenIssuer(IConfiguration config)
    {
        var path = config["Jwt:PrivateKeyPath"];
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException("Jwt:PrivateKeyPath is not set (env var Jwt__PrivateKeyPath).");

        // The RSA object must stay alive as long as the app runs, so it is never disposed.
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(path));
        var key = new RsaSecurityKey(rsa);

        _credentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256);
        _accessTokenMinutes = config.GetValue("Jwt:AccessTokenMinutes", 60);
        _refreshWindowDays = config.GetValue("Jwt:RefreshWindowDays", 14);

        _refreshParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = JwtSetup.UserIssuer,
            ValidateAudience = true,
            ValidAudience = JwtSetup.UserAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
            // An expired token may still be refreshed, but only inside the refresh window (checked below).
            ValidateLifetime = false
        };
    }

    public (string Token, DateTime ExpiresAtUtc) Issue(ApplicationUser user)
    {
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(_accessTokenMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = JwtSetup.UserIssuer,
            Audience = JwtSetup.UserAudience,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = user.Id,
                // UserName is the e-mail address. The monolith also put the UserName in ClaimTypes.Name.
                ["name"] = user.UserName ?? user.Email ?? string.Empty,
                ["email"] = user.Email ?? string.Empty,
                ["display_name"] = user.DisplayName ?? string.Empty,
                ["sstamp"] = user.SecurityStamp ?? string.Empty,
                ["role"] = "user",
                ["jti"] = Guid.NewGuid().ToString("N")
            },
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = _credentials
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return (token, expires);
    }

    /// <summary>
    /// Checks signature, issuer and audience, but NOT the lifetime. Then requires that the token expired
    /// no more than Jwt:RefreshWindowDays days ago. Returns null when the token cannot be used to refresh.
    /// </summary>
    public async Task<RefreshInfo?> ValidateForRefreshAsync(string token)
    {
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, _refreshParameters);
        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt)
            return null;

        if (jwt.ValidTo < DateTime.UtcNow.AddDays(-_refreshWindowDays))
            return null;

        var userId = jwt.Subject;
        if (string.IsNullOrEmpty(userId))
            return null;

        var stamp = jwt.TryGetClaim("sstamp", out var claim) ? claim.Value : null;
        if (stamp == null)
            return null;

        return new RefreshInfo { UserId = userId, SecurityStamp = stamp };
    }
}
