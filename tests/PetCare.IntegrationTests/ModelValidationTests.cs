using System.Net;
using System.Text;
using System.Text.Json;
using PetCare.IntegrationTests.Infrastructure;
using PetCare.IntegrationTests.TestHost;
using Xunit;

namespace PetCare.IntegrationTests;

public sealed class ModelValidationTests(FoundationTestApiFactory factory)
    : IClassFixture<FoundationTestApiFactory>
{
    private const string ValidationPath = "/__tests/foundation/validate";

    [Theory]
    [InlineData("application/json")]
    [InlineData("application/problem+json")]
    public async Task PostMissingRequiredField_ReturnsCamelCaseValidationError(string accept)
    {
        // Arrange
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, ValidationPath)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.ParseAdd(accept);

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        Assert.Equal("petName", Assert.Single(errors.EnumerateObject()).Name);
    }

    [Fact]
    public async Task PostInvalidNestedObjectsAndCollection_PreservesFieldPaths()
    {
        // Arrange
        using var client = factory.CreateClient();
        const string json = """
            {
                "petName": "Cooper",
                "ownerDetails": {},
                "favoritePets": [
                    { "displayName": "Buddy", "ageYears": 2 },
                    { "ageYears": 0 }
                ]
            }
            """;
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        Assert.Equal(
            new[] { "favoritePets[1].ageYears", "favoritePets[1].displayName", "ownerDetails.fullName" },
            errors.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task PostInvalidCustomJsonProperty_ReturnsExplicitJsonPropertyName()
    {
        // Arrange
        using var client = factory.CreateClient();
        const string json = """{"petName":"Cooper","contact_email":"not-an-email"}""";
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        Assert.Equal("contact_email", Assert.Single(errors.EnumerateObject()).Name);
    }

    [Fact]
    public async Task PostFieldFailingMultipleRules_ReturnsAllValidationMessages()
    {
        // Arrange
        using var client = factory.CreateClient();
        const string json = """{"petName":"Cooper","petCode":"a"}""";
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        var field = Assert.Single(errors.EnumerateObject());
        Assert.Equal("petCode", field.Name);
        Assert.Equal(2, field.Value.GetArrayLength());
    }

    [Fact]
    public async Task PostWrongNestedJsonType_ReturnsSafeValidationErrorWithJsonPath()
    {
        // Arrange
        using var client = factory.CreateClient();
        const string json = """
            {
                "petName": "Cooper",
                "favoritePets": [{ "displayName": "Buddy", "ageYears": "PRIVATE_FOUNDATION_JSON_VALUE" }]
            }
            """;
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        var messages = errors.GetProperty("$.favoritePets[0].ageYears");
        Assert.Equal("The supplied value is invalid.", Assert.Single(messages.EnumerateArray()).GetString());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"petName\":\"PRIVATE_FOUNDATION_JSON_VALUE\"")]
    [InlineData("{\"petName\":}")]
    public async Task PostMalformedJson_ReturnsSafeValidationError(string json)
    {
        // Arrange
        using var client = factory.CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        Assert.Contains(errors.EnumerateObject(), field => field.Name.StartsWith('$'));
        Assert.Contains(
            errors.EnumerateObject().SelectMany(field => field.Value.EnumerateArray()),
            message => message.GetString() == "The supplied value is invalid.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    public async Task PostEmptyOrNullJson_ReturnsBodyValidationError(string json)
    {
        // Arrange
        using var client = factory.CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        Assert.True(errors.TryGetProperty(string.Empty, out _));
    }

    [Fact]
    public async Task PostJsonWithConverterException_ReturnsSafeValidationError()
    {
        // Arrange
        using var client = factory.CreateClient();
        using var content = new StringContent("""{"secretValue":"invalid"}""", Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(
            "/__tests/foundation/converter", content, TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        var messages = errors.GetProperty("$.secretValue");
        Assert.Equal("The supplied value is invalid.", Assert.Single(messages.EnumerateArray()).GetString());
        Assert.DoesNotContain(FoundationSecretConverter.InternalMessage, errors.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetInvalidQueryParameter_ReturnsValidationError()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            "/__tests/foundation/query?pageSize=abc", TestContext.Current.CancellationToken);

        // Assert
        var errors = await AssertValidationErrorAsync(response);
        Assert.Equal("pageSize", Assert.Single(errors.EnumerateObject()).Name);
    }

    [Fact]
    public async Task PostUnsupportedMediaType_ReturnsUnsupportedMediaTypeApiResponse()
    {
        // Arrange
        using var client = factory.CreateClient();
        using var content = new StringContent("{}", Encoding.UTF8, "text/plain");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        var body = await ApiResponseAssertions.AssertErrorAsync(
            response,
            HttpStatusCode.UnsupportedMediaType,
            "UNSUPPORTED_MEDIA_TYPE",
            "The media type is not supported.");

        Assert.Equal(JsonValueKind.Null, body.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task PostValidRequest_ExecutesControllerAndPreservesSuccessBody()
    {
        // Arrange
        using var client = factory.CreateClient();
        const string json = """
            {
                "petName": "Cooper",
                "ownerDetails": { "fullName": "Sample Owner" },
                "favoritePets": [{ "displayName": "Buddy", "ageYears": 5 }],
                "contact_email": "owner@example.test",
                "petCode": "ABC"
            }
            """;
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync(ValidationPath, content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);

        var property = Assert.Single(document.RootElement.EnumerateObject());
        Assert.Equal("accepted", property.Name);
        Assert.True(property.Value.GetBoolean());
    }

    private static async Task<JsonElement> AssertValidationErrorAsync(HttpResponseMessage response)
    {
        var body = await ApiResponseAssertions.AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "VALIDATION_ERROR",
            "One or more validation errors occurred.");

        var errors = body.GetProperty("errors");
        Assert.Equal(JsonValueKind.Object, errors.ValueKind);
        Assert.NotEmpty(errors.EnumerateObject());

        foreach (var field in errors.EnumerateObject())
        {
            Assert.Equal(JsonValueKind.Array, field.Value.ValueKind);
            Assert.NotEmpty(field.Value.EnumerateArray());
            Assert.All(field.Value.EnumerateArray(), message =>
            {
                Assert.Equal(JsonValueKind.String, message.ValueKind);
                Assert.False(string.IsNullOrWhiteSpace(message.GetString()));
            });
        }

        var json = body.GetRawText();
        Assert.DoesNotContain("PRIVATE_FOUNDATION", json, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Text.Json", json, StringComparison.Ordinal);
        Assert.DoesNotContain("BytePositionInLine", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LineNumber", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stackTrace", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(nameof(FoundationValidationRequest), json, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(FoundationSecretConverter), json, StringComparison.Ordinal);

        return errors;
    }
}
