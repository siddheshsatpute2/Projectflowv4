using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Services;

public sealed class TokenService(IConfiguration config)
{
    public int AccessTokenMinutes => config.GetValue("Jwt:AccessTokenMinutes", 20);
    public int RefreshTokenDays => config.GetValue("Jwt:RefreshTokenDays", 7);

    public string CreateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var key = config["Jwt:SigningKey"]
                  ?? throw new InvalidOperationException("Jwt:SigningKey is not configured.");

        var claims = new List<Claim>
        {
            new(JwtClaims.UserId, user.Id.ToString()),
            new(JwtClaims.UserName, user.UserName ?? string.Empty),
            new(JwtClaims.Email, user.Email ?? string.Empty),
            new(JwtClaims.FullName, user.FullName ?? string.Empty)
        };
        if (user.TenantId is not null) claims.Add(new Claim(JwtClaims.TenantId, user.TenantId.Value.ToString()));
        if (user.BranchId is not null) claims.Add(new Claim(JwtClaims.BranchId, user.BranchId.Value.ToString()));
        if (user.DepartmentId is not null) claims.Add(new Claim(JwtClaims.DepartmentId, user.DepartmentId.Value.ToString()));
        foreach (var role in roles) claims.Add(new Claim(JwtClaims.Role, role));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(AccessTokenMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>Audience of the short-lived token that proves the password step was passed.</summary>
    public const string MfaAudience = "ProjectFlow.Mfa";

    /// <summary>Short-lived token issued after the password step when MFA is enabled. Cannot call the API.</summary>
    public string CreateMfaToken(ApplicationUser user)
    {
        var key = config["Jwt:SigningKey"]
                  ?? throw new InvalidOperationException("Jwt:SigningKey is not configured.");

        var claims = new List<Claim>
        {
            new(JwtClaims.UserId, user.Id.ToString()),
            new("purpose", "mfa")
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: MfaAudience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static string NewRefreshToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    public static string Hash(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
