using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Staff;

public sealed class StaffSchedulesApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StaffSchedulesEndpoints_WithoutJwt_ReturnUnauthorized()
    {
        using var factory = new StaffTestApiFactory();
        using var client = factory.CreateClient();

        using var list = await client.GetAsync("/api/staff-schedules", Ct);
        using var me = await client.GetAsync("/api/staff-schedules/me", Ct);
        using var get = await client.GetAsync($"/api/staff-schedules/{Guid.NewGuid()}", Ct);
        using var post = await client.PostAsJsonAsync("/api/staff-schedules", new { }, Ct);
        using var put = await client.PutAsJsonAsync($"/api/staff-schedules/{Guid.NewGuid()}", new { }, Ct);
        using var delete = await client.DeleteAsync($"/api/staff-schedules/{Guid.NewGuid()}", Ct);

        Assert.All(new[] { list, me, get, post, put, delete }, response =>
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
    }

    [Theory]
    [InlineData(UserRole.Customer)]
    [InlineData(UserRole.Admin)]
    public async Task StaffSchedulesEndpoints_CustomerAndAdmin_ReturnForbidden(UserRole role)
    {
        var actor = IdentityTestData.CreateUser(role, role.ToString().ToLowerInvariant());
        var staff = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        using var factory = new StaffTestApiFactory(actor, staff);
        using var client = factory.CreateAuthenticatedClient(actor);

        using var list = await client.GetAsync("/api/staff-schedules", Ct);
        using var me = await client.GetAsync("/api/staff-schedules/me", Ct);
        using var get = await client.GetAsync($"/api/staff-schedules/{Guid.NewGuid()}", Ct);
        using var post = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "MORNING",
            workDate = "2027-01-10"
        }, Ct);
        using var put = await client.PutAsJsonAsync($"/api/staff-schedules/{Guid.NewGuid()}", new
        {
            shiftType = "MORNING",
            workDate = "2027-01-10"
        }, Ct);
        using var delete = await client.DeleteAsync($"/api/staff-schedules/{Guid.NewGuid()}", Ct);

        Assert.All(new[] { list, me, get, post, put, delete }, response =>
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
    }

    [Fact]
    public async Task Manager_CreateOvernightAdjacentOverlapAndInvalidSchedules_EnforcesAllBusinessRules()
    {
        var manager = IdentityTestData.CreateUser(UserRole.Manager, "manager1");
        var staff = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        using var factory = new StaffTestApiFactory(manager, staff);
        using var client = factory.CreateAuthenticatedClient(manager);

        // 1. Create MORNING shift (07:00-15:00 VN = 00:00-08:00 UTC)
        using var morning = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "MORNING",
            workDate = "2027-01-10",
            notes = "Front desk morning"
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, morning.StatusCode);
        var morningData = (await ApiResponseAssertions.ReadAsync(morning)).GetProperty("data");
        Assert.Equal("MORNING", morningData.GetProperty("shiftType").GetString());
        Assert.Equal("SCHEDULED", morningData.GetProperty("status").GetString());
        Assert.Equal("2027-01-10T00:00:00Z", morningData.GetProperty("startTimeUtc").GetString());
        Assert.Equal("2027-01-10T08:00:00Z", morningData.GetProperty("endTimeUtc").GetString());
        Assert.Equal("2027-01-10T07:00:00+07:00", morningData.GetProperty("startTimeLocal").GetString());
        Assert.Equal("2027-01-10T15:00:00+07:00", morningData.GetProperty("endTimeLocal").GetString());
        Assert.False(morningData.GetProperty("isOvernight").GetBoolean());
        Assert.False(morningData.TryGetProperty("passwordHash", out _));
        Assert.False(morningData.TryGetProperty("email", out _));

        // 2. Partial overlap (AFTERNOON 14:00-22:00 VN) -> 409
        using var partialOverlap = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "AFTERNOON",
            workDate = "2027-01-10"
        }, Ct);
        await ApiResponseAssertions.AssertErrorAsync(
            partialOverlap,
            HttpStatusCode.Conflict,
            "STAFF_SCHEDULE_OVERLAP",
            "The staff member already has an overlapping active schedule.");

        // 3. Adjacent custom shift 15:00-22:00 VN with break 18:00-18:30 VN -> 201
        using var adjacent = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "CUSTOM",
            startTime = "2027-01-10T15:00:00+07:00",
            endTime = "2027-01-10T22:00:00+07:00",
            breakStart = "2027-01-10T18:00:00+07:00",
            breakEnd = "2027-01-10T18:30:00+07:00"
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, adjacent.StatusCode);

        // 4. Overnight NIGHT shift 22:00 Day 10 -> 07:00 Day 11 VN -> 201
        using var night = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "NIGHT",
            workDate = "2027-01-10"
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, night.StatusCode);
        var nightData = (await ApiResponseAssertions.ReadAsync(night)).GetProperty("data");
        Assert.True(nightData.GetProperty("isOvernight").GetBoolean());
        Assert.Equal("2027-01-10T15:00:00Z", nightData.GetProperty("startTimeUtc").GetString());
        Assert.Equal("2027-01-11T00:00:00Z", nightData.GetProperty("endTimeUtc").GetString());

        // 5. Cross-day overlap on Day 11 06:00-14:00 VN -> 409
        using var crossDayOverlap = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "CUSTOM",
            startTime = "2027-01-11T06:00:00+07:00",
            endTime = "2027-01-11T14:00:00+07:00"
        }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, crossDayOverlap.StatusCode);

        // 6. Start == End -> 400
        using var equalRange = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "CUSTOM",
            startTime = "2027-01-12T07:00:00+07:00",
            endTime = "2027-01-12T07:00:00+07:00"
        }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, equalRange.StatusCode);

        // 7. End < Start -> 400
        using var reversedRange = await client.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff.Id,
            shiftType = "CUSTOM",
            startTime = "2027-01-12T15:00:00+07:00",
            endTime = "2027-01-12T07:00:00+07:00"
        }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, reversedRange.StatusCode);
    }

    [Fact]
    public async Task Manager_UpdateFilterAndCancel_AndStaffSelfOnlyAccess()
    {
        var manager = IdentityTestData.CreateUser(UserRole.Manager, "manager1");
        var staff1 = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        var staff2 = IdentityTestData.CreateUser(UserRole.Staff, "staff2");
        using var factory = new StaffTestApiFactory(manager, staff1, staff2);
        using var managerClient = factory.CreateAuthenticatedClient(manager);
        using var staff1Client = factory.CreateAuthenticatedClient(staff1);
        using var staff2Client = factory.CreateAuthenticatedClient(staff2);

        // Create schedules for staff1 (Day 10 Night) and staff2 (Day 11 Morning)
        using var s1Create = await managerClient.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff1.Id,
            shiftType = "NIGHT",
            workDate = "2027-01-10"
        }, Ct);
        var s1Id = (await ApiResponseAssertions.ReadAsync(s1Create)).GetProperty("data").GetProperty("id").GetGuid();

        using var s1Day11Create = await managerClient.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff1.Id,
            shiftType = "AFTERNOON",
            workDate = "2027-01-11"
        }, Ct);
        var s1AfternoonId = (await ApiResponseAssertions.ReadAsync(s1Day11Create)).GetProperty("data").GetProperty("id").GetGuid();

        using var s2Create = await managerClient.PostAsJsonAsync("/api/staff-schedules", new
        {
            staffId = staff2.Id,
            shiftType = "MORNING",
            workDate = "2027-01-11"
        }, Ct);
        var s2Id = (await ApiResponseAssertions.ReadAsync(s2Create)).GetProperty("data").GetProperty("id").GetGuid();

        // Filter by Vietnam workDate=2027-01-11 returns Day 10 NIGHT (runs until 07:00 Day 11) + Day 11 shifts = 3
        using var day11List = await managerClient.GetAsync("/api/staff-schedules?workDate=2027-01-11", Ct);
        Assert.Equal(HttpStatusCode.OK, day11List.StatusCode);
        var day11Data = (await ApiResponseAssertions.ReadAsync(day11List)).GetProperty("data");
        Assert.Equal(3, day11Data.GetProperty("total").GetInt32());

        // Filter by staffId=staff1&workDate=2027-01-11 returns 2
        using var staff1Day11 = await managerClient.GetAsync($"/api/staff-schedules?staffId={staff1.Id}&workDate=2027-01-11", Ct);
        Assert.Equal(2, (await ApiResponseAssertions.ReadAsync(staff1Day11)).GetProperty("data").GetProperty("total").GetInt32());

        // Staff1 /me sees ONLY staff1's schedules (even if passing staffId query param for staff2)
        using var staff1Me = await staff1Client.GetAsync($"/api/staff-schedules/me?staffId={staff2.Id}", Ct);
        Assert.Equal(HttpStatusCode.OK, staff1Me.StatusCode);
        var staff1MeData = (await ApiResponseAssertions.ReadAsync(staff1Me)).GetProperty("data");
        Assert.Equal(2, staff1MeData.GetProperty("total").GetInt32());
        foreach (var item in staff1MeData.GetProperty("items").EnumerateArray())
        {
            Assert.Equal(staff1.Id, item.GetProperty("staffId").GetGuid());
        }

        // Staff1 can GET own schedule by ID, cannot GET staff2's schedule, cannot call Manager endpoints
        using var ownDetail = await staff1Client.GetAsync($"/api/staff-schedules/{s1Id}", Ct);
        Assert.Equal(HttpStatusCode.OK, ownDetail.StatusCode);

        using var crossDetail = await staff1Client.GetAsync($"/api/staff-schedules/{s2Id}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, crossDetail.StatusCode);

        using var staffListAll = await staff1Client.GetAsync("/api/staff-schedules", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, staffListAll.StatusCode);

        using var staffPut = await staff1Client.PutAsJsonAsync($"/api/staff-schedules/{s1Id}", new
        {
            shiftType = "MORNING",
            workDate = "2027-01-12"
        }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, staffPut.StatusCode);

        using var staffDelete = await staff1Client.DeleteAsync($"/api/staff-schedules/{s1Id}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, staffDelete.StatusCode);

        // Manager update causing overlap -> 409
        using var badUpdate = await managerClient.PutAsJsonAsync($"/api/staff-schedules/{s1AfternoonId}", new
        {
            shiftType = "CUSTOM",
            startTime = "2027-01-11T06:00:00+07:00",
            endTime = "2027-01-11T15:00:00+07:00"
        }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, badUpdate.StatusCode);

        // Manager valid update -> 200
        using var goodUpdate = await managerClient.PutAsJsonAsync($"/api/staff-schedules/{s1AfternoonId}", new
        {
            shiftType = "CUSTOM",
            startTime = "2027-01-11T13:00:00+07:00",
            endTime = "2027-01-11T21:00:00+07:00",
            notes = "Shifted 1 hour earlier"
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, goodUpdate.StatusCode);

        // Manager cancel preserves history
        using var cancelled = await managerClient.DeleteAsync(
            $"/api/staff-schedules/{s1AfternoonId}?reason=Sick%20leave", Ct);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var cancelledData = (await ApiResponseAssertions.ReadAsync(cancelled)).GetProperty("data");
        Assert.Equal("CANCELLED", cancelledData.GetProperty("status").GetString());
        Assert.Equal("Sick leave", cancelledData.GetProperty("cancellationReason").GetString());

        // Filter by status=CANCELLED shows the preserved cancelled record
        using var cancelledFilter = await managerClient.GetAsync($"/api/staff-schedules?staffId={staff1.Id}&status=CANCELLED", Ct);
        Assert.Equal(1, (await ApiResponseAssertions.ReadAsync(cancelledFilter)).GetProperty("data").GetProperty("total").GetInt32());

        // Staff2 sees only staff2's 1 schedule
        using var staff2Me = await staff2Client.GetAsync("/api/staff-schedules/me", Ct);
        Assert.Equal(1, (await ApiResponseAssertions.ReadAsync(staff2Me)).GetProperty("data").GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task ConcurrentOverlappingScheduleCreation_AllowOnlyOneScheduledRecord()
    {
        var manager = IdentityTestData.CreateUser(UserRole.Manager, "manager1");
        var staff = IdentityTestData.CreateUser(UserRole.Staff, "staff1");
        using var factory = new StaffTestApiFactory(manager, staff);
        factory.Schedules.DelayInsideLock = TimeSpan.FromMilliseconds(40);

        using var client1 = factory.CreateAuthenticatedClient(manager);
        using var client2 = factory.CreateAuthenticatedClient(manager);

        var responses = await Task.WhenAll(
            client1.PostAsJsonAsync("/api/staff-schedules", new
            {
                staffId = staff.Id,
                shiftType = "MORNING",
                workDate = "2027-01-15"
            }, Ct),
            client2.PostAsJsonAsync("/api/staff-schedules", new
            {
                staffId = staff.Id,
                shiftType = "AFTERNOON",
                workDate = "2027-01-15"
            }, Ct));

        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
            var body = await ApiResponseAssertions.ReadAsync(conflict);
            Assert.Equal("STAFF_SCHEDULE_OVERLAP", body.GetProperty("errorCode").GetString());
            Assert.Single(factory.Schedules.Schedules, s => s.Status == StaffScheduleStatus.Scheduled);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task MustChangePasswordAndLockedSessions_AreRejectedOnFr04Endpoints()
    {
        var managerMustChange = IdentityTestData.CreateUser(UserRole.Manager, "manager_mcp");
        managerMustChange.MustChangePassword = true;
        var lockedStaff = IdentityTestData.CreateUser(UserRole.Staff, "staff_locked_jwt");
        lockedStaff.Status = UserStatus.Locked;
        var activeStaff = IdentityTestData.CreateUser(UserRole.Staff, "staff_active");

        using var factory = new StaffTestApiFactory(managerMustChange, lockedStaff, activeStaff);
        using var mcpClient = factory.CreateAuthenticatedClient(managerMustChange);
        using var lockedClient = factory.CreateAuthenticatedClient(lockedStaff);

        using var mcpSchedules = await mcpClient.GetAsync("/api/staff-schedules", Ct);
        using var mcpSkills = await mcpClient.GetAsync($"/api/staff/{activeStaff.Id}/skills", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, mcpSchedules.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, mcpSkills.StatusCode);

        using var lockedSchedules = await lockedClient.GetAsync("/api/staff-schedules/me", Ct);
        using var lockedSkills = await lockedClient.GetAsync("/api/staff/me/skills", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, lockedSchedules.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lockedSkills.StatusCode);
    }
}
