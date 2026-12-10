using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ContractHub.Api.Tests;

// Week 13: JWT authentication and tenant authorization. Cognito is replaced by a local signing
// key (no network, no AWS): the API still validates signature and expiry and applies the same
// policy, which is the code under test.
public sealed class TenantAuthTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string ClientId = "test-client";
    private static readonly SymmetricSecurityKey SigningKey = KeyFrom("test-signing-key-32-bytes-long!!!!");
    private static readonly SymmetricSecurityKey OtherKey = KeyFrom("another-signing-key-32-bytes!!!!!");

    private readonly WebApplicationFactory<Program> _factory;

    public TenantAuthTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Authentication:ClientId", ClientId);
            builder.UseSetting("ContractHub:AutoMigrateOnStartup", "false");
            builder.ConfigureServices(services =>
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    options.Authority = null;
                    options.TokenValidationParameters.ValidateIssuer = false;
                    options.TokenValidationParameters.IssuerSigningKey = SigningKey;
                }));
        });
    }

    [Fact]
    public async Task NoToken_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync("/tenants/acme/whoami");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MemberOfTenant_Returns200()
    {
        var response = await Get("/tenants/acme/whoami", Token(groups: ["tenant-acme"]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ValidTokenOfAnotherTenant_Returns403()
    {
        var response = await Get("/tenants/acme/whoami", Token(groups: ["tenant-other"]));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TokenIssuedToAnotherClient_Returns403()
    {
        var response = await Get("/tenants/acme/whoami", Token(groups: ["tenant-acme"], clientId: "someone-else"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task IdToken_Returns403()
    {
        var response = await Get("/tenants/acme/whoami", Token(groups: ["tenant-acme"], tokenUse: "id"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TokenSignedWithAnotherKey_Returns401()
    {
        var response = await Get("/tenants/acme/whoami", Token(groups: ["tenant-acme"], key: OtherKey));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredToken_Returns401()
    {
        var response = await Get("/tenants/acme/whoami", Token(groups: ["tenant-acme"], expires: DateTime.UtcNow.AddMinutes(-10)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task HealthLive_StaysAnonymous()
    {
        var response = await _factory.CreateClient().GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpResponseMessage> Get(string path, string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.GetAsync(path);
    }

    private static string Token(
        string[] groups,
        string clientId = ClientId,
        string tokenUse = "access",
        SymmetricSecurityKey? key = null,
        DateTime? expires = null)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Claims = new Dictionary<string, object>
            {
                ["sub"] = "user-1",
                ["client_id"] = clientId,
                ["token_use"] = tokenUse,
                ["cognito:groups"] = groups,
            },
            // Expired tokens need NotBefore earlier than Expires, both in the past.
            NotBefore = expires?.AddHours(-1),
            Expires = expires ?? DateTime.UtcNow.AddMinutes(15),
            SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private static SymmetricSecurityKey KeyFrom(string secret) => new(System.Text.Encoding.UTF8.GetBytes(secret));
}
