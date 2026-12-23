namespace PetCare.API.Settings;

public sealed class AccountOtpSettings
{
    public string HmacKey { get; init; } = string.Empty;

    public bool HasValidKey(string? jwtKey)
    {
        if (string.IsNullOrWhiteSpace(HmacKey)) return false;
        try
        {
            var key = Convert.FromBase64String(HmacKey);
            return key.Length >= 32 &&
                !string.Equals(HmacKey.Trim(), jwtKey, StringComparison.Ordinal) &&
                (jwtKey is null || !System.Text.Encoding.UTF8.GetBytes(jwtKey)
                    .AsSpan().SequenceEqual(key));
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
