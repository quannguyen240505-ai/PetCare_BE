using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetCare.API.Migrations
{
    /// <inheritdoc />
    public partial class AddPetsFr02 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Pets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Species = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Breed = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Sex = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                    EstimatedAgeMonths = table.Column<int>(type: "int", nullable: true),
                    WeightKg = table.Column<decimal>(type: "decimal(6,2)", nullable: true),
                    PhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Color = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IdentifyingMarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MicrochipNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsNeutered = table.Column<bool>(type: "bit", nullable: true),
                    DietaryRequirements = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Allergies = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    VaccinationNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DocumentUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HealthNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    BehaviorNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Medications = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ParasitePrevention = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    VeterinaryContact = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CareInstructions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pets", x => x.Id);
                    table.CheckConstraint("CK_Pets_AgeSource", "[DateOfBirth] IS NULL OR [EstimatedAgeMonths] IS NULL");
                    table.CheckConstraint("CK_Pets_EstimatedAgeMonths", "[EstimatedAgeMonths] IS NULL OR ([EstimatedAgeMonths] >= 0 AND [EstimatedAgeMonths] <= 360)");
                    table.CheckConstraint("CK_Pets_Sex", "[Sex] IS NULL OR [Sex] IN ('Male', 'Female', 'Unknown')");
                    table.CheckConstraint("CK_Pets_Species", "[Species] IN ('Dog', 'Cat')");
                    table.CheckConstraint("CK_Pets_WeightKg", "[WeightKg] IS NULL OR ([WeightKg] > 0 AND [WeightKg] <= 250)");
                    table.ForeignKey(
                        name: "FK_Pets_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Pets_OwnerUserId_DeletedAt_Name",
                table: "Pets",
                columns: new[] { "OwnerUserId", "DeletedAt", "Name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Pets");
        }
    }
}
