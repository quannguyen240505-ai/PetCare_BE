using PetCare.API.DTOs.Users;
using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.Repositories.Interfaces;

public interface IAccountRepository
{
    Task<AccountPage> ListAsync(string? search, UserRole? role, UserStatus? status,
        int page, int pageSize, CancellationToken cancellationToken);
    Task<T> WithAccountLockAsync<T>(Guid userId, Func<User?, Task<T>> work, CancellationToken cancellationToken);
    Task<List<AccountToken>> GetRecentTokensAsync(Guid userId, AccountTokenType type, DateTime since, DateTime now, CancellationToken cancellationToken);
    Task AddTokenAsync(AccountToken token, CancellationToken cancellationToken);
    Task SaveAsync(AuditLog? audit, CancellationToken cancellationToken);
}
