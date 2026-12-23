using System.Net.Mail;
using Google.Apis.Auth;
using PetCare.API.Exceptions;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class GoogleIdentityVerifier(IConfiguration configuration) : IGoogleIdentityVerifier
{
    public async Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken)
    {
        var audience = configuration["GoogleSignIn:ClientId"]?.Trim();
        if (string.IsNullOrWhiteSpace(audience))
            throw new AppException("Google Sign-In is not configured.", "GOOGLE_SIGN_IN_UNAVAILABLE",
                StatusCodes.Status409Conflict);

        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [audience],
                ExpirationTimeClockTolerance = TimeSpan.Zero
            }).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (InvalidJwtException)
        {
            throw InvalidToken();
        }
        catch (Exception)
        {
            // Provider exceptions can contain raw credential data.
            throw new AppException("Google Sign-In is temporarily unavailable.", "GOOGLE_SIGN_IN_UNAVAILABLE",
                StatusCodes.Status409Conflict);
        }

        if (payload.Issuer is not ("accounts.google.com" or "https://accounts.google.com") ||
            payload.ExpirationTimeSeconds is not { } expires || expires <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() ||
            !payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Subject) || payload.Subject.Length > 255 ||
            string.IsNullOrWhiteSpace(payload.Email) || payload.Email.Length > 256 ||
            !MailAddress.TryCreate(payload.Email, out var address) || address.Address != payload.Email)
            throw InvalidToken();

        // A third-party mailbox can change owners after Google verified it.
        if (!address.Host.Equals("gmail.com", StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(payload.HostedDomain))
            throw new AppException("Use a Gmail or Google Workspace account.", "GOOGLE_EMAIL_NOT_AUTHORITATIVE");

        return new GoogleIdentity(payload.Subject, payload.Email, payload.Name);
    }

    private static AppException InvalidToken() => new(
        "Google ID token is invalid.", "INVALID_GOOGLE_TOKEN", StatusCodes.Status401Unauthorized);
}
