using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Services.Implementations;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class AccountOtpTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string LeadingZeroOtp = "012345";

    [Theory]
    [InlineData("abc123")]
    [InlineData("12345")]
    [InlineData("١٢٣٤٥٦")]
    [InlineData("012345\n")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData(123456)]
    public async Task OtpDtosRejectValuesOutsideSixAsciiDigits(object token)
    {
        using var factory = new IdentityTestApiFactory();
        using var client = factory.CreateClient();
        using var verify = await client.PostAsJsonAsync("/api/auth/verify-email",
            new { email = "user@example.test", password = IdentityTestData.TestPassword, token }, Ct);
        using var reset = await Reset(client, "user@example.test", token);
        await AssertCode(verify, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await AssertCode(reset, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task LeadingZeroOtpIsAcceptedAndResetRevokesOtherOutstandingRecords()
    {
        var user = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();

        var previous = Fixture(factory, user, AccountTokenType.PasswordReset, "117733");
        previous.CreatedAt = previous.CreatedAt.AddMinutes(-2);
        var current = Fixture(factory, user, AccountTokenType.PasswordReset, LeadingZeroOtp);

        using var response = await Reset(client, user.Email, LeadingZeroOtp);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(current.UsedAt);
        Assert.NotNull(previous.RevokedAt);
    }

    [Fact]
    public async Task LegacyVerificationRecordsAreRejectedBeforeAndRevokedOnResend()
    {
        var user = UnverifiedUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var legacy = Fixture(factory, user, AccountTokenType.EmailVerification, LeadingZeroOtp);
        legacy.TokenHash = Convert.ToHexString(SHA256.HashData("012345"u8));

        using var invalid = await Verify(client, user.Email, LeadingZeroOtp);
        await AssertCode(invalid, HttpStatusCode.BadRequest, "INVALID_VERIFICATION_TOKEN");
        Assert.Equal(0, legacy.FailedAttempts);

        using var resend = await Resend(client, user.Email);
        Assert.Equal(HttpStatusCode.OK, resend.StatusCode);
        Assert.NotNull(legacy.RevokedAt);
        var (record, message) = (factory.Accounts.Tokens.Last(), Assert.Single(factory.Email.Messages));
        Assert.Matches("^[0-9]{6}$", message.Code);
        Assert.StartsWith("otp1:", record.TokenHash);
        Assert.Equal(TimeSpan.FromMinutes(5), record.ExpiresAt - record.CreatedAt);
    }

    [Theory]
    [InlineData("account")]
    [InlineData("purpose")]
    [InlineData("challenge")]
    public async Task StoredProofIsBoundToItsOriginalContext(string changed)
    {
        var user = UnverifiedUser();
        var other = IdentityTestData.CreateUser(username: "other");
        using var factory = new IdentityTestApiFactory(user, other);
        using var client = factory.CreateClient();
        var original = Fixture(factory, user, AccountTokenType.EmailVerification, LeadingZeroOtp);
        if (changed == "account")
        {
            original.UserId = other.Id;
            original.TargetEmail = other.Email;
            other.EmailVerifiedAt = null;
        }
        if (changed == "purpose")
        {
            original.TokenType = AccountTokenType.PasswordReset;
            user.EmailVerifiedAt = DateTime.UtcNow;
        }
        if (changed == "challenge") original.Id = Guid.NewGuid();

        using var response = changed switch
        {
            "account" => await Verify(client, other.Email, LeadingZeroOtp),
            "purpose" => await Reset(client, user.Email, LeadingZeroOtp),
            _ => await Verify(client, user.Email, LeadingZeroOtp)
        };
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(original.UsedAt);
    }

    [Fact]
    public async Task ConcurrentFailuresPersistAndExhaustAtFiveAcrossEachCodeAndTenAcrossResends()
    {
        var user = UnverifiedUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var first = Fixture(factory, user, AccountTokenType.EmailVerification, LeadingZeroOtp);
        first.CreatedAt = first.CreatedAt.AddMinutes(-2);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Verify(client, user.Email, "987654")));
        foreach (var response in attempts)
        {
            using (response) Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.Equal(5, first.FailedAttempts);
        Assert.NotNull(first.RevokedAt);

        using var resend = await Resend(client, user.Email);
        Assert.Equal(HttpStatusCode.OK, resend.StatusCode);
        var second = factory.Accounts.Tokens.Last();
        second.CreatedAt = first.CreatedAt.AddSeconds(30);
        var sent = Assert.Single(factory.Email.Messages).Code;
        var wrong = sent == "987654" ? "987653" : "987654";
        for (var i = 0; i < 4; i++)
        {
            using var response = await Verify(client, user.Email, wrong);
            await AssertCode(response, HttpStatusCode.BadRequest, "INVALID_VERIFICATION_TOKEN");
        }
        using var exhausted = await Verify(client, user.Email, wrong);
        await AssertCode(exhausted, HttpStatusCode.BadRequest, "OTP_ATTEMPTS_EXCEEDED");
        Assert.Equal(5, second.FailedAttempts);
        Assert.NotNull(second.RevokedAt);
        using var blocked = await Resend(client, user.Email);
        await AssertCode(blocked, HttpStatusCode.TooManyRequests, "OTP_RATE_LIMITED");
        Assert.Equal(2, factory.Accounts.Tokens.Count);
    }

    [Fact]
    public async Task ResendsAreLimitedAcrossFiveIssuancesPerAccount()
    {
        var user = UnverifiedUser();
        var other = UnverifiedUser("other");
        using var factory = new IdentityTestApiFactory(user, other);
        using var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            using var response = await Resend(client, user.Email);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            factory.Accounts.Tokens.Last().CreatedAt = DateTime.UtcNow.AddMinutes(i - 6);
        }

        using var limited = await Resend(client, user.Email);
        await AssertCode(limited, HttpStatusCode.TooManyRequests, "OTP_RATE_LIMITED");
        using var independent = await Resend(client, other.Email);
        Assert.Equal(HttpStatusCode.OK, independent.StatusCode);
    }

    [Fact]
    public async Task EmailVerificationOnlyCommitsOneSuccessAndReportsExpiry()
    {
        var user = UnverifiedUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var expired = Fixture(factory, user, AccountTokenType.EmailVerification, "876543");
        expired.ExpiresAt = DateTime.UtcNow.AddSeconds(-1);
        using var failed = await Verify(client, user.Email, "876543");
        await AssertCode(failed, HttpStatusCode.BadRequest, "OTP_EXPIRED");

        var current = Fixture(factory, user, AccountTokenType.EmailVerification, LeadingZeroOtp);
        expired.CreatedAt = current.CreatedAt.AddMinutes(-6);
        var results = await Task.WhenAll(Verify(client, user.Email, LeadingZeroOtp), Verify(client, user.Email, LeadingZeroOtp));
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.BadRequest);
        foreach (var response in results) response.Dispose();
        Assert.NotNull(current.UsedAt);
        Assert.Equal(1, user.TokenVersion);
    }

    [Fact]
    public async Task ForgotPasswordRemainsUniformForLockedAccountsAndCooldown()
    {
        var user = IdentityTestData.CreateUser();
        var locked = IdentityTestData.CreateUser(username: "locked");
        locked.Status = UserStatus.Locked;
        using var factory = new IdentityTestApiFactory(user, locked);
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.SendPasswordResetAsync(user.Email, Ct);
        var addresses = new[] { "missing@example.test", locked.Email, user.Email };
        var responses = await Task.WhenAll(addresses.Select(email =>
            client.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct)));
        var messages = new List<string>();
        foreach (var response in responses)
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
                messages.Add(await response.Content.ReadAsStringAsync(Ct));
            }
        }
        Assert.All(messages, message => Assert.Equal(messages[0], message));
    }

    private static User UnverifiedUser(string? username = null)
    {
        var user = IdentityTestData.CreateUser(username: username);
        user.EmailVerifiedAt = null;
        return user;
    }

    private static AccountToken Fixture(IdentityTestApiFactory factory, User user, AccountTokenType purpose, string code)
    {
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var version = purpose == AccountTokenType.PasswordReset ? user.TokenVersion : 0;
        var input = Encoding.UTF8.GetBytes(FormattableString.Invariant($"otp1:{user.Id:N}:{purpose}:{id:N}:{version}:{code}"));
        var key = Convert.FromBase64String(factory.TestOtpSecret);
        var token = new AccountToken
        {
            Id = id, UserId = user.Id, TokenType = purpose, TargetEmail = user.Email,
            TokenHash = "otp1:" + Convert.ToHexString(HMACSHA256.HashData(key, input)),
            CreatedAt = now, ExpiresAt = now.AddMinutes(5)
        };
        factory.Accounts.Tokens.Add(token);
        return token;
    }

    private static Task<HttpResponseMessage> Verify(HttpClient client, string email, string token) =>
        client.PostAsJsonAsync("/api/auth/verify-email", new { email, token, password = IdentityTestData.TestPassword }, Ct);

    private static Task<HttpResponseMessage> Resend(HttpClient client, string email) =>
        client.PostAsJsonAsync("/api/auth/resend-verification", new { email, password = IdentityTestData.TestPassword }, Ct);

    private static Task<HttpResponseMessage> Reset(HttpClient client, string email, object token) =>
        client.PostAsJsonAsync("/api/auth/reset-password",
            new { email, token, newPassword = IdentityTestData.NewPassword, confirmPassword = IdentityTestData.NewPassword }, Ct);

    private static async Task AssertCode(HttpResponseMessage response, HttpStatusCode status, string error)
    {
        Assert.Equal(status, response.StatusCode);
        var envelope = await ApiResponseAssertions.ReadAsync(response);
        Assert.Equal(error, envelope.GetProperty("errorCode").GetString());
    }
}
