using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.API.DTOs.Staff;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Implementations;
using PetCare.API.Services.Implementations;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Staff;

/// <summary>
/// Kiểm thử tích hợp SQL Server thực tế cho ràng buộc schema, transaction và concurrency (UPDLOCK, HOLDLOCK).
/// Chỉ chạy khi biến môi trường PETCARE_QA_SQLSERVER_CONNECTION trỏ tới database QA độc lập được phê duyệt.
/// </summary>
public sealed class StaffManagementSqlServerQaTests
{
    private const string QaConnectionEnvVar = "PETCARE_QA_SQLSERVER_CONNECTION";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SqlServerQa_ConcurrentSkillAndScheduleWrites_EnforceConstraintsAndLocks()
    {
        var baseConnectionString = Environment.GetEnvironmentVariable(QaConnectionEnvVar);
        if (string.IsNullOrWhiteSpace(baseConnectionString))
        {
            Assert.Skip(
                $"Skipped real SQL Server QA verification: set {QaConnectionEnvVar} to an isolated QA SQL Server database after migration approval.");
        }

        var builder = new SqlConnectionStringBuilder(baseConnectionString)
        {
            InitialCatalog = $"PetCare_FR04_QA_{Guid.NewGuid():N}"
        };
        var options = new DbContextOptionsBuilder<PetCareDbContext>()
            .UseSqlServer(builder.ConnectionString)
            .Options;

        await using var setupContext = new PetCareDbContext(options);
        try
        {
            await setupContext.Database.EnsureCreatedAsync(Ct);

            var manager = IdentityTestData.CreateUser(UserRole.Manager, "qa_manager");
            var staff = IdentityTestData.CreateUser(UserRole.Staff, "qa_staff");
            setupContext.Users.AddRange(manager, staff);
            await setupContext.SaveChangesAsync(Ct);

            // 1. Concurrent duplicate skill insertion against real SQL Server (UPDLOCK, HOLDLOCK + filtered unique index)
            var skillTasks = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
            {
                await using var db = new PetCareDbContext(options);
                var service = new StaffSkillService(new UserRepository(db), new StaffSkillRepository(db));
                try
                {
                    await service.AssignAsync(manager.Id, staff.Id, new AssignStaffSkillRequest { SkillCode = "GROOMING" }, Ct);
                    return (Success: true, ErrorCode: (string?)null);
                }
                catch (AppException ex)
                {
                    return (Success: false, ErrorCode: ex.ErrorCode);
                }
            }, Ct));

            var skillResults = await Task.WhenAll(skillTasks);
            Assert.Single(skillResults, r => r.Success);
            Assert.Single(skillResults, r => !r.Success && r.ErrorCode == "STAFF_SKILL_ALREADY_EXISTS");

            // 2. Concurrent overlapping schedule creation against real SQL Server (UPDLOCK, HOLDLOCK)
            var scheduleTasks = new[]
            {
                new CreateStaffScheduleRequest { StaffId = staff.Id, ShiftType = "MORNING", WorkDate = new DateOnly(2027, 1, 20) },
                new CreateStaffScheduleRequest { StaffId = staff.Id, ShiftType = "AFTERNOON", WorkDate = new DateOnly(2027, 1, 20) }
            }.Select(req => Task.Run(async () =>
            {
                await using var db = new PetCareDbContext(options);
                var service = new StaffScheduleService(new StaffScheduleRepository(db));
                try
                {
                    await service.CreateAsync(manager.Id, req, Ct);
                    return (Success: true, ErrorCode: (string?)null);
                }
                catch (AppException ex)
                {
                    return (Success: false, ErrorCode: ex.ErrorCode);
                }
            }, Ct));

            var scheduleResults = await Task.WhenAll(scheduleTasks);
            Assert.Single(scheduleResults, r => r.Success);
            Assert.Single(scheduleResults, r => !r.Success && r.ErrorCode == "STAFF_SCHEDULE_OVERLAP");

            // 3. Direct DB CHECK constraint verification on StaffSchedules ([EndTimeUtc] > [StartTimeUtc])
            await using var checkDb = new PetCareDbContext(options);
            checkDb.StaffSchedules.Add(new StaffSchedule
            {
                Id = Guid.NewGuid(),
                StaffUserId = staff.Id,
                ShiftType = StaffShiftType.Custom,
                Status = StaffScheduleStatus.Scheduled,
                StartTimeUtc = new DateTime(2027, 1, 25, 10, 0, 0, DateTimeKind.Utc),
                EndTimeUtc = new DateTime(2027, 1, 25, 9, 0, 0, DateTimeKind.Utc),
                CreatedByUserId = manager.Id
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => checkDb.SaveChangesAsync(Ct));
        }
        finally
        {
            await setupContext.Database.EnsureDeletedAsync(Ct);
        }
    }
}
