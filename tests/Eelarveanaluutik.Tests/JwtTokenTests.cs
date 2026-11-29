using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Eelarveanaluutik.Tests;

public class JwtTokenTests
{
    internal const string TestKey = "test-only-signing-key-for-authentication-tests-2026";

    [Theory]
    [InlineData(UserRole.User)]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Service)]
    public void TokenContainsTheAccountRoleAndHasAValidSignature(UserRole role)
    {
        var options = new JwtOptions { SigningKey = TestKey };
        var user = new AppUser { Email = "test@example.com", DisplayName = "Test", Role = role, PasswordHash = "private-hash" };
        var result = new JwtTokenIssuer(Options.Create(options), TimeProvider.System).Create(user);
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(result.AccessToken, new TokenValidationParameters
        {
            ValidIssuer = options.Issuer, ValidAudience = options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestKey)),
            NameClaimType = "sub", RoleClaimType = "role", ClockSkew = TimeSpan.Zero
        }, out var parsed);
        Assert.Equal(user.Id.ToString(), principal.FindFirst("sub")?.Value);
        Assert.True(principal.IsInRole(role.ToString()));
        Assert.InRange(parsed.ValidTo, DateTime.UtcNow.AddMinutes(59), DateTime.UtcNow.AddMinutes(61));
        Assert.DoesNotContain("private-hash", handler.ReadJwtToken(result.AccessToken).Payload.SerializeToJson());
    }

    [Theory]
    [InlineData("")]
    [InlineData("short-key")]
    [InlineData("                                ")]
    public void MissingOrWeakSigningKeysAreRejected(string key)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = key
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAppAuthentication(configuration);
        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<JwtOptions>>().Value);
    }
}
