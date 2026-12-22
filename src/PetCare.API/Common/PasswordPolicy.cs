namespace PetCare.API.Common;

public static class PasswordPolicy
{
    public static bool IsValid(string? password) =>
        password is { Length: >= 8 } &&
        password.Any(char.IsUpper) &&
        password.Any(char.IsLower) &&
        password.Any(char.IsDigit) &&
        password.Any(character => char.IsPunctuation(character) || char.IsSymbol(character));
}
