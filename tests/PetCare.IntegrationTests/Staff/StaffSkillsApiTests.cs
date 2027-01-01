using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Staff;

public sealed class StaffSkillsApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StaffSkillsEndpoints_WithoutJwt_ReturnUnauthorized()
    {
        var staff = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        using var factory = new StaffTestApiFactory(staff);
        using var client = factory.CreateClient();

        using var me = await client.GetAsync("/api/staff/me/skills", Ct);
        using var get = await client.GetAsync($"/api/staff/{staff.Id}/skills", Ct);
        using var post = await client.PostAsJsonAsync($"/api/staff/{staff.Id}/skills", new { skillCode = "GROOMING" }, Ct);
        using var delete = await client.DeleteAsync($"/api/staff/{staff.Id}/skills/{Guid.NewGuid()}", Ct);

        Assert.All(new[] { me, get, post, delete }, response =>
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
    }

    [Theory]
    [InlineData(UserRole.Customer)]
    [InlineData(UserRole.Admin)]
    public async Task StaffSkillsEndpoints_CustomerAndAdmin_ReturnForbidden(UserRole role)
    {
        var actor = IdentityTestData.CreateUser(role, role.ToString().ToLowerInvariant());
        var staff = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        using var factory = new StaffTestApiFactory(actor, staff);
        using var client = factory.CreateAuthenticatedClient(actor);

        using var me = await client.GetAsync("/api/staff/me/skills", Ct);
        using var get = await client.GetAsync($"/api/staff/{staff.Id}/skills", Ct);
        using var post = await client.PostAsJsonAsync($"/api/staff/{staff.Id}/skills", new { skillCode = "RECEPTION" }, Ct);
        using var delete = await client.DeleteAsync($"/api/staff/{staff.Id}/skills/{Guid.NewGuid()}", Ct);

        Assert.All(new[] { me, get, post, delete }, response =>
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
    }

    [Fact]
    public async Task Manager_AssignListAndDeactivateSkills_PreservesHistoryAndEnforcesBusinessRules()
    {
        var manager = IdentityTestData.CreateUser(UserRole.Manager, "manager1");
        var staff = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        var lockedStaff = IdentityTestData.CreateUser(UserRole.Staff, "staff_locked");
        lockedStaff.Status = UserStatus.Locked;
        var customer = IdentityTestData.CreateUser(UserRole.Customer, "customer1");

        using var factory = new StaffTestApiFactory(manager, staff, lockedStaff, customer);
        using var managerClient = factory.CreateAuthenticatedClient(manager);

        // Assign valid skills
        using var assign1 = await managerClient.PostAsJsonAsync(
            $"/api/staff/{staff.Id}/skills",
            new { skillCode = "GROOMING", notes = "Senior groomer" }, Ct);
        Assert.Equal(HttpStatusCode.Created, assign1.StatusCode);
        var assign1Body = await ApiResponseAssertions.ReadAsync(assign1);
        var skillData = assign1Body.GetProperty("data");
        var skillId = skillData.GetProperty("id").GetGuid();
        Assert.Equal("GROOMING", skillData.GetProperty("skillCode").GetString());
        Assert.True(skillData.GetProperty("isActive").GetBoolean());
        Assert.Equal("Asia/Ho_Chi_Minh", skillData.GetProperty("timeZone").GetString());
        Assert.False(skillData.TryGetProperty("passwordHash", out _));
        Assert.False(skillData.TryGetProperty("email", out _));

        using var assign2 = await managerClient.PostAsJsonAsync(
            $"/api/staff/{staff.Id}/skills",
            new { skillCode = "BATHING" }, Ct);
        Assert.Equal(HttpStatusCode.Created, assign2.StatusCode);

        // Duplicate active skill -> 409
        using var duplicate = await managerClient.PostAsJsonAsync(
            $"/api/staff/{staff.Id}/skills",
            new { skillCode = "GROOMING" }, Ct);
        await ApiResponseAssertions.AssertErrorAsync(
            duplicate,
            HttpStatusCode.Conflict,
            "STAFF_SKILL_ALREADY_EXISTS",
            "The staff member already has this active skill.");

        // Invalid skill code -> 400
        using var invalidSkill = await managerClient.PostAsJsonAsync(
            $"/api/staff/{staff.Id}/skills",
            new { skillCode = "SURGERY" }, Ct);
        await ApiResponseAssertions.AssertErrorAsync(
            invalidSkill,
            HttpStatusCode.BadRequest,
            "INVALID_STAFF_SKILL",
            "Invalid staff skill code.");

        // Missing skillCode -> 400 VALIDATION_ERROR
        using var validationError = await managerClient.PostAsJsonAsync(
            $"/api/staff/{staff.Id}/skills",
            new { skillCode = "" }, Ct);
        var validationBody = await ApiResponseAssertions.ReadAsync(validationError);
        Assert.Equal(HttpStatusCode.BadRequest, validationError.StatusCode);
        Assert.Equal("VALIDATION_ERROR", validationBody.GetProperty("errorCode").GetString());
        Assert.Equal(JsonValueKind.Object, validationBody.GetProperty("errors").ValueKind);

        // Non-existent staff -> 404
        using var missingStaff = await managerClient.PostAsJsonAsync(
            $"/api/staff/{Guid.NewGuid()}/skills",
            new { skillCode = "RECEPTION" }, Ct);
        await ApiResponseAssertions.AssertErrorAsync(
            missingStaff,
            HttpStatusCode.NotFound,
            "STAFF_NOT_FOUND",
            "Staff account not found.");

        // Non-staff user -> 400
        using var nonStaff = await managerClient.PostAsJsonAsync(
            $"/api/staff/{customer.Id}/skills",
            new { skillCode = "RECEPTION" }, Ct);
        await ApiResponseAssertions.AssertErrorAsync(
            nonStaff,
            HttpStatusCode.BadRequest,
            "USER_NOT_STAFF",
            "Target account does not belong to the Staff role.");

        // Locked staff -> 409
        using var locked = await managerClient.PostAsJsonAsync(
            $"/api/staff/{lockedStaff.Id}/skills",
            new { skillCode = "RECEPTION" }, Ct);
        await ApiResponseAssertions.AssertErrorAsync(
            locked,
            HttpStatusCode.Conflict,
            "STAFF_ACCOUNT_LOCKED",
            "Target staff account is locked.");

        // Deactivate skill preserves historical record
        using var deactivated = await managerClient.DeleteAsync(
            $"/api/staff/{staff.Id}/skills/{skillId}", Ct);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        var deactivatedData = (await ApiResponseAssertions.ReadAsync(deactivated)).GetProperty("data");
        Assert.False(deactivatedData.GetProperty("isActive").GetBoolean());
        Assert.Equal(manager.Id, deactivatedData.GetProperty("deactivatedByUserId").GetGuid());

        // Active list now returns 1; includeInactive returns 2
        using var activeList = await managerClient.GetAsync($"/api/staff/{staff.Id}/skills", Ct);
        var activeItems = (await ApiResponseAssertions.ReadAsync(activeList)).GetProperty("data");
        Assert.Equal(1, activeItems.GetArrayLength());

        using var allList = await managerClient.GetAsync($"/api/staff/{staff.Id}/skills?includeInactive=true", Ct);
        var allItems = (await ApiResponseAssertions.ReadAsync(allList)).GetProperty("data");
        Assert.Equal(2, allItems.GetArrayLength());

        Assert.Contains(factory.Users.AuditLogs, log => log.Action == "STAFF_SKILL_ASSIGNED");
        Assert.Contains(factory.Users.AuditLogs, log => log.Action == "STAFF_SKILL_DEACTIVATED");
    }

    [Fact]
    public async Task Staff_CanViewOwnSkillsOnly_CannotViewOtherStaffOrMutate()
    {
        var manager = IdentityTestData.CreateUser(UserRole.Manager, "manager1");
        var staff1 = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        var staff2 = IdentityTestData.CreateUser(UserRole.Staff, "staff2");
        using var factory = new StaffTestApiFactory(manager, staff1, staff2);
        using var managerClient = factory.CreateAuthenticatedClient(manager);
        using var staff1Client = factory.CreateAuthenticatedClient(staff1);

        using var created = await managerClient.PostAsJsonAsync(
            $"/api/staff/{staff1.Id}/skills",
            new { skillCode = "DOG_CARE" }, Ct);
        var skillId = (await ApiResponseAssertions.ReadAsync(created)).GetProperty("data").GetProperty("id").GetGuid();

        using var ownViaMe = await staff1Client.GetAsync("/api/staff/me/skills", Ct);
        Assert.Equal(HttpStatusCode.OK, ownViaMe.StatusCode);
        Assert.Equal(1, (await ApiResponseAssertions.ReadAsync(ownViaMe)).GetProperty("data").GetArrayLength());

        using var ownViaId = await staff1Client.GetAsync($"/api/staff/{staff1.Id}/skills", Ct);
        Assert.Equal(HttpStatusCode.OK, ownViaId.StatusCode);

        using var otherStaff = await staff1Client.GetAsync($"/api/staff/{staff2.Id}/skills", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, otherStaff.StatusCode);

        using var tryPost = await staff1Client.PostAsJsonAsync(
            $"/api/staff/{staff1.Id}/skills",
            new { skillCode = "CAT_CARE" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, tryPost.StatusCode);

        using var tryDelete = await staff1Client.DeleteAsync(
            $"/api/staff/{staff1.Id}/skills/{skillId}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, tryDelete.StatusCode);
    }

    [Fact]
    public async Task ConcurrentSkillAssignmentRequests_AllowOnlyOneActiveRecord()
    {
        var manager = IdentityTestData.CreateUser(UserRole.Manager, "manager1");
        var staff = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        using var factory = new StaffTestApiFactory(manager, staff);
        factory.Skills.DelayInsideLock = TimeSpan.FromMilliseconds(40);

        using var client1 = factory.CreateAuthenticatedClient(manager);
        using var client2 = factory.CreateAuthenticatedClient(manager);

        var responses = await Task.WhenAll(
            client1.PostAsJsonAsync($"/api/staff/{staff.Id}/skills", new { skillCode = "CASHIER" }, Ct),
            client2.PostAsJsonAsync($"/api/staff/{staff.Id}/skills", new { skillCode = "CASHIER" }, Ct));

        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
            var body = await ApiResponseAssertions.ReadAsync(conflict);
            Assert.Equal("STAFF_SKILL_ALREADY_EXISTS", body.GetProperty("errorCode").GetString());
            Assert.Single(factory.Skills.Skills, s => s.IsActive);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }
}
