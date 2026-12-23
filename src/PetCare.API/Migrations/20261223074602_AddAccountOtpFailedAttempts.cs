
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetCare.API.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountOtpFailedAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedAttempts",
                table: "AccountTokens",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_AccountTokens_FailedAttempts",
                table: "AccountTokens",
                sql: "[FailedAttempts] BETWEEN 0 AND 5");

            // Revoke legacy email verification and password reset tokens.
            migrationBuilder.Sql("""
                UPDATE [AccountTokens]
                SET [RevokedAt] = SYSUTCDATETIME()
                WHERE [TokenType] IN ('EmailVerification', 'PasswordReset')
                  AND [UsedAt] IS NULL
                  AND [RevokedAt] IS NULL
                  AND [TokenHash] NOT LIKE 'otp1:%';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_AccountTokens_FailedAttempts",
                table: "AccountTokens");

            migrationBuilder.DropColumn(
                name: "FailedAttempts",
                table: "AccountTokens");
        }
    }
}
