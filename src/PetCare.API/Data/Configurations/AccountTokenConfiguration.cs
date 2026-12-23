using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetCare.API.Entities;

namespace PetCare.API.Data.Configurations;

public sealed class AccountTokenConfiguration : IEntityTypeConfiguration<AccountToken>
{
    public void Configure(EntityTypeBuilder<AccountToken> builder)
    {
        builder.ToTable("AccountTokens", table =>
        {
            table.HasCheckConstraint(
                "CK_AccountTokens_TokenType",
                "[TokenType] COLLATE Latin1_General_100_BIN2 IN ('EmailVerification', 'PasswordReset', 'EmailChange') " +
                "AND DATALENGTH([TokenType]) = DATALENGTH(RTRIM([TokenType]))");

            table.HasCheckConstraint("CK_AccountTokens_ExpiresAt", "[ExpiresAt] > [CreatedAt]");
            table.HasCheckConstraint("CK_AccountTokens_FailedAttempts", "[FailedAttempts] BETWEEN 0 AND 5");
        });

        builder.HasKey(token => token.Id);

        builder.Property(token => token.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedOnAdd();

        builder.Property(token => token.UserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        // So sánh token hash theo mã ký tự để giữ nguyên phân biệt hoa/thường.
        builder.Property(token => token.TokenHash)
            .HasMaxLength(128)
            .IsUnicode(false)
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        builder.Property(token => token.TokenType)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(token => token.TargetEmail)
            .HasMaxLength(256)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(token => token.ExpiresAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(token => token.FailedAttempts).HasDefaultValue(0);

        builder.Property(token => token.UsedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.Property(token => token.RevokedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.Property(token => token.CreatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.HasIndex(token => token.TokenHash)
            .IsUnique()
            .HasDatabaseName("UX_AccountTokens_TokenHash");

        builder.HasIndex(token => new { token.UserId, token.TokenType })
            .HasDatabaseName("IX_AccountTokens_UserId_TokenType");

        builder.HasIndex(token => token.ExpiresAt)
            .HasDatabaseName("IX_AccountTokens_ExpiresAt");

        builder.HasOne(token => token.User)
            .WithMany(user => user.AccountTokens)
            .HasForeignKey(token => token.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.NoAction);
    }
}
