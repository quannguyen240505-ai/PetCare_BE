using Microsoft.AspNetCore.Identity;
using PetCare.API.Common;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Data.Seeders;

public sealed class DevelopmentUserSeeder(
    IHostEnvironment environment,
    IConfiguration configuration,
    IUserRepository userRepository,
    IPasswordHasher<User> passwordHasher)
{
    public async Task<int> SeedAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("Development user seeding is allowed only in Development.");
        }

        var password = configuration["DevelopmentSeed:Password"];
        if (password is null || !PasswordPolicy.IsValid(password))
        {
            throw new InvalidOperationException("Configure DevelopmentSeed:Password with a password that meets the password policy.");
        }

        var createdCount = 0;

        foreach (var role in Enum.GetValues<UserRole>())
        {
            var username = role.ToString().ToLowerInvariant();
            var email = $"{username}@petcare.test";

            // Tôn trọng tài khoản hiện có theo cả username và email khi chạy seed lại.
            if (await userRepository.GetByUsernameAsync(username, cancellationToken) is not null ||
                await userRepository.GetByEmailAsync(email, cancellationToken) is not null)
            {
                continue;
            }

            var now = DateTime.UtcNow;
            var user = new User
            {
                Username = username,
                FullName = $"Test {role}",
                Email = email,
                PhoneNumber = $"090000000{(int)role}",
                Role = role,
                EmailVerifiedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            };

            user.PasswordHash = passwordHasher.HashPassword(user, password);
            await userRepository.AddAsync(user, cancellationToken);
            createdCount++;
        }

        if (createdCount > 0)
        {
            await userRepository.SaveChangesAsync(cancellationToken);
        }

        return createdCount;
    }
}
