using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.API.DTOs.Users;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Repositories.Implementations;

public sealed class AccountRepository(PetCareDbContext db) : IAccountRepository
{
    public async Task<AccountPage> ListAsync(string? search, UserRole? role, UserStatus? status,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(user => user.Username.Contains(search) || user.FullName.Contains(search));
        }

        if (role is not null) query = query.Where(user => user.Role == role);
        if (status is not null) query = query.Where(user => user.Status == status);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(user => user.Username).ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(user => new
            {
                user.Id, user.Username, user.FullName, user.Role, user.Status,
                user.MustChangePassword, user.EmailVerifiedAt
            })
            .ToListAsync(cancellationToken);
        return new AccountPage(rows.Select(user => new AccountSummary(user.Id, user.Username,
            user.FullName, user.Role.ToString(), user.Status.ToString(), user.MustChangePassword,
            user.EmailVerifiedAt.HasValue)).ToArray(), page, pageSize, total);
    }

    public async Task<T> WithAccountLockAsync<T>(
        Guid userId, Func<User?, Task<T>> work, CancellationToken cancellationToken)
    {
        // Serialize token reads and writes for this user across application instances.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await db.Users
            .FromSqlInterpolated($"SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}")
            .SingleOrDefaultAsync(cancellationToken);
        var result = await work(user);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public Task<List<AccountToken>> GetRecentTokensAsync(Guid userId, AccountTokenType type, DateTime since, DateTime now,
        CancellationToken cancellationToken) => db.AccountTokens.Where(token =>
            token.UserId == userId && token.TokenType == type &&
            (token.CreatedAt >= since || (token.ExpiresAt > now && token.UsedAt == null && token.RevokedAt == null)))
            .ToListAsync(cancellationToken);

    public async Task AddTokenAsync(AccountToken token, CancellationToken cancellationToken)
    {
        await db.AccountTokens.AddAsync(token, cancellationToken);
    }

    public async Task SaveAsync(AuditLog? audit, CancellationToken cancellationToken)
    {
        if (audit is not null) db.AuditLogs.Add(audit);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("The account has changed. Please try again.", "ACCOUNT_CHANGED",
                StatusCodes.Status409Conflict);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new AppException("The username or email is already registered.", "ACCOUNT_ALREADY_EXISTS",
                StatusCodes.Status409Conflict);
        }
    }
}
