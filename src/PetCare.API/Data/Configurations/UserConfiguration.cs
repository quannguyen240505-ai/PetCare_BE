using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.Data.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users", table =>
        {
            // So sánh tên enum theo collation nhị phân và kiểm tra khoảng trắng cuối.
            table.HasCheckConstraint(
                "CK_Users_Role",
                "[Role] COLLATE Latin1_General_100_BIN2 IN ('Admin', 'Manager', 'Staff', 'Customer') " +
                "AND DATALENGTH([Role]) = DATALENGTH(RTRIM([Role]))");

            table.HasCheckConstraint(
                "CK_Users_Status",
                "[Status] COLLATE Latin1_General_100_BIN2 IN ('Active', 'Locked') " +
                "AND DATALENGTH([Status]) = DATALENGTH(RTRIM([Status]))");

            table.HasCheckConstraint("CK_Users_TokenVersion", "[TokenVersion] >= 0");
        });

        builder.HasKey(user => user.Id);

        // SQL Server provider sinh GUID cho khóa chính phía EF Core.
        builder.Property(user => user.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedOnAdd();

        // Unique index của Username và Email so sánh không phân biệt hoa/thường.
        builder.Property(user => user.Username)
            .HasMaxLength(50)
            .IsUnicode(false)
            .UseCollation("Latin1_General_100_CI_AS")
            .IsRequired();

        builder.Property(user => user.FullName)
            .HasMaxLength(100)
            .IsUnicode()
            .IsRequired();

        builder.Property(user => user.Email)
            .HasMaxLength(256)
            .IsUnicode()
            .UseCollation("Latin1_General_100_CI_AS")
            .IsRequired();

        builder.Property(user => user.PhoneNumber)
            .HasMaxLength(15)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(user => user.Address)
            .HasMaxLength(500)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(user => user.PasswordHash)
            .HasMaxLength(500)
            .IsUnicode()
            .IsRequired(false);

        // GoogleSubject là identifier phân biệt chữ hoa và chữ thường.
        builder.Property(user => user.GoogleSubject)
            .HasMaxLength(255)
            .IsUnicode(false)
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired(false);

        builder.Property(user => user.AvatarUrl)
            .HasMaxLength(500)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(user => user.EmailVerifiedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.Property(user => user.Role)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsUnicode(false)
            .IsRequired();

        // Sentinel Active giữ nguyên Locked và đưa giá trị enum 0 vào kiểm tra constraint.
        builder.Property(user => user.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsUnicode(false)
            .HasDefaultValue(UserStatus.Active)
            .HasSentinel(UserStatus.Active)
            .IsRequired();

        // Bảo vệ thao tác đổi mật khẩu trước các cập nhật tài khoản đồng thời.
        builder.Property(user => user.TokenVersion)
            .HasColumnType("int")
            .HasDefaultValue(0)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(user => user.MustChangePassword)
            .HasColumnType("bit")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(user => user.CreatedByUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired(false);

        builder.Property(user => user.CreatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(user => user.UpdatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(user => user.LastLoginAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.HasIndex(user => user.Username)
            .IsUnique()
            .HasDatabaseName("UX_Users_Username");

        builder.HasIndex(user => user.Email)
            .IsUnique()
            .HasDatabaseName("UX_Users_Email");

        builder.HasIndex(user => user.GoogleSubject)
            .IsUnique()
            .HasDatabaseName("UX_Users_GoogleSubject")
            .HasFilter("[GoogleSubject] IS NOT NULL");

        builder.HasOne(user => user.CreatedByUser)
            .WithMany(creator => creator.CreatedUsers)
            .HasForeignKey(user => user.CreatedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
