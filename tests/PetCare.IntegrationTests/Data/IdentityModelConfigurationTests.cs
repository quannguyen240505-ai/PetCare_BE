using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.Update;
using PetCare.API.Data;
using PetCare.API.Entities;
using PetCare.API.Enums;
using Xunit;

namespace PetCare.IntegrationTests.Data;

public sealed class IdentityModelConfigurationTests
{
    private const string TestConnectionString =
        "Server=127.0.0.1,1;Database=PetCareIdentityModelTests;Integrated Security=True;Connect Timeout=1;";

    [Theory]
    [InlineData(typeof(User), "Users")]
    [InlineData(typeof(AccountToken), "AccountTokens")]
    [InlineData(typeof(AuditLog), "AuditLogs")]
    public void IdentityTables_HaveExpectedTableAndClientGeneratedGuidPrimaryKey(
        Type clrType,
        string tableName)
    {
        using var context = CreateContext();

        Assert.True(context.Database.IsSqlServer());
        var runtimeEntity = context.Model.FindEntityType(clrType);
        Assert.NotNull(runtimeEntity);
        Assert.Equal(tableName, runtimeEntity.GetTableName());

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
        Assert.Null(id.GetComputedColumnSql());

        Assert.NotNull(table.PrimaryKey);
        Assert.Equal("Id", Assert.Single(table.PrimaryKey.Columns).Name);
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    [Fact]
    public void AddedIdentityEntities_ReceiveClientGeneratedGuidKeys()
    {
        using var context = CreateContext();
        var user = CreateUser();
        var token = new AccountToken
        {
            User = user,
            TokenHash = "sample-token-hash",
            TokenType = AccountTokenType.EmailVerification,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15)
        };
        var auditLog = new AuditLog
        {
            ActorUser = user,
            Action = "USER_CREATED",
            EntityType = nameof(User)
        };

        context.Users.Add(user);
        context.AccountTokens.Add(token);
        context.AuditLogs.Add(auditLog);

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.NotEqual(Guid.Empty, token.Id);
        Assert.NotEqual(Guid.Empty, auditLog.Id);
        Assert.False(context.Entry(user).Property(item => item.Id).IsTemporary);
        Assert.False(context.Entry(token).Property(item => item.Id).IsTemporary);
        Assert.False(context.Entry(auditLog).Property(item => item.Id).IsTemporary);
        Assert.Equal(user.Id, token.UserId);
        Assert.Equal(user.Id, auditLog.ActorUserId);
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    [Theory]
    [InlineData(typeof(User), nameof(User.Id), "uniqueidentifier", null, false)]
    [InlineData(typeof(User), nameof(User.Username), "varchar(50)", 50, false)]
    [InlineData(typeof(User), nameof(User.FullName), "nvarchar(100)", 100, false)]
    [InlineData(typeof(User), nameof(User.Email), "nvarchar(256)", 256, false)]
    [InlineData(typeof(User), nameof(User.PhoneNumber), "varchar(15)", 15, false)]
    [InlineData(typeof(User), nameof(User.Address), "nvarchar(500)", 500, true)]
    [InlineData(typeof(User), nameof(User.PasswordHash), "nvarchar(500)", 500, true)]
    [InlineData(typeof(User), nameof(User.GoogleSubject), "varchar(255)", 255, true)]
    [InlineData(typeof(User), nameof(User.AvatarUrl), "nvarchar(500)", 500, true)]
    [InlineData(typeof(User), nameof(User.EmailVerifiedAt), "datetime2", null, true)]
    [InlineData(typeof(User), nameof(User.Role), "varchar(20)", 20, false)]
    [InlineData(typeof(User), nameof(User.Status), "varchar(20)", 20, false)]
    [InlineData(typeof(User), nameof(User.TokenVersion), "int", null, false)]
    [InlineData(typeof(User), nameof(User.MustChangePassword), "bit", null, false)]
    [InlineData(typeof(User), nameof(User.CreatedByUserId), "uniqueidentifier", null, true)]
    [InlineData(typeof(User), nameof(User.CreatedAt), "datetime2", null, false)]
    [InlineData(typeof(User), nameof(User.UpdatedAt), "datetime2", null, false)]
    [InlineData(typeof(User), nameof(User.LastLoginAt), "datetime2", null, true)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.Id), "uniqueidentifier", null, false)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.UserId), "uniqueidentifier", null, false)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenHash), "varchar(128)", 128, false)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenType), "varchar(30)", 30, false)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TargetEmail), "nvarchar(256)", 256, true)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.ExpiresAt), "datetime2", null, false)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.FailedAttempts), "int", null, false)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.UsedAt), "datetime2", null, true)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.RevokedAt), "datetime2", null, true)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.CreatedAt), "datetime2", null, false)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.Id), "uniqueidentifier", null, false)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.ActorUserId), "uniqueidentifier", null, true)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.Action), "varchar(50)", 50, false)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.EntityType), "varchar(50)", 50, false)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.EntityId), "uniqueidentifier", null, true)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.OldValues), "nvarchar(max)", null, true)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.NewValues), "nvarchar(max)", null, true)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.Description), "nvarchar(1000)", 1000, true)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.CreatedAt), "datetime2", null, false)]
    public void IdentityColumns_MatchSqlServerContract(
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

        Assert.Equal(storeType, property.GetColumnType());
        Assert.Equal(storeType, column.StoreType);
        Assert.Equal(maxLength, property.GetMaxLength());
        Assert.Equal(isNullable, property.IsNullable);
        Assert.Equal(isNullable, column.IsNullable);
    }

    [Theory]
    [InlineData(typeof(User), "UX_Users_Username", true, null, new[] { nameof(User.Username) })]
    [InlineData(typeof(User), "UX_Users_Email", true, null, new[] { nameof(User.Email) })]
    [InlineData(typeof(User), "UX_Users_GoogleSubject", true, "[GoogleSubject] IS NOT NULL",
        new[] { nameof(User.GoogleSubject) })]
    [InlineData(typeof(User), "IX_Users_CreatedByUserId", false, null, new[] { nameof(User.CreatedByUserId) })]
    [InlineData(typeof(AccountToken), "UX_AccountTokens_TokenHash", true, null, new[] { nameof(AccountToken.TokenHash) })]
    [InlineData(typeof(AccountToken), "IX_AccountTokens_UserId_TokenType", false, null,
        new[] { nameof(AccountToken.UserId), nameof(AccountToken.TokenType) })]
    [InlineData(typeof(AccountToken), "IX_AccountTokens_ExpiresAt", false, null, new[] { nameof(AccountToken.ExpiresAt) })]
    [InlineData(typeof(AuditLog), "IX_AuditLogs_ActorUserId_CreatedAt", false, null,
        new[] { nameof(AuditLog.ActorUserId), nameof(AuditLog.CreatedAt) })]
    [InlineData(typeof(AuditLog), "IX_AuditLogs_EntityType_EntityId_CreatedAt", false, null,
        new[] { nameof(AuditLog.EntityType), nameof(AuditLog.EntityId), nameof(AuditLog.CreatedAt) })]
    [InlineData(typeof(AuditLog), "IX_AuditLogs_CreatedAt", false, null, new[] { nameof(AuditLog.CreatedAt) })]
    public void IdentityIndexes_MatchColumnOrderUniquenessAndFilter(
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
        Assert.Equal(isUnique, tableIndex.IsUnique);
        Assert.Equal(filter, index.GetFilter());
        Assert.Equal(filter, tableIndex.Filter);
    }

    [Fact]
    public void UserPhoneNumber_HasNoUniqueIndexOrKey()
    {
        using var context = CreateContext();
        var user = GetEntityType(context, typeof(User));

        Assert.DoesNotContain(user.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(User.PhoneNumber)));
        Assert.DoesNotContain(user.GetKeys(), key =>
            key.Properties.Any(property => property.Name == nameof(User.PhoneNumber)));
    }

    [Theory]
    [InlineData(typeof(User), nameof(User.Username), "Latin1_General_100_CI_AS")]
    [InlineData(typeof(User), nameof(User.Email), "Latin1_General_100_CI_AS")]
    [InlineData(typeof(User), nameof(User.GoogleSubject), "Latin1_General_100_BIN2")]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenHash), "Latin1_General_100_BIN2")]
    public void IdentityIdentifierColumns_HaveExplicitCollations(
        Type clrType,
        string propertyName,
        string collation)
    {
        using var context = CreateContext();
        var entity = GetEntityType(context, clrType);

        Assert.Equal(collation, GetProperty(entity, propertyName).GetCollation());
        Assert.Equal(collation, GetColumn(entity, propertyName).Collation);
        Assert.Null(entity.Model.GetCollation());
    }

    [Theory]
    [InlineData(typeof(User), nameof(User.Role), UserRole.Admin, "Admin")]
    [InlineData(typeof(User), nameof(User.Role), UserRole.Manager, "Manager")]
    [InlineData(typeof(User), nameof(User.Role), UserRole.Staff, "Staff")]
    [InlineData(typeof(User), nameof(User.Role), UserRole.Customer, "Customer")]
    [InlineData(typeof(User), nameof(User.Status), UserStatus.Active, "Active")]
    [InlineData(typeof(User), nameof(User.Status), UserStatus.Locked, "Locked")]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenType), AccountTokenType.EmailVerification, "EmailVerification")]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenType), AccountTokenType.PasswordReset, "PasswordReset")]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenType), AccountTokenType.EmailChange, "EmailChange")]
    public void EnumConverters_RoundTripCanonicalNames(
        Type clrType,
        string propertyName,
        object value,
        string providerValue)
    {
        using var context = CreateContext();
        var converter = GetConverter(context, clrType, propertyName);

        Assert.Equal(typeof(string), converter.ProviderClrType);
        Assert.Equal(providerValue, converter.ConvertToProvider(value));
        Assert.Equal(value, converter.ConvertFromProvider(providerValue));
    }

    [Theory]
    [InlineData(typeof(User), nameof(User.Role), (UserRole)0, "0")]
    [InlineData(typeof(User), nameof(User.Role), (UserRole)99, "99")]
    [InlineData(typeof(User), nameof(User.Status), (UserStatus)0, "0")]
    [InlineData(typeof(User), nameof(User.Status), (UserStatus)99, "99")]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenType), (AccountTokenType)0, "0")]
    [InlineData(typeof(AccountToken), nameof(AccountToken.TokenType), (AccountTokenType)99, "99")]
    public void UndefinedEnumValues_ConvertToNumericStringsForConstraintValidation(
        Type clrType,
        string propertyName,
        object value,
        string providerValue)
    {
        using var context = CreateContext();
        var converter = GetConverter(context, clrType, propertyName);

        Assert.Equal(providerValue, converter.ConvertToProvider(value));
    }

    [Theory]
    [InlineData(typeof(User), "CK_Users_Role",
        "[Role] COLLATE Latin1_General_100_BIN2 IN ('Admin', 'Manager', 'Staff', 'Customer') " +
        "AND DATALENGTH([Role]) = DATALENGTH(RTRIM([Role]))")]
    [InlineData(typeof(User), "CK_Users_Status",
        "[Status] COLLATE Latin1_General_100_BIN2 IN ('Active', 'Locked') " +
        "AND DATALENGTH([Status]) = DATALENGTH(RTRIM([Status]))")]
    [InlineData(typeof(User), "CK_Users_TokenVersion", "[TokenVersion] >= 0")]
    [InlineData(typeof(AccountToken), "CK_AccountTokens_TokenType",
        "[TokenType] COLLATE Latin1_General_100_BIN2 IN ('EmailVerification', 'PasswordReset', 'EmailChange') " +
        "AND DATALENGTH([TokenType]) = DATALENGTH(RTRIM([TokenType]))")]
    [InlineData(typeof(AccountToken), "CK_AccountTokens_ExpiresAt", "[ExpiresAt] > [CreatedAt]")]
    [InlineData(typeof(AccountToken), "CK_AccountTokens_FailedAttempts", "[FailedAttempts] BETWEEN 0 AND 5")]
    public void IdentityCheckConstraints_MatchExpectedSql(
        Type clrType,
        string constraintName,
        string sql)
    {
        using var context = CreateContext();
        var entity = GetEntityType(context, clrType);
        var constraint = Assert.Single(entity.GetCheckConstraints(), item => item.Name == constraintName);
        var tableConstraint = Assert.Single(GetTable(entity).CheckConstraints, item => item.Name == constraintName);

        Assert.Equal(sql, constraint.Sql);
        Assert.Equal(sql, tableConstraint.Sql);
    }

    [Fact]
    public void IdentityDatabaseDefaults_MatchContractAndSentinels()
    {
        using var context = CreateContext();
        var user = GetEntityType(context, typeof(User));

        var propertiesWithDefaults = user.GetProperties()
            .Where(property => property.TryGetDefaultValue(out _) || property.GetDefaultValueSql() is not null)
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal);

        Assert.Equal(
            new[] { nameof(User.MustChangePassword), nameof(User.Status), nameof(User.TokenVersion) },
            propertiesWithDefaults);

        var status = GetProperty(user, nameof(User.Status));
        Assert.Equal(UserStatus.Active, status.GetDefaultValue());
        Assert.Equal(UserStatus.Active, status.Sentinel);
        Assert.Equal(ValueGenerated.OnAdd, status.ValueGenerated);
        Assert.Equal("Active", GetColumn(user, nameof(User.Status)).DefaultValue);

        var tokenVersion = GetProperty(user, nameof(User.TokenVersion));
        Assert.Equal(0, tokenVersion.GetDefaultValue());
        Assert.Equal(0, tokenVersion.Sentinel);
        Assert.Equal(ValueGenerated.OnAdd, tokenVersion.ValueGenerated);
        Assert.Equal(0, GetColumn(user, nameof(User.TokenVersion)).DefaultValue);

        var mustChangePassword = GetProperty(user, nameof(User.MustChangePassword));
        Assert.False(Assert.IsType<bool>(mustChangePassword.GetDefaultValue()));
        Assert.False(Assert.IsType<bool>(mustChangePassword.Sentinel));
        Assert.Equal(ValueGenerated.OnAdd, mustChangePassword.ValueGenerated);
        Assert.False(Assert.IsType<bool>(GetColumn(user, nameof(User.MustChangePassword)).DefaultValue));

        Assert.Equal(ValueGenerated.Never, GetProperty(user, nameof(User.Role)).ValueGenerated);
        Assert.Equal(ValueGenerated.Never, GetProperty(user, nameof(User.EmailVerifiedAt)).ValueGenerated);

        var accountToken = GetEntityType(context, typeof(AccountToken));
        var auditLog = GetEntityType(context, typeof(AuditLog));
        var failedAttempts = GetProperty(accountToken, nameof(AccountToken.FailedAttempts));
        Assert.Equal(0, failedAttempts.GetDefaultValue());
        Assert.Equal(0, failedAttempts.Sentinel);
        Assert.Equal(ValueGenerated.OnAdd, failedAttempts.ValueGenerated);
        Assert.Equal(0, GetColumn(accountToken, nameof(AccountToken.FailedAttempts)).DefaultValue);
        Assert.DoesNotContain(accountToken.GetProperties().Concat(auditLog.GetProperties()),
            property => property != failedAttempts &&
                (property.TryGetDefaultValue(out _) || property.GetDefaultValueSql() is not null));
        Assert.Equal(ValueGenerated.Never, GetProperty(accountToken, nameof(AccountToken.TokenType)).ValueGenerated);
    }

    [Theory]
    [InlineData(UserStatus.Active, 0, false, true, true, true)]
    [InlineData(UserStatus.Locked, 2, true, false, false, false)]
    [InlineData((UserStatus)0, -1, false, false, false, true)]
    [InlineData((UserStatus)99, 0, true, false, true, false)]
    public void AddedUser_UsesDatabaseDefaultsOnlyForSentinelValues(
        UserStatus status,
        int tokenVersion,
        bool mustChangePassword,
        bool useStatusDefault,
        bool useVersionDefault,
        bool usePasswordDefault)
    {
        using var context = CreateContext();
        var user = CreateUser();
        user.Status = status;
        user.TokenVersion = tokenVersion;
        user.MustChangePassword = mustChangePassword;
        context.Users.Add(user);

        // Kiểm tra quyết định sinh giá trị của EF trên change tracker.
        var updateAdapter = context.GetService<IUpdateAdapterFactory>().Create();
        var entry = Assert.Single(updateAdapter.GetEntriesToSave());

        Assert.Equal(useStatusDefault, entry.IsStoreGenerated(GetProperty(entry.EntityType, nameof(User.Status))));
        Assert.Equal(useVersionDefault, entry.IsStoreGenerated(GetProperty(entry.EntityType, nameof(User.TokenVersion))));
        Assert.Equal(usePasswordDefault, entry.IsStoreGenerated(GetProperty(entry.EntityType, nameof(User.MustChangePassword))));
        Assert.False(entry.IsStoreGenerated(GetProperty(entry.EntityType, nameof(User.Role))));
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    [Theory]
    [InlineData(typeof(User), nameof(User.CreatedByUserId), nameof(User.CreatedByUser), nameof(User.CreatedUsers), false)]
    [InlineData(typeof(AccountToken), nameof(AccountToken.UserId), nameof(AccountToken.User), nameof(User.AccountTokens), true)]
    [InlineData(typeof(AuditLog), nameof(AuditLog.ActorUserId), nameof(AuditLog.ActorUser), nameof(User.AuditLogs), false)]
    public void IdentityRelationships_UseExpectedForeignKeysAndNoAction(
        Type clrType,
        string foreignKeyName,
        string referenceNavigation,
        string collectionNavigation,
        bool isRequired)
    {
        using var context = CreateContext();
        var entity = GetEntityType(context, clrType);
        var foreignKey = Assert.Single(entity.GetForeignKeys());
        var foreignKeyProperty = Assert.Single(foreignKey.Properties);

        Assert.Equal(foreignKeyName, foreignKeyProperty.Name);
        Assert.False(foreignKeyProperty.IsShadowProperty());
        Assert.Equal(typeof(User), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(nameof(User.Id), Assert.Single(foreignKey.PrincipalKey.Properties).Name);
        Assert.Equal(referenceNavigation, foreignKey.DependentToPrincipal?.Name);
        Assert.Equal(collectionNavigation, foreignKey.PrincipalToDependent?.Name);
        Assert.Equal(isRequired, foreignKey.IsRequired);
        Assert.False(foreignKey.IsUnique);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);

        var constraint = Assert.Single(GetTable(entity).ForeignKeyConstraints);
        Assert.Equal("Users", constraint.PrincipalTable.Name);
        Assert.Equal(foreignKeyName, Assert.Single(constraint.Columns).Name);
        Assert.Equal(nameof(User.Id), Assert.Single(constraint.PrincipalColumns).Name);
        Assert.Equal(ReferentialAction.NoAction, constraint.OnDeleteAction);
    }

    [Fact]
    public void AuditLogEntityId_IsLogicalReferenceWithoutForeignKey()
    {
        using var context = CreateContext();
        var auditLog = GetEntityType(context, typeof(AuditLog));

        Assert.DoesNotContain(auditLog.GetForeignKeys().SelectMany(key => key.Properties),
            property => property.Name == nameof(AuditLog.EntityId));
    }

    [Theory]
    [InlineData(typeof(User), nameof(User.EmailVerifiedAt))]
    [InlineData(typeof(User), nameof(User.CreatedAt))]
    [InlineData(typeof(User), nameof(User.UpdatedAt))]
    [InlineData(typeof(User), nameof(User.LastLoginAt))]
    [InlineData(typeof(AccountToken), nameof(AccountToken.ExpiresAt))]
    [InlineData(typeof(AccountToken), nameof(AccountToken.UsedAt))]
    [InlineData(typeof(AccountToken), nameof(AccountToken.RevokedAt))]
    [InlineData(typeof(AccountToken), nameof(AccountToken.CreatedAt))]
    [InlineData(typeof(AuditLog), nameof(AuditLog.CreatedAt))]
    public void TimestampConverters_PreserveUtcTicksAndRejectNonUtcValues(Type clrType, string propertyName)
    {
        using var context = CreateContext();
        var converter = GetConverter(context, clrType, propertyName);
        var utc = new DateTime(2026, 12, 20, 10, 30, 0, DateTimeKind.Utc).AddTicks(1234567);

        var providerValue = Assert.IsType<DateTime>(converter.ConvertToProvider(utc));
        Assert.Equal(utc.Ticks, providerValue.Ticks);
        Assert.Equal(DateTimeKind.Utc, providerValue.Kind);

        var databaseValue = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
        var materializedValue = Assert.IsType<DateTime>(converter.ConvertFromProvider(databaseValue));
        Assert.Equal(utc.Ticks, materializedValue.Ticks);
        Assert.Equal(DateTimeKind.Utc, materializedValue.Kind);

        Assert.Throws<ArgumentException>(() => converter.ConvertToProvider(databaseValue));
        Assert.Throws<ArgumentException>(() => converter.ConvertToProvider(DateTime.SpecifyKind(utc, DateTimeKind.Local)));
    }

    [Theory]
    [InlineData(typeof(User), nameof(User.EmailVerifiedAt))]
    [InlineData(typeof(User), nameof(User.LastLoginAt))]
    [InlineData(typeof(AccountToken), nameof(AccountToken.UsedAt))]
    [InlineData(typeof(AccountToken), nameof(AccountToken.RevokedAt))]
    public void NullableTimestampConverters_PreserveNullInBothDirections(Type clrType, string propertyName)
    {
        using var context = CreateContext();
        var converter = GetConverter(context, clrType, propertyName);

        Assert.Null(converter.ConvertToProvider(null));
        Assert.Null(converter.ConvertFromProvider(null));
    }

    [Fact]
    public void SqlServerProvider_GeneratesIdentityDdlWithConstraintsAndClientGuidKeys()
    {
        using var context = CreateContext();

        var ddl = context.Database.GenerateCreateScript();
        TestContext.Current.TestOutputHelper?.WriteLine(ddl);

        Assert.Contains("CREATE TABLE [Users]", ddl);
        Assert.Contains("CREATE TABLE [AccountTokens]", ddl);
        Assert.Contains("CREATE TABLE [AuditLogs]", ddl);
        Assert.Contains("CREATE UNIQUE INDEX [UX_Users_GoogleSubject] ON [Users] ([GoogleSubject]) WHERE [GoogleSubject] IS NOT NULL", ddl);
        Assert.Contains("CONSTRAINT [CK_Users_Role] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_Users_Status] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_Users_TokenVersion] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_AccountTokens_TokenType] CHECK", ddl);
        Assert.Contains("CONSTRAINT [CK_AccountTokens_ExpiresAt] CHECK", ddl);
        Assert.Contains("CONSTRAINT [FK_Users_Users_CreatedByUserId] FOREIGN KEY", ddl);
        Assert.Contains("CONSTRAINT [FK_AccountTokens_Users_UserId] FOREIGN KEY", ddl);
        Assert.Contains("CONSTRAINT [FK_AuditLogs_Users_ActorUserId] FOREIGN KEY", ddl);
        Assert.Contains("[Status] varchar(20) NOT NULL DEFAULT 'Active'", ddl);
        Assert.Contains("[TokenVersion] int NOT NULL DEFAULT 0", ddl);
        Assert.Contains("[MustChangePassword] bit NOT NULL DEFAULT CAST(0 AS bit)", ddl);
        Assert.DoesNotContain("IDENTITY(", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NEWID()", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NEWSEQUENTIALID()", ddl, StringComparison.OrdinalIgnoreCase);
        foreach (var table in new[] { "Users", "AccountTokens", "AuditLogs" })
        {
            var start = ddl.IndexOf($"CREATE TABLE [{table}]", StringComparison.Ordinal);
            var end = ddl.IndexOf("\nGO", start, StringComparison.Ordinal);
            var identityTableDdl = ddl[start..end];
            Assert.DoesNotContain("ON DELETE CASCADE", identityTableDdl, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("ON DELETE SET NULL", identityTableDdl, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    private static PetCareDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PetCareDbContext>()
            .UseSqlServer(TestConnectionString)
            .Options);

    private static IEntityType GetEntityType(PetCareDbContext context, Type clrType)
    {
        // Design-time model chứa đầy đủ collation, filter và check constraints.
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

    private static User CreateUser() => new()
    {
        Username = "customer",
        FullName = "Test Customer",
        Email = "customer@example.test",
        PhoneNumber = "0900000000"
    };
}
