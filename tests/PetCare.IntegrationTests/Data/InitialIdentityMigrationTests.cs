using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using PetCare.API.Data;
using PetCare.API.Entities;
using PetCare.API.Migrations;
using Xunit;

namespace PetCare.IntegrationTests.Data;

public sealed class InitialIdentityMigrationTests
{
    [Fact]
    public void InitialIdentityMigration_CreatesApprovedTablesAndProtectsTokenVersion()
    {
        var options = new DbContextOptionsBuilder<PetCareDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=PetCareIdentityMigrationTests;Integrated Security=True;Connect Timeout=1;")
            .Options;
        using var context = new PetCareDbContext(options);

        Assert.Contains(context.Database.GetMigrations(), name => name.EndsWith("_InitialIdentity", StringComparison.Ordinal));

        var operations = new InitialIdentity().UpOperations;
        var tables = operations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(new[] { "AccountTokens", "AuditLogs", "Users" },
            tables.Select(table => table.Name).Order(StringComparer.Ordinal));
        Assert.Equal(36, tables.Sum(table => table.Columns.Count));
        Assert.All(operations, operation => Assert.True(operation is CreateTableOperation or CreateIndexOperation));

        var user = context.Model.FindEntityType(typeof(User));
        Assert.NotNull(user);
        var tokenVersion = user.FindProperty(nameof(User.TokenVersion));
        Assert.NotNull(tokenVersion);
        Assert.True(tokenVersion.IsConcurrencyToken);
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }
}
