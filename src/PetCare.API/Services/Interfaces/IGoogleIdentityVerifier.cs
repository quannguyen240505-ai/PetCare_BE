namespace PetCare.API.Services.Interfaces;

public sealed record GoogleIdentity(string Subject, string Email, string? Name);

public interface IGoogleIdentityVerifier
{
    Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken);
}
