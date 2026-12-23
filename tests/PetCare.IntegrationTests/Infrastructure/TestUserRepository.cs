using PetCare.API.Entities;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class TestUserRepository(params User[] users) : IUserRepository
{
    public List<User> Users { get; } = users.ToList();

    public List<AuditLog> AuditLogs { get; } = [];

    public int SaveChangesCount { get; private set; }

    public string? LastUsernameLookup { get; private set; }

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken, bool trackChanges = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Users.SingleOrDefault(user => user.Id == id));
    }

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken, bool trackChanges = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastUsernameLookup = username;
        return Task.FromResult(Users.SingleOrDefault(user => string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken, bool trackChanges = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Users.SingleOrDefault(user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<User?> GetByGoogleSubjectAsync(string subject, CancellationToken cancellationToken) =>
        Task.FromResult(Users.SingleOrDefault(user => user.GoogleSubject == subject));

    public Task AddAsync(User user, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (user.Id == Guid.Empty)
        {
            user.Id = Guid.NewGuid();
        }

        Users.Add(user);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SaveChangesCount++;
        return Task.CompletedTask;
    }

    public Task SavePasswordChangeAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AuditLogs.Add(auditLog);
        return SaveChangesAsync(cancellationToken);
    }
}
