using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;

namespace PetCare.API.Extensions;

/// <summary>
/// Tập trung cấu hình Dependency Injection của hệ thống.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Database connection string is not configured.");
        }

        services.AddDbContext<PetCareDbContext>(options =>
        {
            options.UseSqlServer(connectionString);
        });

        return services;
    }
}