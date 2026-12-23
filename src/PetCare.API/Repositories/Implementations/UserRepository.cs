using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.API.Entities;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Repositories.Implementations;

public sealed class UserRepository(PetCareDbContext dbContext) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken, bool trackChanges = false) =>
        QueryUsers(trackChanges).SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken, bool trackChanges = false) =>
        QueryUsers(trackChanges).SingleOrDefaultAsync(user => user.Username == username, cancellationToken);

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken, bool trackChanges = false) =>
        QueryUsers(trackChanges).SingleOrDefaultAsync(user => user.Email == email, cancellationToken);

    public Task<User?> GetByGoogleSubjectAsync(string subject, CancellationToken cancellationToken) =>
        dbContext.Users.SingleOrDefaultAsync(user => user.GoogleSubject == subject, cancellationToken);

    public async Task AddAsync(User user, CancellationToken cancellationToken)
    {
        await dbContext.Users.AddAsync(user, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public Task SavePasswordChangeAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        // Lưu tài khoản đang được theo dõi cùng AuditLog trong một transaction của EF Core.
        dbContext.AuditLogs.Add(auditLog);
        return dbContext.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<User> QueryUsers(bool trackChanges) =>
        trackChanges ? dbContext.Users : dbContext.Users.AsNoTracking();
}
