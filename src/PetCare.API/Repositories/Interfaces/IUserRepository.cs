using PetCare.API.Entities;

namespace PetCare.API.Repositories.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken, bool trackChanges = false);

    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken, bool trackChanges = false);

    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken, bool trackChanges = false);

    Task<User?> GetByGoogleSubjectAsync(string subject, CancellationToken cancellationToken);
    Task AddAsync(User user, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task SavePasswordChangeAsync(AuditLog auditLog, CancellationToken cancellationToken);
}
