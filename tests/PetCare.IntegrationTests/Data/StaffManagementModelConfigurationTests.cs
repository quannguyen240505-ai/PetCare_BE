using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PetCare.API.Data;
using PetCare.API.Entities;
using PetCare.API.Enums;
using Xunit;

namespace PetCare.IntegrationTests.Data;

public sealed class StaffManagementModelConfigurationTests
{
    private const string TestConnectionString =
        "Server=127.0.0.1,1;Database=PetCareStaffModelTests;Integrated Security=True;Connect Timeout=1;";

    [Theory]
    [InlineData(typeof(StaffSkill), "StaffSkills")]
    [InlineData(typeof(StaffSchedule), "StaffSchedules")]
    public void StaffTables_HaveExpectedTableAndClientGeneratedGuidPrimaryKey(
        Type clrType,
        string tableName)
    {
        using var context = CreateContext();

        var entity = GetEntityType(context, clrType);
        var table = GetTable(entity);
        Assert.Equal(tableName, table.Name);

        var primaryKey = entity.FindPrimaryKey();
        Assert.NotNull(primaryKey);
        Assert.Equal($"PK_{tableName}", primaryKey.GetName());

        var id = Assert.Single(primaryKey.Properties);
        Assert.Equal("Id", id.Name);
        Assert.Equal(typeof(Guid), id.ClrType);
        Assert.Equal(ValueGenerated.OnAdd, id.ValueGenerated);
        Assert.Equal(SqlServerValueGenerationStrategy.None, id.GetValueGenerationStrategy());
        Assert.False(id.TryGetDefaultValue(out _));
        Assert.Null(id.GetDefaultValueSql());
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    [Theory]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.Id), "uniqueidentifier", null, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.StaffUserId), "uniqueidentifier", null, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.SkillCode), "varchar(30)", 30, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.IsActive), "bit", null, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.Notes), "nvarchar(500)", 500, true)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.AssignedByUserId), "uniqueidentifier", null, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.AssignedAt), "datetime2", null, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.DeactivatedByUserId), "uniqueidentifier", null, true)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.DeactivatedAt), "datetime2", null, true)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.CreatedAt), "datetime2", null, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.UpdatedAt), "datetime2", null, false)]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.RowVersion), "rowversion", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.Id), "uniqueidentifier", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.StaffUserId), "uniqueidentifier", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.ShiftType), "varchar(20)", 20, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.Status), "varchar(20)", 20, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.StartTimeUtc), "datetime2", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.EndTimeUtc), "datetime2", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.BreakStartUtc), "datetime2", null, true)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.BreakEndUtc), "datetime2", null, true)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.Notes), "nvarchar(500)", 500, true)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.CreatedByUserId), "uniqueidentifier", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.UpdatedByUserId), "uniqueidentifier", null, true)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.CancelledByUserId), "uniqueidentifier", null, true)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.CancelledAt), "datetime2", null, true)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.CancellationReason), "nvarchar(500)", 500, true)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.CreatedAt), "datetime2", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.UpdatedAt), "datetime2", null, false)]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.RowVersion), "rowversion", null, false)]
    public void StaffColumns_MatchSqlServerContract(
        Type clrType,
        string propertyName,
        string storeType,
        int? maxLength,
        bool isNullable)
    {
        using var context = CreateContext();
        var entity = GetEntityType(context, clrType);
        var property = GetProperty(entity, propertyName);
        var column = GetColumn(entity, propertyName);

        Assert.Equal(storeType, column.StoreType);
        Assert.Equal(maxLength, property.GetMaxLength());
        Assert.Equal(isNullable, property.IsNullable);
        Assert.Equal(isNullable, column.IsNullable);
    }

    [Theory]
    [InlineData(typeof(StaffSkill), "UX_StaffSkills_StaffUserId_SkillCode_Active", true, "[IsActive] = 1",
        new[] { nameof(StaffSkill.StaffUserId), nameof(StaffSkill.SkillCode) })]
    [InlineData(typeof(StaffSkill), "IX_StaffSkills_SkillCode_IsActive", false, null,
        new[] { nameof(StaffSkill.SkillCode), nameof(StaffSkill.IsActive) })]
    [InlineData(typeof(StaffSkill), "IX_StaffSkills_StaffUserId_IsActive", false, null,
        new[] { nameof(StaffSkill.StaffUserId), nameof(StaffSkill.IsActive) })]
    [InlineData(typeof(StaffSchedule), "IX_StaffSchedules_StaffUserId_StartTimeUtc_EndTimeUtc_Active", false, "[Status] = 'SCHEDULED'",
        new[] { nameof(StaffSchedule.StaffUserId), nameof(StaffSchedule.StartTimeUtc), nameof(StaffSchedule.EndTimeUtc) })]
    [InlineData(typeof(StaffSchedule), "IX_StaffSchedules_StaffUserId_Status_StartTimeUtc", false, null,
        new[] { nameof(StaffSchedule.StaffUserId), nameof(StaffSchedule.Status), nameof(StaffSchedule.StartTimeUtc) })]
    [InlineData(typeof(StaffSchedule), "IX_StaffSchedules_StartTimeUtc_EndTimeUtc_Active", false, "[Status] = 'SCHEDULED'",
        new[] { nameof(StaffSchedule.StartTimeUtc), nameof(StaffSchedule.EndTimeUtc) })]
    public void StaffIndexes_MatchColumnOrderUniquenessAndFilter(
        Type clrType,
        string indexName,
        bool isUnique,
        string? filter,
        string[] columnNames)
    {
        using var context = CreateContext();
        var entity = GetEntityType(context, clrType);
        var index = Assert.Single(entity.GetIndexes(), item => item.GetDatabaseName() == indexName);
        var tableIndex = Assert.Single(GetTable(entity).Indexes, item => item.Name == indexName);

        Assert.Equal(columnNames, index.Properties.Select(property => property.Name));
        Assert.Equal(columnNames, tableIndex.Columns.Select(column => column.Name));
        Assert.Equal(isUnique, index.IsUnique);
        Assert.Equal(filter, index.GetFilter());
        Assert.Equal(filter, tableIndex.Filter);
    }

    [Theory]
    [InlineData(typeof(StaffSkill), "CK_StaffSkills_SkillCode")]
    [InlineData(typeof(StaffSkill), "CK_StaffSkills_DeactivationState")]
    [InlineData(typeof(StaffSchedule), "CK_StaffSchedules_ShiftType")]
    [InlineData(typeof(StaffSchedule), "CK_StaffSchedules_Status")]
    [InlineData(typeof(StaffSchedule), "CK_StaffSchedules_TimeRange")]
    [InlineData(typeof(StaffSchedule), "CK_StaffSchedules_BreakRange")]
    [InlineData(typeof(StaffSchedule), "CK_StaffSchedules_CancellationState")]
    public void StaffCheckConstraints_AreRegistered(Type clrType, string constraintName)
    {
        using var context = CreateContext();
        var entity = GetEntityType(context, clrType);

        Assert.Single(entity.GetCheckConstraints(), item => item.Name == constraintName);
        Assert.Single(GetTable(entity).CheckConstraints, item => item.Name == constraintName);
    }

    [Fact]
    public void StaffForeignKeys_AllPointToUsersWithNoAction()
    {
        using var context = CreateContext();

        foreach (var clrType in new[] { typeof(StaffSkill), typeof(StaffSchedule) })
        {
            var entity = GetEntityType(context, clrType);
            var foreignKeys = entity.GetForeignKeys().ToArray();
            Assert.NotEmpty(foreignKeys);
            Assert.All(foreignKeys, fk =>
            {
                Assert.Equal(typeof(User), fk.PrincipalEntityType.ClrType);
                Assert.Equal(DeleteBehavior.NoAction, fk.DeleteBehavior);
            });

            var tableFks = GetTable(entity).ForeignKeyConstraints.ToArray();
            Assert.All(tableFks, fk =>
            {
                Assert.Equal("Users", fk.PrincipalTable.Name);
                Assert.Equal(ReferentialAction.NoAction, fk.OnDeleteAction);
            });
        }
    }

    [Theory]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.AssignedAt))]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.DeactivatedAt))]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.CreatedAt))]
    [InlineData(typeof(StaffSkill), nameof(StaffSkill.UpdatedAt))]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.StartTimeUtc))]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.EndTimeUtc))]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.BreakStartUtc))]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.BreakEndUtc))]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.CancelledAt))]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.CreatedAt))]
    [InlineData(typeof(StaffSchedule), nameof(StaffSchedule.UpdatedAt))]
    public void StaffTimestamps_EnforceUtcConverter(Type clrType, string propertyName)
    {
        using var context = CreateContext();
        var converter = GetConverter(context, clrType, propertyName);
        var utc = new DateTime(2027, 1, 10, 7, 0, 0, DateTimeKind.Utc);

        var toDb = Assert.IsType<DateTime>(converter.ConvertToProvider(utc));
        Assert.Equal(DateTimeKind.Utc, toDb.Kind);
        Assert.Equal(utc.Ticks, toDb.Ticks);

        Assert.Throws<ArgumentException>(() => converter.ConvertToProvider(DateTime.SpecifyKind(utc, DateTimeKind.Unspecified)));
        Assert.Throws<ArgumentException>(() => converter.ConvertToProvider(DateTime.SpecifyKind(utc, DateTimeKind.Local)));
    }

    [Fact]
    public void StaffEntities_ConfigureRowVersionAsConcurrencyToken()
    {
        using var context = CreateContext();

        foreach (var clrType in new[] { typeof(StaffSkill), typeof(StaffSchedule) })
        {
            var entity = GetEntityType(context, clrType);
            var rowVersion = GetProperty(entity, "RowVersion");
            Assert.True(rowVersion.IsConcurrencyToken);
            Assert.Equal(ValueGenerated.OnAddOrUpdate, rowVersion.ValueGenerated);
        }
    }

    [Fact]
    public void SqlServerProvider_GeneratesStaffDdlWithConstraintsFilteredIndexesAndNoCascade()
    {
        using var context = CreateContext();

        var ddl = context.Database.GenerateCreateScript();

        Assert.Contains("CREATE TABLE [StaffSkills]", ddl);
        Assert.Contains("CREATE TABLE [StaffSchedules]", ddl);
        Assert.Contains("CREATE UNIQUE INDEX [UX_StaffSkills_StaffUserId_SkillCode_Active] ON [StaffSkills] ([StaffUserId], [SkillCode]) WHERE [IsActive] = 1", ddl);
        Assert.Contains("CREATE INDEX [IX_StaffSchedules_StaffUserId_StartTimeUtc_EndTimeUtc_Active] ON [StaffSchedules] ([StaffUserId], [StartTimeUtc], [EndTimeUtc]) WHERE [Status] = 'SCHEDULED'", ddl);
        Assert.Contains("CONSTRAINT [CK_StaffSkills_SkillCode] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_StaffSkills_DeactivationState] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_StaffSchedules_ShiftType] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_StaffSchedules_Status] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_StaffSchedules_TimeRange] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_StaffSchedules_BreakRange] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_StaffSchedules_CancellationState] CHECK", ddl);
        Assert.Contains("[RowVersion] rowversion NOT NULL", ddl);
        Assert.DoesNotContain("ON DELETE CASCADE", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ON DELETE SET NULL", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    private static PetCareDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PetCareDbContext>()
            .UseSqlServer(TestConnectionString)
            .Options);

    private static IEntityType GetEntityType(PetCareDbContext context, Type clrType)
    {
        var model = context.GetService<IDesignTimeModel>().Model;
        var entity = model.FindEntityType(clrType);
        Assert.NotNull(entity);
        return entity;
    }

    private static IProperty GetProperty(IEntityType entity, string propertyName)
    {
        var property = entity.FindProperty(propertyName);
        Assert.NotNull(property);
        return property;
    }

    private static ITable GetTable(IEntityType entity)
    {
        var tableName = entity.GetTableName();
        Assert.NotNull(tableName);
        var table = entity.Model.GetRelationalModel().FindTable(tableName, entity.GetSchema());
        Assert.NotNull(table);
        return table;
    }

    private static IColumn GetColumn(IEntityType entity, string propertyName)
    {
        var column = GetTable(entity).FindColumn(propertyName);
        Assert.NotNull(column);
        return column;
    }

    private static ValueConverter GetConverter(PetCareDbContext context, Type clrType, string propertyName)
    {
        var entity = context.Model.FindEntityType(clrType);
        Assert.NotNull(entity);
        var converter = GetProperty(entity, propertyName).GetTypeMapping().Converter;
        Assert.NotNull(converter);
        return converter;
    }
}
