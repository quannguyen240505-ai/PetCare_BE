using PetCare.API.DTOs.Users;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Interfaces;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class TestAccountRepository(TestUserRepository users) : IAccountRepository
{
    private readonly SemaphoreSlim _lock = new(1);
    public List<AccountToken> Tokens { get; } = [];

    public Task<AccountPage> ListAsync(string? search, UserRole? role, UserStatus? status,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var matches = users.Users.Where(user =>
            (role is null || user.Role == role) && (status is null || user.Status == status) &&
            (string.IsNullOrWhiteSpace(search) || user.Username.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                user.FullName.Contains(search, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(user => user.Username).ToArray();
        return Task.FromResult(new AccountPage(matches.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(user => new AccountSummary(user.Id, user.Username, user.FullName,
                user.Role.ToString(), user.Status.ToString(), user.MustChangePassword,
                user.EmailVerifiedAt.HasValue)).ToArray(), page, pageSize, matches.Length));
    }

    public async Task<T> WithAccountLockAsync<T>(Guid userId, Func<User?, Task<T>> work, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try { return await work(await users.GetByIdAsync(userId, cancellationToken)); }
        finally { _lock.Release(); }
    }

    public Task<List<AccountToken>> GetRecentTokensAsync(Guid userId, AccountTokenType type, DateTime since, DateTime now, CancellationToken cancellationToken) =>
        Task.FromResult(Tokens.Where(token => token.UserId == userId && token.TokenType == type &&
            (token.CreatedAt >= since || (token.ExpiresAt > now && token.UsedAt == null && token.RevokedAt == null))).ToList());

    public Task AddTokenAsync(AccountToken token, CancellationToken cancellationToken)
    {
        token.User = users.Users.Single(user => user.Id == token.UserId);
        Tokens.Add(token);
        return Task.CompletedTask;
    }

    public Task SaveAsync(AuditLog? audit, CancellationToken cancellationToken) =>
        audit is null ? users.SaveChangesAsync(cancellationToken) : users.SavePasswordChangeAsync(audit, cancellationToken);
}

internal sealed class TestAccountEmailSender : IAccountEmailSender
{
    public List<(string Email, string Code)> Messages { get; } = [];
    public System.Threading.Channels.Channel<(string Email, string Code)> Resets { get; } =
        System.Threading.Channels.Channel.CreateUnbounded<(string, string)>();
    public string? VerificationFailureCode { get; set; }
    public void EnsureAvailable() { }

    public Task SendPasswordResetAsync(string email, string code, CancellationToken cancellationToken) =>
        Resets.Writer.WriteAsync((email, code), cancellationToken).AsTask();

    public Task SendVerificationAsync(string email, string code, CancellationToken cancellationToken)
    {
        if (VerificationFailureCode is { } codeToReport)
            throw new PetCare.API.Exceptions.AccountEmailException("Delivery failed.", codeToReport);
        Messages.Add((email, code));
        return Task.CompletedTask;
    }
}
