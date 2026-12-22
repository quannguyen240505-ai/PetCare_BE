using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class AuthApiTests
{
    private static CancellationToken RequestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_TrimsUsernameAndReturnsValidAccessToken()
    {
        var user = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Username = "  CUSTOMER  ",
            Password = IdentityTestData.TestPassword
        }, RequestCancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiResponseAssertions.ReadAsync(response);
        Assert.True(body.GetProperty("success").GetBoolean());
        var data = body.GetProperty("data");
        Assert.Equal(new[] { "accessToken", "expiresIn", "tokenType", "user" },
            data.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Bearer", data.GetProperty("tokenType").GetString());
        Assert.Equal(5400, data.GetProperty("expiresIn").GetInt32());

        var account = data.GetProperty("user");
        Assert.Equal(new[] { "fullName", "id", "mustChangePassword", "role", "username" },
            account.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(user.Id, account.GetProperty("id").GetGuid());
        Assert.Equal(user.Username, account.GetProperty("username").GetString());
        Assert.Equal(user.FullName, account.GetProperty("fullName").GetString());
        Assert.Equal("Customer", account.GetProperty("role").GetString());
        Assert.False(account.GetProperty("mustChangePassword").GetBoolean());

        var accessToken = Assert.IsType<string>(data.GetProperty("accessToken").GetString());
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal(PetCareApiFactory.TestJwtIssuer, jwt.Issuer);
        Assert.Equal(PetCareApiFactory.TestJwtAudience, Assert.Single(jwt.Audiences));
        Assert.Equal(new[] { "aud", "exp", "iat", "iss", "jti", "nbf", "role", "sub", "ver" },
            jwt.Claims.Select(claim => claim.Type).Order(StringComparer.Ordinal));
        Assert.Equal(user.Id.ToString("D"), Assert.Single(jwt.Claims, claim => claim.Type == "sub").Value);
        Assert.Equal("Customer", Assert.Single(jwt.Claims, claim => claim.Type == "role").Value);
        Assert.Equal("0", Assert.Single(jwt.Claims, claim => claim.Type == "ver").Value);
        Assert.True(Guid.TryParse(Assert.Single(jwt.Claims, claim => claim.Type == "jti").Value, out _));

        var issuedAt = long.Parse(Assert.Single(jwt.Claims, claim => claim.Type == "iat").Value, CultureInfo.InvariantCulture);
        var expiresAt = long.Parse(Assert.Single(jwt.Claims, claim => claim.Type == "exp").Value, CultureInfo.InvariantCulture);
        Assert.Equal(5400, expiresAt - issuedAt);

        Assert.Equal("customer", factory.Repository.LastUsernameLookup);
        Assert.Equal(1, factory.Repository.SaveChangesCount);
        Assert.NotNull(user.LastLoginAt);
        Assert.Equal(DateTimeKind.Utc, user.LastLoginAt.Value.Kind);

        UseToken(client, accessToken);
        using var meResponse = await client.GetAsync("/api/users/me", RequestCancellation);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
    }

    [Theory]
    [InlineData("missing", IdentityTestData.TestPassword)]
    [InlineData("customer", "WrongPassword!42")]
    public async Task Login_UnknownUsernameOrWrongPassword_ReturnsInvalidCredentials(string username, string password)
    {
        var user = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password }, RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.Unauthorized,
            "INVALID_CREDENTIALS", "Invalid username or password.");
        Assert.Null(user.LastLoginAt);
        Assert.Equal(0, factory.Repository.SaveChangesCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-base64-hash")]
    public async Task Login_GoogleOnlyOrMalformedPasswordHash_ReturnsInvalidCredentials(string? storedHash)
    {
        var user = IdentityTestData.CreateUser();
        user.PasswordHash = storedHash;
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            user.Username,
            Password = IdentityTestData.TestPassword
        }, RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.Unauthorized,
            "INVALID_CREDENTIALS", "Invalid username or password.");
        Assert.Null(user.LastLoginAt);
        Assert.Equal(0, factory.Repository.SaveChangesCount);
    }

    [Theory]
    [InlineData(UserStatus.Locked, true, "ACCOUNT_LOCKED", "Account is locked.")]
    [InlineData(UserStatus.Active, false, "EMAIL_NOT_VERIFIED", "Email has not been verified.")]
    public async Task Login_InvalidAccountState_ReturnsForbidden(
        UserStatus status,
        bool emailVerified,
        string errorCode,
        string message)
    {
        var user = IdentityTestData.CreateUser();
        user.Status = status;
        user.EmailVerifiedAt = emailVerified ? DateTime.UtcNow : null;
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            user.Username,
            Password = IdentityTestData.TestPassword
        }, RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.Forbidden, errorCode, message);
        Assert.Null(user.LastLoginAt);
        Assert.Equal(0, factory.Repository.SaveChangesCount);
    }

    [Fact]
    public async Task Login_RequiresUsernameAndPassword()
    {
        using var factory = new IdentityTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/login", new { }, RequestCancellation);

        var body = await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.BadRequest,
            "VALIDATION_ERROR", "One or more validation errors occurred.");
        var errors = body.GetProperty("errors");
        Assert.True(errors.TryGetProperty("username", out _));
        Assert.True(errors.TryGetProperty("password", out _));
        Assert.Equal(0, factory.Repository.SaveChangesCount);
    }

    [Fact]
    public async Task Login_LegacyPasswordHash_IsRehashedAfterSuccessfulVerification()
    {
        var user = IdentityTestData.CreateUser();
        var legacyHasher = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2
        }));
        var previousHash = legacyHasher.HashPassword(user, IdentityTestData.TestPassword);
        user.PasswordHash = previousHash;
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();

        await LoginForTokenAsync(client, user.Username, IdentityTestData.TestPassword);

        Assert.NotEqual(previousHash, user.PasswordHash);
        Assert.NotNull(user.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, IdentityTestData.TestPassword));
        Assert.Equal(0, user.TokenVersion);
    }

    [Fact]
    public async Task GetMe_UsesAuthenticatedSubjectAndReturnsOnlyProfileFields()
    {
        var user = IdentityTestData.CreateUser();
        var anotherUser = IdentityTestData.CreateUser(UserRole.Admin);
        using var factory = new IdentityTestApiFactory(user, anotherUser);
        using var client = factory.CreateClient();
        UseToken(client, factory.IssueToken(user));

        using var response = await client.GetAsync($"/api/users/me?userId={anotherUser.Id}", RequestCancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiResponseAssertions.ReadAsync(response);
        Assert.True(body.GetProperty("success").GetBoolean());
        var data = body.GetProperty("data");
        Assert.Equal(new[]
        {
            "address", "avatarUrl", "email", "emailVerifiedAt", "fullName", "id", "mustChangePassword",
            "phoneNumber", "role", "status", "username"
        }, data.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));

        Assert.Equal(user.Id, data.GetProperty("id").GetGuid());
        Assert.Equal(user.Username, data.GetProperty("username").GetString());
        Assert.Equal(user.FullName, data.GetProperty("fullName").GetString());
        Assert.Equal(user.Email, data.GetProperty("email").GetString());
        Assert.Equal(user.PhoneNumber, data.GetProperty("phoneNumber").GetString());
        Assert.Equal(user.Address, data.GetProperty("address").GetString());
        Assert.Equal(user.AvatarUrl, data.GetProperty("avatarUrl").GetString());
        Assert.Equal(user.Role.ToString(), data.GetProperty("role").GetString());
        Assert.Equal(user.Status.ToString(), data.GetProperty("status").GetString());
        Assert.False(data.GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal(user.EmailVerifiedAt, data.GetProperty("emailVerifiedAt").GetDateTime());
        Assert.Equal(0, factory.Repository.SaveChangesCount);
    }

    [Fact]
    public async Task ChangePassword_UpdatesHashAndVersionAndRevokesOldTokenWithoutSensitiveAuditData()
    {
        var user = IdentityTestData.CreateUser();
        user.MustChangePassword = true;
        user.TokenVersion = 7;
        user.UpdatedAt = DateTime.UtcNow.AddDays(-1);
        var previousUpdatedAt = user.UpdatedAt;
        var previousHash = Assert.IsType<string>(user.PasswordHash);
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        var oldToken = await LoginForTokenAsync(client, user.Username, IdentityTestData.TestPassword);
        UseToken(client, oldToken);

        using var response = await client.PostAsJsonAsync("/api/auth/change-password", new
        {
            CurrentPassword = IdentityTestData.TestPassword,
            NewPassword = IdentityTestData.NewPassword,
            ConfirmPassword = IdentityTestData.NewPassword
        }, RequestCancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiResponseAssertions.ReadAsync(response);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("data").ValueKind);

        var newHash = Assert.IsType<string>(user.PasswordHash);
        Assert.NotEqual(previousHash, newHash);
        var hasher = new PasswordHasher<User>();
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, newHash, IdentityTestData.NewPassword));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, newHash, IdentityTestData.TestPassword));
        Assert.False(user.MustChangePassword);
        Assert.Equal(8, user.TokenVersion);
        Assert.True(user.UpdatedAt > previousUpdatedAt);
        Assert.Equal(DateTimeKind.Utc, user.UpdatedAt.Kind);

        var auditLog = Assert.Single(factory.Repository.AuditLogs);
        Assert.Equal(user.Id, auditLog.ActorUserId);
        Assert.Equal("PASSWORD_CHANGED", auditLog.Action);
        Assert.Equal(nameof(User), auditLog.EntityType);
        Assert.Equal(user.Id, auditLog.EntityId);
        Assert.Null(auditLog.OldValues);
        Assert.Null(auditLog.NewValues);
        Assert.Null(auditLog.Description);
        Assert.Equal(DateTimeKind.Utc, auditLog.CreatedAt.Kind);

        using var oldTokenResponse = await client.GetAsync("/api/users/me", RequestCancellation);
        await ApiResponseAssertions.AssertErrorAsync(oldTokenResponse, HttpStatusCode.Unauthorized,
            "UNAUTHORIZED", "Authentication is required.");

        client.DefaultRequestHeaders.Authorization = null;
        using var oldPasswordResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            user.Username,
            Password = IdentityTestData.TestPassword
        }, RequestCancellation);
        await ApiResponseAssertions.AssertErrorAsync(oldPasswordResponse, HttpStatusCode.Unauthorized,
            "INVALID_CREDENTIALS", "Invalid username or password.");

        var newToken = await LoginForTokenAsync(client, user.Username, IdentityTestData.NewPassword);
        UseToken(client, newToken);
        using var newTokenResponse = await client.GetAsync("/api/users/me", RequestCancellation);
        Assert.Equal(HttpStatusCode.OK, newTokenResponse.StatusCode);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(newToken);
        Assert.Equal("8", Assert.Single(jwt.Claims, claim => claim.Type == "ver").Value);

        AssertSensitiveValuesAreAbsentFromLogs(factory, previousHash, newHash, oldToken, newToken,
            IdentityTestData.TestPassword, IdentityTestData.NewPassword, factory.TestJwtSecret);
    }

    [Theory]
    [InlineData("WrongPassword!42", IdentityTestData.NewPassword, IdentityTestData.NewPassword,
        "INVALID_CURRENT_PASSWORD", "Current password is incorrect.")]
    [InlineData(IdentityTestData.TestPassword, "short", "short",
        "PASSWORD_POLICY_VIOLATION", "New password must contain at least 8 characters, an uppercase letter, a lowercase letter, a digit and a special character.")]
    [InlineData(IdentityTestData.TestPassword, IdentityTestData.NewPassword, "DifferentPassword!42",
        "PASSWORD_CONFIRMATION_MISMATCH", "Password confirmation does not match.")]
    [InlineData(IdentityTestData.TestPassword, IdentityTestData.TestPassword, IdentityTestData.TestPassword,
        "PASSWORD_UNCHANGED", "New password must differ from the current password.")]
    public async Task ChangePassword_InvalidRequest_PreservesAccountAndAuditState(
        string currentPassword,
        string newPassword,
        string confirmPassword,
        string errorCode,
        string message)
    {
        var user = IdentityTestData.CreateUser();
        user.MustChangePassword = true;
        user.TokenVersion = 3;
        var previousHash = user.PasswordHash;
        var previousUpdatedAt = user.UpdatedAt;
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        UseToken(client, factory.IssueToken(user));

        using var response = await client.PostAsJsonAsync("/api/auth/change-password", new
        {
            currentPassword,
            newPassword,
            confirmPassword
        }, RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.BadRequest, errorCode, message);
        Assert.Equal(previousHash, user.PasswordHash);
        Assert.Equal(previousUpdatedAt, user.UpdatedAt);
        Assert.Equal(3, user.TokenVersion);
        Assert.True(user.MustChangePassword);
        Assert.Empty(factory.Repository.AuditLogs);
        Assert.Equal(0, factory.Repository.SaveChangesCount);
    }

    [Fact]
    public async Task ChangePassword_GoogleOnlyAccountCannotVerifyCurrentPassword()
    {
        var user = IdentityTestData.CreateUser();
        user.PasswordHash = null;
        using var factory = new IdentityTestApiFactory(user);
        using var client = factory.CreateClient();
        UseToken(client, factory.IssueToken(user));

        using var response = await client.PostAsJsonAsync("/api/auth/change-password", new
        {
            CurrentPassword = IdentityTestData.TestPassword,
            NewPassword = IdentityTestData.NewPassword,
            ConfirmPassword = IdentityTestData.NewPassword
        }, RequestCancellation);

        await ApiResponseAssertions.AssertErrorAsync(response, HttpStatusCode.BadRequest,
            "INVALID_CURRENT_PASSWORD", "Current password is incorrect.");
        Assert.Null(user.PasswordHash);
        Assert.Empty(factory.Repository.AuditLogs);
        Assert.Equal(0, user.TokenVersion);
    }

    private static async Task<string> LoginForTokenAsync(HttpClient client, string username, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password }, RequestCancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiResponseAssertions.ReadAsync(response);
        Assert.True(body.GetProperty("success").GetBoolean());
        return Assert.IsType<string>(body.GetProperty("data").GetProperty("accessToken").GetString());
    }

    private static void UseToken(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static void AssertSensitiveValuesAreAbsentFromLogs(IdentityTestApiFactory factory, params string[] sensitiveValues)
    {
        var messages = factory.Logs.Messages;
        foreach (var sensitiveValue in sensitiveValues)
        {
            Assert.False(messages.Any(message => message.Contains(sensitiveValue, StringComparison.Ordinal)),
                "Authentication logs contain sensitive data.");
        }
    }
}
