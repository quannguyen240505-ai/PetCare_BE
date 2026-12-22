using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.FileProviders;
using PetCare.API.Data.Seeders;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests.Authentication;

public sealed class DevelopmentUserSeederTests
{
    [Fact]
    public async Task DevelopmentSeed_CreatesVerifiedUsersAndPreservesExistingPasswords()
    {
        var repository = new TestUserRepository();
        var seeder = CreateSeeder(repository, Environments.Development, IdentityTestData.TestPassword);
        var cancellationToken = TestContext.Current.CancellationToken;

        var createdCount = await seeder.SeedAsync(cancellationToken);

        Assert.Equal(4, createdCount);
        Assert.Equal(Enum.GetValues<UserRole>(), repository.Users.Select(user => user.Role).Order());
        var passwordHasher = new PasswordHasher<User>();

        Assert.All(repository.Users, user =>
        {
            Assert.NotEqual(Guid.Empty, user.Id);
            Assert.Equal(UserStatus.Active, user.Status);
            Assert.NotNull(user.EmailVerifiedAt);
            Assert.Equal(DateTimeKind.Utc, user.EmailVerifiedAt.Value.Kind);
            Assert.NotNull(user.PasswordHash);
            Assert.NotEqual(IdentityTestData.TestPassword, user.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success,
                passwordHasher.VerifyHashedPassword(user, user.PasswordHash, IdentityTestData.TestPassword));
        });

        var originalAccounts = repository.Users.ToDictionary(user => user.Id, user => user.PasswordHash);
        var repeatedSeeder = CreateSeeder(repository, Environments.Development, IdentityTestData.NewPassword);

        Assert.Equal(0, await repeatedSeeder.SeedAsync(cancellationToken));
        Assert.Equal(originalAccounts.Keys.Order(), repository.Users.Select(user => user.Id).Order());
        Assert.All(repository.Users, user => Assert.Equal(originalAccounts[user.Id], user.PasswordHash));
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task DevelopmentSeed_ExistingUsernameOrEmail_IsPreserved()
    {
        var existingAdminName = IdentityTestData.CreateUser(UserRole.Customer, "admin");
        var existingManagerEmail = IdentityTestData.CreateUser(UserRole.Customer, "another-user");
        existingManagerEmail.Email = "manager@petcare.test";
        var originalHash = existingAdminName.PasswordHash;
        var repository = new TestUserRepository(existingAdminName, existingManagerEmail);
        var seeder = CreateSeeder(repository, Environments.Development, IdentityTestData.NewPassword);

        Assert.Equal(2, await seeder.SeedAsync(TestContext.Current.CancellationToken));
        Assert.Equal(UserRole.Customer, existingAdminName.Role);
        Assert.Equal(originalHash, existingAdminName.PasswordHash);
        Assert.DoesNotContain(repository.Users, user => user.Role == UserRole.Admin || user.Role == UserRole.Manager);
        Assert.Contains(repository.Users, user => user.Username == "staff" && user.Role == UserRole.Staff);
        Assert.Contains(repository.Users, user => user.Username == "customer" && user.Role == UserRole.Customer);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Seed_OutsideDevelopment_IsRejected(string environmentName)
    {
        var repository = new TestUserRepository();
        var seeder = CreateSeeder(repository, environmentName, IdentityTestData.TestPassword);

        await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync(TestContext.Current.CancellationToken));
        Assert.Empty(repository.Users);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("weak")]
    public async Task DevelopmentSeed_MissingOrWeakConfiguredPassword_IsRejected(string? password)
    {
        var repository = new TestUserRepository();
        var seeder = CreateSeeder(repository, Environments.Development, password);

        await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync(TestContext.Current.CancellationToken));
        Assert.Empty(repository.Users);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    private static DevelopmentUserSeeder CreateSeeder(TestUserRepository repository, string environmentName, string? password)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DevelopmentSeed:Password"] = password })
            .Build();

        return new DevelopmentUserSeeder(new TestHostEnvironment(environmentName), configuration, repository, new PasswordHasher<User>());
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "PetCare.Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
