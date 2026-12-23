using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PetCare.API.Enums;
using PetCare.API.Services.Implementations;
using PetCare.API.Services.Interfaces;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class IdentityHardeningTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string NewPassword = IdentityTestData.NewPassword;

    [Fact]
    public async Task AuthenticationRoutesShareIpBudget()
    {
        using var factory = new IdentityTestApiFactory();
        using var client = factory.CreateClient();
        for (var i = 0; i < 12; i++)
        {
            using var attempt = await client.PostAsJsonAsync(i % 2 == 0 ? "/api/auth/login" : "/api/auth/login/email",
                new { username = "unknown", email = "unknown@example.test", password = "invalid" }, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, attempt.StatusCode);
        }
        using var limited = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "unknown", password = "invalid" }, Ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        using var other = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = "unknown@example.test" }, Ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, other.StatusCode);
    }

    [Theory]
    [InlineData("ACCOUNT_EMAIL_DELIVERY_FAILED")]
    [InlineData("ACCOUNT_EMAIL_TIMEOUT")]
    public async Task VerificationResendAfterSmtpFailureHasCooldownAndRevokesOldCodes(string errorCode)
    {
        using var factory = new IdentityTestApiFactory();
        using var client = factory.CreateClient();
        factory.Email.VerificationFailureCode = errorCode;
        const string email = "new@example.test";
        var credentials = new { email, password = IdentityTestData.TestPassword };
        using var create = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email, credentials.password, username = "new_user", fullName = "New account",
            phoneNumber = "0900000000"
        }, Ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, create.StatusCode);
        Assert.Equal(errorCode, (await ApiResponseAssertions.ReadAsync(create)).GetProperty("errorCode").GetString());
        Assert.Single(factory.Repository.Users);
        var first = Assert.Single(factory.Accounts.Tokens);

        factory.Email.VerificationFailureCode = null;
        using var tooSoon = await client.PostAsJsonAsync("/api/auth/resend-verification", credentials, Ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, tooSoon.StatusCode);
        Assert.Null(first.RevokedAt);

        first.CreatedAt = DateTime.UtcNow.AddMinutes(-2);
        var requests = await Task.WhenAll(
            client.PostAsJsonAsync("/api/auth/resend-verification", credentials, Ct),
            client.PostAsJsonAsync("/api/auth/resend-verification", credentials, Ct));
        Assert.Single(requests, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(requests, response => response.StatusCode == HttpStatusCode.TooManyRequests);
        foreach (var response in requests) response.Dispose();
        Assert.NotNull(first.RevokedAt);
        var previousCode = Assert.Single(factory.Email.Messages).Code;
        factory.Accounts.Tokens.Last().CreatedAt = DateTime.UtcNow.AddMinutes(-2);
        using var rotate = await client.PostAsJsonAsync("/api/auth/resend-verification", credentials, Ct);
        Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
        using var rejected = await client.PostAsJsonAsync("/api/auth/verify-email",
            new { email, credentials.password, token = previousCode }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var current = factory.Email.Messages.Last().Code;
        using var verified = await client.PostAsJsonAsync("/api/auth/verify-email",
            new { email, credentials.password, token = current }, Ct);
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
    }

    [Fact]
    public async Task ForgotResponseIsUniformAndResetConsumesOnceAndRevokesJwt()
    {
        var user = IdentityTestData.CreateUser();
        user.MustChangePassword = true;
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var oldAccessToken = factory.IssueToken(user);
        using var missing = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = "missing@example.test" }, Ct);
        using var existing = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = user.Email }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, existing.StatusCode);
        Assert.Equal(missing.StatusCode, existing.StatusCode);
        Assert.Equal(await missing.Content.ReadAsStringAsync(Ct), await existing.Content.ReadAsStringAsync(Ct));

        var message = await factory.Email.Resets.Reader.ReadAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), Ct);
        var record = Assert.Single(factory.Accounts.Tokens);
        Assert.NotEqual(message.Code, record.TokenHash);
        Assert.Equal(AccountTokenType.PasswordReset, record.TokenType);
        var commands = await Task.WhenAll(Reset(client, user.Email, message.Code), Reset(client, user.Email, message.Code));
        Assert.Single(commands, result => result.StatusCode == HttpStatusCode.OK);
        Assert.Single(commands, result => result.StatusCode == HttpStatusCode.BadRequest);
        foreach (var result in commands) result.Dispose();
        Assert.NotNull(record.UsedAt);
        Assert.Equal(1, user.TokenVersion);
        Assert.False(user.MustChangePassword);
        Assert.Equal("PASSWORD_RESET", Assert.Single(factory.Repository.AuditLogs).Action);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", oldAccessToken);
        using var stale = await client.GetAsync("/api/users/me", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { user.Username, password = NewPassword }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("used")]
    [InlineData("locked")]
    [InlineData("version-changed")]
    public async Task PasswordResetRejectsInvalidatedCodes(string reason)
    {
        var user = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AccountService>().SendPasswordResetAsync(user.Email, Ct);
        var record = Assert.Single(factory.Accounts.Tokens);
        var code = (await factory.Email.Resets.Reader.ReadAsync(Ct)).Code;
        switch (reason)
        {
            case "expired": record.ExpiresAt = DateTime.UtcNow.AddSeconds(-1); break;
            case "revoked": record.RevokedAt = DateTime.UtcNow; break;
            case "used": record.UsedAt = DateTime.UtcNow; break;
            case "locked": user.Status = UserStatus.Locked; break;
            case "version-changed": user.TokenVersion++; break;
        }
        using var rejected = await Reset(client, user.Email, code);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Empty(factory.Repository.AuditLogs);
    }

    [Fact]
    public async Task GoogleCreatesOnlyCustomerAndNeverLinksByEmail()
    {
        var admin = IdentityTestData.CreateUser(UserRole.Admin);
        var verifier = new StubGoogleVerifier { Identity = new("different-subject", admin.Email, "Other") };
        using var factory = new IdentityTestApiFactory(admin) { GoogleVerifier = verifier };
        using var client = factory.CreateClient();
        using var conflict = await client.PostAsJsonAsync("/api/auth/login/google", new { idToken = "test-input" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Single(factory.Repository.Users);

        verifier.Identity = new("new-subject", "new-account@gmail.com", "Test Customer");
        using var created = await client.PostAsJsonAsync("/api/auth/login/google", new
        {
            idToken = "test-input", role = "Admin", email = admin.Email
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var customer = factory.Repository.Users.Single(user => user.GoogleSubject == "new-subject");
        Assert.Equal(UserRole.Customer, customer.Role);
        Assert.Null(customer.PasswordHash);
        using var returning = await client.PostAsJsonAsync("/api/auth/login/google", new { idToken = "test-input" }, Ct);
        Assert.Equal(HttpStatusCode.OK, returning.StatusCode);
        Assert.Equal(2, factory.Repository.Users.Count);

        customer.Status = UserStatus.Locked;
        using var locked = await client.PostAsJsonAsync("/api/auth/login/google", new { idToken = "test-input" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
    }

    [Fact]
    public async Task GoogleMissingConfigurationRejectsWithoutProvisioning()
    {
        using var factory = new IdentityTestApiFactory();
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/auth/login/google", new { idToken = "test-input" }, Ct);
        var data = await ApiResponseAssertions.ReadAsync(response);
        Assert.Equal("GOOGLE_SIGN_IN_UNAVAILABLE", data.GetProperty("errorCode").GetString());
        Assert.Empty(factory.Repository.Users);
    }

    private static Task<HttpResponseMessage> Reset(HttpClient client, string email, string token) =>
        client.PostAsJsonAsync("/api/auth/reset-password",
            new { email, token, newPassword = NewPassword, confirmPassword = NewPassword }, Ct);

    private sealed class StubGoogleVerifier : IGoogleIdentityVerifier
    {
        public required GoogleIdentity Identity { get; set; }
        public Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken) =>
            Task.FromResult(Identity);
    }
}
