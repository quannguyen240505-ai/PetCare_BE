using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class JwtAuthorizationTests
{
    private static CancellationToken RequestCancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", "/api/users/me")]
    [InlineData("POST", "/api/auth/change-password")]
    public async Task ProtectedApi_WithoutJwt_ReturnsUnauthorized(string method, string path)
    {
        using var factory = new IdentityTestApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await client.SendAsync(request, RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.Unauthorized,
            "UNAUTHORIZED", "Authentication is required.");
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("invalid-subject")]
    [InlineData("missing-version")]
    [InlineData("invalid-version")]
    [InlineData("multiple-roles")]
    public async Task Jwt_WithInvalidSignatureLifetimeIssuerAudienceOrClaims_IsRejected(string scenario)
    {
        var user = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var invalidToken = CreateInvalidToken(factory, user, scenario);
        UseToken(client, invalidToken);

        using var response = await client.GetAsync("/api/users/me", RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.Unauthorized,
            "UNAUTHORIZED", "Authentication is required.");
        var challenge = Assert.Single(response.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        Assert.True(string.IsNullOrEmpty(challenge.Parameter));
        Assert.False(factory.Logs.Messages.Any(message => message.Contains(invalidToken, StringComparison.Ordinal)),
            "Authentication logs contain an access token.");
    }

    [Theory]
    [InlineData("locked")]
    [InlineData("unverified")]
    [InlineData("deleted")]
    [InlineData("token-version")]
    [InlineData("role")]
    public async Task Jwt_AccountChangesAfterIssuance_RevokeAccess(string accountChange)
    {
        var user = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var token = factory.IssueToken(user);

        switch (accountChange)
        {
            case "locked":
                user.Status = UserStatus.Locked;
                break;
            case "unverified":
                user.EmailVerifiedAt = null;
                break;
            case "deleted":
                factory.Repository.Users.Remove(user);
                break;
            case "token-version":
                user.TokenVersion++;
                break;
            case "role":
                user.Role = UserRole.Staff;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(accountChange));
        }

        UseToken(client, token);
        using var response = await client.GetAsync("/api/users/me", RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.Unauthorized,
            "UNAUTHORIZED", "Authentication is required.");
    }

    [Theory]
    [InlineData(UserRole.Admin, "admin", HttpStatusCode.OK)]
    [InlineData(UserRole.Customer, "admin", HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Staff, "staff", HttpStatusCode.OK)]
    [InlineData(UserRole.Manager, "staff", HttpStatusCode.OK)]
    [InlineData(UserRole.Customer, "staff", HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Admin, "staff", HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Manager, "staff-only", HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Staff, "staff-only", HttpStatusCode.OK)]
    public async Task Authorization_UsesDeclaredRolesAndPolicies(UserRole role, string route, HttpStatusCode expectedStatus)
    {
        var user = IdentityTestData.CreateUser(role);
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        UseToken(client, factory.IssueToken(user));

        using var response = await client.GetAsync($"/__tests/identity/{route}", RequestCancellation);

        Assert.Equal(expectedStatus, response.StatusCode);
        if (expectedStatus == HttpStatusCode.Forbidden)
        {
            await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.Forbidden,
                "FORBIDDEN", "Access is forbidden.");
        }
    }

    [Fact]
    public async Task PasswordChangeRequired_BlocksProtectedPoliciesAndAllowsCurrentProfile()
    {
        var user = IdentityTestData.CreateUser(UserRole.Staff);
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var token = factory.IssueToken(user);
        user.MustChangePassword = true;
        UseToken(client, token);

        foreach (var route in new[] { "protected", "staff", "staff-only" })
        {
            using var restrictedResponse = await client.GetAsync($"/__tests/identity/{route}", RequestCancellation);
            await ApiResponseAssertions.AssertErrorAsync(restrictedResponse, HttpStatusCode.Forbidden,
                "FORBIDDEN", "Access is forbidden.");
        }

        using var profileResponse = await client.GetAsync("/api/users/me", RequestCancellation);
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        var body = await ApiResponseAssertions.ReadAsync(profileResponse);
        Assert.True(body.GetProperty("data").GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task AuthorizationTestEndpoints_AreOnlyMappedInTestHost()
    {
        using var factory = new PetCareApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/__tests/identity/protected", RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.NotFound,
            "NOT_FOUND", "The requested resource was not found.");
    }

    private static string CreateInvalidToken(IdentityTestApiFactory factory, User user, string scenario)
    {
        var now = DateTime.UtcNow;
        var issuedAt = scenario == "expired" ? now.AddHours(-2) : now;
        var expiresAt = issuedAt.AddMinutes(90);
        var secret = scenario == "signature"
            ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            : factory.TestJwtSecret;
        var issuer = scenario == "issuer" ? "Unexpected.Issuer" : PetCareApiFactory.TestJwtIssuer;
        var audience = scenario == "audience" ? "Unexpected.Audience" : PetCareApiFactory.TestJwtAudience;

        var claims = new List<Claim>
        {
            new("sub", scenario == "invalid-subject" ? "invalid-guid" : user.Id.ToString("D")),
            new("role", user.Role.ToString()),
            new("jti", Guid.NewGuid().ToString("D")),
            new("iat", EpochTime.GetIntDate(issuedAt).ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
        };

        if (scenario != "missing-version")
        {
            claims.Add(new Claim("ver", scenario == "invalid-version" ? "invalid" : user.TokenVersion.ToString(CultureInfo.InvariantCulture)));
        }

        if (scenario == "multiple-roles")
        {
            claims.Add(new Claim("role", nameof(UserRole.Admin)));
        }

        var signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(issuer, audience, claims, issuedAt, expiresAt, signingCredentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static void UseToken(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
}
