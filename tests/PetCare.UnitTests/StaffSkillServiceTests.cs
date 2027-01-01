using Microsoft.AspNetCore.Http;
using PetCare.API.DTOs.Staff;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;
using Xunit;

namespace PetCare.UnitTests;

public sealed class StaffSkillServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AssignAsync_ValidSkills_SucceedsAndRecordsAudit()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _, skillRepo) = CreateSut(manager, staff);

        var first = await service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest
        {
            SkillCode = "GROOMING",
            Notes = "  Certified groomer  "
        }, Ct);
        var second = await service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest
        {
            SkillCode = "DOG_CARE"
        }, Ct);

        Assert.Equal("GROOMING", first.SkillCode);
        Assert.Equal("Certified groomer", first.Notes);
        Assert.True(first.IsActive);
        Assert.Equal("Asia/Ho_Chi_Minh", first.TimeZone);
        Assert.Equal("DOG_CARE", second.SkillCode);
        Assert.Equal(2, skillRepo.Skills.Count);
        Assert.Equal(2, skillRepo.AuditLogs.Count);
        Assert.All(skillRepo.AuditLogs, log => Assert.Equal("STAFF_SKILL_ASSIGNED", log.Action));
    }

    [Fact]
    public async Task AssignAsync_DuplicateActiveSkill_ThrowsConflict()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _, _) = CreateSut(manager, staff);

        await service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest { SkillCode = "BATHING" }, Ct);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest { SkillCode = "BATHING" }, Ct));

        Assert.Equal(StatusCodes.Status409Conflict, error.StatusCode);
        Assert.Equal("STAFF_SKILL_ALREADY_EXISTS", error.ErrorCode);
    }

    [Theory]
    [InlineData("INVALID")]
    [InlineData("grooming")]
    [InlineData("")]
    public async Task AssignAsync_InvalidSkillCode_ThrowsBadRequest(string skillCode)
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _, _) = CreateSut(manager, staff);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest { SkillCode = skillCode }, Ct));

        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
        Assert.Equal("INVALID_STAFF_SKILL", error.ErrorCode);
    }

    [Fact]
    public async Task AssignAsync_MissingStaff_ThrowsNotFound()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var (service, _, _) = CreateSut(manager);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.AssignAsync(manager.Id, Guid.NewGuid(), new AssignStaffSkillRequest { SkillCode = "RECEPTION" }, Ct));

        Assert.Equal(StatusCodes.Status404NotFound, error.StatusCode);
        Assert.Equal("STAFF_NOT_FOUND", error.ErrorCode);
    }

    [Theory]
    [InlineData(UserRole.Customer)]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Admin)]
    public async Task AssignAsync_NonStaffRole_ThrowsBadRequest(UserRole targetRole)
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var target = CreateUser(targetRole, "target");
        var (service, _, _) = CreateSut(manager, target);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.AssignAsync(manager.Id, target.Id, new AssignStaffSkillRequest { SkillCode = "CASHIER" }, Ct));

        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
        Assert.Equal("USER_NOT_STAFF", error.ErrorCode);
    }

    [Fact]
    public async Task AssignAsync_LockedStaff_ThrowsConflict()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var lockedStaff = CreateUser(UserRole.Staff, "locked_staff", UserStatus.Locked);
        var (service, _, _) = CreateSut(manager, lockedStaff);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.AssignAsync(manager.Id, lockedStaff.Id, new AssignStaffSkillRequest { SkillCode = "HYGIENE" }, Ct));

        Assert.Equal(StatusCodes.Status409Conflict, error.StatusCode);
        Assert.Equal("STAFF_ACCOUNT_LOCKED", error.ErrorCode);
    }

    [Fact]
    public async Task DeactivateAsync_PreservesHistoryAndAllowsReassignment()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _, skillRepo) = CreateSut(manager, staff);

        var created = await service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest { SkillCode = "CAT_CARE" }, Ct);
        var deactivated = await service.DeactivateAsync(manager.Id, staff.Id, created.Id, Ct);

        Assert.False(deactivated.IsActive);
        Assert.Equal(manager.Id, deactivated.DeactivatedByUserId);
        Assert.NotNull(deactivated.DeactivatedAtUtc);
        Assert.NotNull(deactivated.DeactivatedAtLocal);

        var doubleDeactivate = await Assert.ThrowsAsync<AppException>(() =>
            service.DeactivateAsync(manager.Id, staff.Id, created.Id, Ct));
        Assert.Equal(StatusCodes.Status409Conflict, doubleDeactivate.StatusCode);
        Assert.Equal("STAFF_SKILL_ALREADY_INACTIVE", doubleDeactivate.ErrorCode);

        var activeOnly = await service.ListByStaffAsync(manager.Id, UserRole.Manager, staff.Id, false, Ct);
        var withHistory = await service.ListByStaffAsync(manager.Id, UserRole.Manager, staff.Id, true, Ct);
        Assert.Empty(activeOnly);
        Assert.Single(withHistory);

        var reassigned = await service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest { SkillCode = "CAT_CARE" }, Ct);
        Assert.NotEqual(created.Id, reassigned.Id);
        Assert.True(reassigned.IsActive);
        Assert.Equal(2, skillRepo.Skills.Count);
    }

    [Fact]
    public async Task ListByStaffAsync_EnforcesOwnershipAndRoleRules()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff1 = CreateUser(UserRole.Staff, "staff1");
        var staff2 = CreateUser(UserRole.Staff, "staff2");
        var admin = CreateUser(UserRole.Admin, "admin");
        var customer = CreateUser(UserRole.Customer, "customer");
        var (service, _, _) = CreateSut(manager, staff1, staff2, admin, customer);

        await service.AssignAsync(manager.Id, staff1.Id, new AssignStaffSkillRequest { SkillCode = "RECEPTION" }, Ct);

        var own = await service.ListByStaffAsync(staff1.Id, UserRole.Staff, staff1.Id, false, Ct);
        Assert.Single(own);

        var byManager = await service.ListByStaffAsync(manager.Id, UserRole.Manager, staff1.Id, false, Ct);
        Assert.Single(byManager);

        var crossStaff = await Assert.ThrowsAsync<AppException>(() =>
            service.ListByStaffAsync(staff2.Id, UserRole.Staff, staff1.Id, false, Ct));
        Assert.Equal(StatusCodes.Status403Forbidden, crossStaff.StatusCode);

        var byAdmin = await Assert.ThrowsAsync<AppException>(() =>
            service.ListByStaffAsync(admin.Id, UserRole.Admin, staff1.Id, false, Ct));
        Assert.Equal(StatusCodes.Status403Forbidden, byAdmin.StatusCode);

        var byCustomer = await Assert.ThrowsAsync<AppException>(() =>
            service.ListByStaffAsync(customer.Id, UserRole.Customer, staff1.Id, false, Ct));
        Assert.Equal(StatusCodes.Status403Forbidden, byCustomer.StatusCode);
    }

    [Fact]
    public async Task AssignAsync_ConcurrentDuplicateRequests_OnlyOneSucceeds()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _, skillRepo) = CreateSut(manager, staff);
        skillRepo.DelayInsideLock = TimeSpan.FromMilliseconds(40);

        var tasks = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(async () =>
            {
                try
                {
                    await service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest { SkillCode = "GROOMING" }, Ct);
                    return (Success: true, ErrorCode: (string?)null);
                }
                catch (AppException ex)
                {
                    return (Success: false, ErrorCode: ex.ErrorCode);
                }
            }, Ct))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(results, r => r.Success);
        var failed = Assert.Single(results, r => !r.Success);
        Assert.Equal("STAFF_SKILL_ALREADY_EXISTS", failed.ErrorCode);
        Assert.Single(skillRepo.Skills, s => s.IsActive);
    }

    private static (StaffSkillService Service, FakeUserRepo Users, FakeStaffSkillRepo Skills) CreateSut(params User[] users)
    {
        var userRepo = new FakeUserRepo(users);
        var skillRepo = new FakeStaffSkillRepo(userRepo);
        return (new StaffSkillService(userRepo, skillRepo), userRepo, skillRepo);
    }

    private static User CreateUser(UserRole role, string username, UserStatus status = UserStatus.Active) => new()
    {
        Id = Guid.NewGuid(),
        Username = username,
        FullName = $"Test {username}",
        Email = $"{username}@example.test",
        PhoneNumber = "0900000000",
        Role = role,
        Status = status,
        EmailVerifiedAt = DateTime.UtcNow
    };

    private sealed class FakeUserRepo(params User[] users) : IUserRepository
    {
        public List<User> Users { get; } = [.. users];
        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct, bool trackChanges = false) =>
            Task.FromResult(Users.SingleOrDefault(u => u.Id == id));
        public Task<User?> GetByUsernameAsync(string username, CancellationToken ct, bool trackChanges = false) =>
            Task.FromResult(Users.SingleOrDefault(u => u.Username == username));
        public Task<User?> GetByEmailAsync(string email, CancellationToken ct, bool trackChanges = false) =>
            Task.FromResult(Users.SingleOrDefault(u => u.Email == email));
        public Task<User?> GetByGoogleSubjectAsync(string subject, CancellationToken ct) =>
            Task.FromResult(Users.SingleOrDefault(u => u.GoogleSubject == subject));
        public Task AddAsync(User user, CancellationToken ct) { Users.Add(user); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SavePasswordChangeAsync(AuditLog auditLog, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeStaffSkillRepo(FakeUserRepo users) : IStaffSkillRepository
    {
        private readonly SemaphoreSlim _lock = new(1, 1);
        public List<StaffSkill> Skills { get; } = [];
        public List<AuditLog> AuditLogs { get; } = [];
        public TimeSpan DelayInsideLock { get; set; } = TimeSpan.Zero;

        public Task<IReadOnlyList<StaffSkill>> ListByStaffAsync(Guid staffUserId, bool includeInactive, CancellationToken ct)
        {
            IReadOnlyList<StaffSkill> items = Skills
                .Where(s => s.StaffUserId == staffUserId && (includeInactive || s.IsActive))
                .OrderByDescending(s => s.IsActive)
                .ThenBy(s => s.SkillCode)
                .ToArray();
            return Task.FromResult(items);
        }

        public Task<StaffSkill?> GetByIdAsync(Guid staffUserId, Guid skillId, bool trackChanges, CancellationToken ct) =>
            Task.FromResult(Skills.SingleOrDefault(s => s.Id == skillId && s.StaffUserId == staffUserId));

        public Task<bool> ExistsActiveSkillAsync(Guid staffUserId, StaffSkillCode skillCode, CancellationToken ct) =>
            Task.FromResult(Skills.Any(s => s.StaffUserId == staffUserId && s.SkillCode == skillCode && s.IsActive));

        public async Task<T> WithStaffLockAsync<T>(Guid staffUserId, Func<User?, Task<T>> work, CancellationToken ct)
        {
            await _lock.WaitAsync(ct);
            try
            {
                if (DelayInsideLock > TimeSpan.Zero)
                {
                    await Task.Delay(DelayInsideLock, ct);
                }

                var user = await users.GetByIdAsync(staffUserId, ct);
                return await work(user);
            }
            finally
            {
                _lock.Release();
            }
        }

        public Task AddAsync(StaffSkill skill, CancellationToken ct)
        {
            Skills.Add(skill);
            return Task.CompletedTask;
        }

        public Task SaveAsync(AuditLog? auditLog, CancellationToken ct)
        {
            if (auditLog is not null)
            {
                AuditLogs.Add(auditLog);
            }

            return Task.CompletedTask;
        }
    }
}
