using Microsoft.EntityFrameworkCore;

namespace PetCare.API.Data;

/// <summary>
/// Quản lý kết nối và ánh xạ dữ liệu của hệ thống PetCare.
/// </summary>
public sealed class PetCareDbContext : DbContext
{
    public PetCareDbContext(
        DbContextOptions<PetCareDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Tự động đăng ký các cấu hình Entity trong Assembly.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(PetCareDbContext).Assembly);
    }
}