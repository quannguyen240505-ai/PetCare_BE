using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PetCare.IntegrationTests.TestHost;

public sealed class FoundationValidationRequest
{
    [Required]
    public string? PetName { get; init; }

    public FoundationOwner? OwnerDetails { get; init; }

    public List<FoundationPet>? FavoritePets { get; init; }

    [EmailAddress]
    [JsonPropertyName("contact_email")]
    public string? ContactEmail { get; init; }

    [MinLength(3)]
    [RegularExpression("^[A-Z]+$")]
    public string? PetCode { get; init; }
}

public sealed class FoundationOwner
{
    [Required]
    public string? FullName { get; init; }
}

public sealed class FoundationPet
{
    [Required]
    public string? DisplayName { get; init; }

    [Range(1, 20)]
    public int AgeYears { get; init; }
}

public sealed class FoundationSecretRequest
{
    [JsonConverter(typeof(FoundationSecretConverter))]
    public string? SecretValue { get; init; }
}

public sealed class FoundationSecretConverter : JsonConverter<string>
{
    internal const string InternalMessage = "PRIVATE_FOUNDATION_CONVERTER_EXCEPTION";

    public override string? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        throw new JsonException(InternalMessage);
    }

    public override void Write(
        Utf8JsonWriter writer,
        string value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}
