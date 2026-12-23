using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class AccountManagementApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_ForcesCustomerAndRequiresEmailProofAndPassword()
    {
        using var factory = new IdentityTestApiFactory();
        using var client = factory.CreateClient();
        using var registered = await client.PostAsJsonAsync("/api/auth/register", Input("newcustomer"), Ct);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await ApiResponseAssertions.ReadAsync(registered)).GetProperty("data").ValueKind);
        var user = Assert.Single(factory.Repository.Users);
        Assert.Equal(UserRole.Customer, user.Role);
        Assert.Null(user.EmailVerifiedAt);
        Assert.NotEqual(IdentityTestData.TestPassword, user.PasswordHash);
        var message = Assert.Single(factory.Email.Messages);
        Assert.Equal(user.Email, message.Email);
        Assert.NotEqual(message.Code, Assert.Single(factory.Accounts.Tokens).TokenHash);
        using var blocked = await EmailLogin(client, user.Email);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        using var wrongPassword = await client.PostAsJsonAsync("/api/auth/verify-email",
            new { user.Email, password = "wrong", token = message.Code }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, wrongPassword.StatusCode);
        Assert.Null(user.EmailVerifiedAt);

        using var verified = await client.PostAsJsonAsync("/api/auth/verify-email",
            new { user.Email, password = IdentityTestData.TestPassword, token = message.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        Assert.NotNull(user.EmailVerifiedAt);
        Assert.NotNull(Assert.Single(factory.Accounts.Tokens).UsedAt);
        using var replay = await client.PostAsJsonAsync("/api/auth/verify-email",
            new { user.Email, password = IdentityTestData.TestPassword, token = message.Code }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        using var loggedIn = await EmailLogin(client, user.Email.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.OK, loggedIn.StatusCode);
    }

    [Fact]
    public async Task Register_RejectsInvalidInputAndDuplicateEmail()
    {
        var existing = IdentityTestData.CreateUser();
        using var factory = new IdentityTestApiFactory(existing);
        using var client = factory.CreateClient();
        using var invalid = await client.PostAsJsonAsync("/api/auth/register",
            new { username = "other", email = "invalid", password = "short", fullName = "Test", phoneNumber = "0900000000" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var duplicate = await client.PostAsJsonAsync("/api/auth/register", Input("other", existing.Email), Ct);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Single(factory.Repository.Users);
        Assert.Empty(factory.Email.Messages);
    }

    [Fact]
    public async Task Register_UnconfiguredDeliveryDoesNotSaveOrReturnCodes()
    {
        using var factory = new IdentityTestApiFactory { UseRealEmailSender = true };
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/auth/register", Input("sample"), Ct);
        var body = await ApiResponseAssertions.ReadAsync(response);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("ACCOUNT_EMAIL_UNAVAILABLE", body.GetProperty("errorCode").GetString());
        Assert.Empty(factory.Repository.Users);
        Assert.Empty(factory.Accounts.Tokens);
    }

    [Theory]
    [InlineData(UserRole.Admin, UserRole.Manager)]
    [InlineData(UserRole.Manager, UserRole.Staff)]
    public async Task CreateInternal_ServerAssignsRoleAndRecordsAudit(UserRole actorRole, UserRole createdRole)
    {
        var actor = IdentityTestData.CreateUser(actorRole);
        using var factory = new IdentityTestApiFactory(actor);
        using var client = AsUser(factory, actor);
        using var result = await client.PostAsJsonAsync("/api/accounts", Input("created"), Ct);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var body = (await ApiResponseAssertions.ReadAsync(result)).GetProperty("data");
        Assert.Equal(createdRole.ToString(), body.GetProperty("role").GetString());
        Assert.False(body.TryGetProperty("passwordHash", out _));
        Assert.False(body.TryGetProperty("tokenVersion", out _));
        var account = factory.Repository.Users.Single(user => user.Username == "created");
        Assert.Equal(actor.Id, account.CreatedByUserId);
        Assert.True(account.MustChangePassword);
        Assert.Null(account.EmailVerifiedAt);
        var audit = Assert.Single(factory.Repository.AuditLogs);
        Assert.Equal("ACCOUNT_CREATED", audit.Action);
        Assert.Equal(account.Id, audit.EntityId);
        Assert.DoesNotContain(IdentityTestData.TestPassword, audit.NewValues!);
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Staff)]
    [InlineData(UserRole.Customer)]
    public async Task Administration_ReadAndWriteRequireAdmin(UserRole role)
    {
        var actor = IdentityTestData.CreateUser(role);
        var target = IdentityTestData.CreateUser(UserRole.Customer, "target");
        using var factory = new IdentityTestApiFactory(actor, target);
        using var client = AsUser(factory, actor);
        using var list = await client.GetAsync("/api/accounts", Ct);
        using var detail = await client.GetAsync($"/api/accounts/{target.Id}", Ct);
        using var status = await client.PutAsJsonAsync($"/api/accounts/{target.Id}/status", new { status = "Locked" }, Ct);
        using var changes = await client.PostAsync($"/api/accounts/{target.Id}/require-password-change", null, Ct);
        Assert.All(new[] { list, detail, status, changes }, reply => Assert.Equal(HttpStatusCode.Forbidden, reply.StatusCode));
        if (role != UserRole.Manager)
        {
            using var create = await client.PostAsJsonAsync("/api/accounts", Input("rejected"), Ct);
            Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        }

        Assert.Equal(UserStatus.Active, target.Status);
        Assert.Empty(factory.Repository.AuditLogs);
    }

    [Fact]
    public async Task StatusAndForcedPasswordChangeRevokeOldTokensAndPreserveAdmin()
    {
        var admin = IdentityTestData.CreateUser(UserRole.Admin);
        var target = IdentityTestData.CreateUser(UserRole.Staff);
        using var factory = new IdentityTestApiFactory(admin, target);
        using var client = AsUser(factory, admin);
        using var targetClient = AsUser(factory, target);
        using var protect = await client.PutAsJsonAsync($"/api/accounts/{admin.Id}/status", new { status = "Locked" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, protect.StatusCode);
        using var locked = await client.PutAsJsonAsync($"/api/accounts/{target.Id}/status", new { status = "Locked" }, Ct);
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        using var lockedProfile = await targetClient.GetAsync("/api/users/me", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, lockedProfile.StatusCode);
        using var unlocked = await client.PutAsJsonAsync($"/api/accounts/{target.Id}/status", new { status = "Active" }, Ct);
        using var stale = await targetClient.GetAsync("/api/users/me", Ct);
        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);

        targetClient.DefaultRequestHeaders.Authorization = new("Bearer", factory.IssueToken(target));
        using var trigger = await client.PostAsync($"/api/accounts/{target.Id}/require-password-change", null, Ct);
        using var staleAgain = await targetClient.GetAsync("/api/users/me", Ct);
        Assert.Equal(HttpStatusCode.OK, trigger.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, staleAgain.StatusCode);
        targetClient.DefaultRequestHeaders.Authorization = new("Bearer", factory.IssueToken(target));
        using var updateBlocked = await targetClient.PutAsJsonAsync("/api/users/me", Profile(), Ct);
        using var readAllowed = await targetClient.GetAsync("/api/users/me", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, updateBlocked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readAllowed.StatusCode);
        Assert.True(target.MustChangePassword);
        Assert.Equal(3, target.TokenVersion);
        Assert.Equal(new[] { "ACCOUNT_STATUS_CHANGED", "ACCOUNT_STATUS_CHANGED", "ACCOUNT_PASSWORD_CHANGE_REQUIRED" },
            factory.Repository.AuditLogs.Select(audit => audit.Action));
    }

    [Fact]
    public async Task Profile_UpdateIsScopedToTokenAndDoesNotChangeIdentity()
    {
        var customer = IdentityTestData.CreateUser();
        var other = IdentityTestData.CreateUser(UserRole.Customer, "other");
        using var factory = new IdentityTestApiFactory(customer, other);
        using var client = AsUser(factory, customer);
        using var result = await client.PutAsJsonAsync("/api/users/me", new
        {
            fullName = "  Edited profile ",
            phoneNumber = "0999000000",
            address = " ",
            id = other.Id,
            role = "Admin",
            email = "changed@example.test"
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal("Edited profile", customer.FullName);
        Assert.Null(customer.Address);
        Assert.NotEqual("Edited profile", other.FullName);
        Assert.Equal(UserRole.Customer, customer.Role);
        Assert.Equal("customer@example.test", customer.Email);
        Assert.Equal(0, customer.TokenVersion);
    }

    [Fact]
    public async Task List_ValidatesFiltersAndReturnsStablePageContract()
    {
        var admin = IdentityTestData.CreateUser(UserRole.Admin);
        var staffA = IdentityTestData.CreateUser(UserRole.Staff, "staff-a");
        var staffB = IdentityTestData.CreateUser(UserRole.Staff, "staff-b");
        using var factory = new IdentityTestApiFactory(admin, staffA, staffB);
        using var client = AsUser(factory, admin);
        using var invalid = await client.GetAsync("/api/accounts?role=2", Ct);
        using var invalidPage = await client.GetAsync("/api/accounts?pageSize=51", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        using var result = await client.GetAsync("/api/accounts?role=Staff&status=Active&search=staff&page=2&pageSize=1", Ct);
        var data = (await ApiResponseAssertions.ReadAsync(result)).GetProperty("data");
        Assert.Equal(2, data.GetProperty("total").GetInt32());
        var item = Assert.Single(data.GetProperty("items").EnumerateArray());
        Assert.Equal(staffB.Id, item.GetProperty("id").GetGuid());
        Assert.False(item.TryGetProperty("email", out _));
    }

    private static HttpClient AsUser(IdentityTestApiFactory factory, User user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.IssueToken(user));
        return client;
    }

    private static Task<HttpResponseMessage> EmailLogin(HttpClient client, string email) =>
        client.PostAsJsonAsync("/api/auth/login/email", new { email, password = IdentityTestData.TestPassword }, Ct);

    private static object Input(string username, string? email = null) => new
    {
        username, fullName = "New account", phoneNumber = "0900000000",
        email = email ?? $"{username}@example.test", password = IdentityTestData.TestPassword, role = "Admin"
    };

    private static object Profile() => new { fullName = "Changed", phoneNumber = "0900000000" };
}
