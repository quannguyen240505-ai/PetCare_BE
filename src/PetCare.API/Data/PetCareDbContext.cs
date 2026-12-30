using Microsoft.EntityFrameworkCore;
using PetCare.API.Entities;

namespace PetCare.API.Data;

/// <summary>
/// Quản lý kết nối và ánh xạ dữ liệu của hệ thống PetCare.
/// </summary>
public sealed class PetCareDbContext : DbContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<AccountToken> AccountTokens => Set<AccountToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<PetDocument> PetDocuments => Set<PetDocument>();
    public DbSet<PetVaccination> PetVaccinations => Set<PetVaccination>();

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
