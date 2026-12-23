namespace PetCare.API.Services.Interfaces;

public interface IAccountEmailSender
{
    void EnsureAvailable();
    Task SendPasswordResetAsync(string email, string code, CancellationToken cancellationToken);
    Task SendVerificationAsync(string email, string code, CancellationToken cancellationToken);
}
