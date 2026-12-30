using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PetCare.API.Data;
using PetCare.API.Entities;
using Xunit;

namespace PetCare.IntegrationTests.Data;

public sealed class PetModelConfigurationTests
{
    [Fact]
    public void PetMappingAndMigrationKeepOwnershipAndDoNotConnectToSqlServer()
    {
        var options = new DbContextOptionsBuilder<PetCareDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=PetCareModelTests;Integrated Security=True;Connect Timeout=1;")
            .Options;
        using var db = new PetCareDbContext(options);
        var pet = db.Model.FindEntityType(typeof(Pet));
        Assert.NotNull(pet);
        Assert.Equal("Pets", pet.GetTableName());
        Assert.Equal("decimal(7,3)", pet.FindProperty(nameof(Pet.WeightKg))!.GetColumnType());
        Assert.Equal(80, pet.FindProperty(nameof(Pet.CustomSpecies))!.GetMaxLength());
        var rowVersion = pet.FindProperty(nameof(Pet.RowVersion));
        Assert.NotNull(rowVersion);
        Assert.True(rowVersion.IsConcurrencyToken);
        Assert.Equal("rowversion", rowVersion.GetColumnType());
        Assert.Contains(pet.GetForeignKeys(), fk =>
            fk.Properties.Single().Name == nameof(Pet.OwnerUserId) &&
            fk.DeleteBehavior == DeleteBehavior.Restrict &&
            fk.PrincipalEntityType.ClrType == typeof(User));
        Assert.Contains(pet.GetIndexes(), index => index.Properties.Select(property => property.Name)
            .SequenceEqual([nameof(Pet.OwnerUserId), nameof(Pet.DeletedAt), nameof(Pet.Name)]));

        var migrations = db.Database.GetMigrations().ToArray();
        var initialPets = Array.FindIndex(migrations, migration => migration.EndsWith("_AddPetsFr02", StringComparison.Ordinal));
        var migrator = db.GetService<IMigrator>();
        var script = migrator.GenerateScript(migrations[initialPets - 1], migrations[initialPets]);
        Assert.Contains("CREATE TABLE [Pets]", script, StringComparison.Ordinal);
        Assert.Contains("FK_Pets_Users_OwnerUserId", script, StringComparison.Ordinal);
        Assert.DoesNotContain("ALTER TABLE [Users]", script, StringComparison.Ordinal);
        var upgrade = migrator.GenerateScript(migrations[initialPets], migrations[^1]);
        Assert.Contains("ADD [CustomSpecies] nvarchar(80) NULL", upgrade, StringComparison.Ordinal);
        Assert.Contains("ALTER COLUMN [WeightKg] decimal(7,3)", upgrade, StringComparison.Ordinal);
        Assert.DoesNotContain("DROP TABLE", upgrade, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.Closed, db.Database.GetDbConnection().State);
    }
}
