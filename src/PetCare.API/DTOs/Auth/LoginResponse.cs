namespace PetCare.API.DTOs.Auth;

public sealed class LoginResponse
{
    public required string AccessToken { get; init; }

    public string TokenType { get; init; } = "Bearer";

    public int ExpiresIn { get; init; }

    public required LoginUserResponse User { get; init; }
}

public sealed record LoginUserResponse(
    Guid Id,
    string Username,
    string FullName,
    string Role,
    bool MustChangePassword);
