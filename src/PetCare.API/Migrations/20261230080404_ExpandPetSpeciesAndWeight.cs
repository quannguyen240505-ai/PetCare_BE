using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetCare.API.Migrations
{
    /// <inheritdoc />
    public partial class ExpandPetSpeciesAndWeight : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "CK_Pets_WeightKg", table: "Pets");
            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_Species",
                table: "Pets");

            migrationBuilder.AlterColumn<decimal>(
                name: "WeightKg",
                table: "Pets",
                type: "decimal(7,3)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(6,2)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomSpecies",
                table: "Pets",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_CustomSpecies",
                table: "Pets",
                sql: "([Species] = 'Other' AND [CustomSpecies] IS NOT NULL AND LEN(LTRIM([CustomSpecies])) > 0) OR ([Species] <> 'Other' AND [CustomSpecies] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_Species",
                table: "Pets",
                sql: "[Species] COLLATE Latin1_General_100_BIN2 IN ('Dog', 'Cat', 'Rabbit', 'Hamster', 'Bird', 'Turtle', 'Fish', 'GuineaPig', 'Ferret', 'Other') AND DATALENGTH([Species]) = DATALENGTH(RTRIM([Species]))");

            migrationBuilder.AddCheckConstraint(name: "CK_Pets_WeightKg", table: "Pets",
                sql: "[WeightKg] IS NULL OR ([WeightKg] > 0 AND [WeightKg] <= 250)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [Pets] WHERE [Species] NOT IN ('Dog', 'Cat') OR [WeightKg] <> ROUND([WeightKg], 2))
                    THROW 50002, 'The previous pet schema cannot represent all existing profiles.', 1;
                """);
            migrationBuilder.DropCheckConstraint(name: "CK_Pets_WeightKg", table: "Pets");
            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_CustomSpecies",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_Species",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "CustomSpecies",
                table: "Pets");

            migrationBuilder.AlterColumn<decimal>(
                name: "WeightKg",
                table: "Pets",
                type: "decimal(6,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(7,3)",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_Species",
                table: "Pets",
                sql: "[Species] IN ('Dog', 'Cat')");
            migrationBuilder.AddCheckConstraint(name: "CK_Pets_WeightKg", table: "Pets",
                sql: "[WeightKg] IS NULL OR ([WeightKg] > 0 AND [WeightKg] <= 250)");
        }
    }
}
