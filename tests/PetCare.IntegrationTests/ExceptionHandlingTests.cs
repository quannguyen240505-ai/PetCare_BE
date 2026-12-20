using System.Net;
using System.Text.Json;
using PetCare.IntegrationTests.Infrastructure;
using PetCare.IntegrationTests.TestHost;
using Xunit;

namespace PetCare.IntegrationTests;

public sealed class ExceptionHandlingTests(FoundationTestApiFactory factory)
    : IClassFixture<FoundationTestApiFactory>
{
    [Fact]
    public async Task GetBusinessError_PreservesAppExceptionDetails()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/__tests/foundation/business", TestContext.Current.CancellationToken);

        // Assert
        var body = await ApiResponseAssertions.AssertErrorAsync(
            response,
            HttpStatusCode.Conflict,
            "PET_ALREADY_REGISTERED",
            "The pet is already registered.");

        Assert.Equal(JsonValueKind.Null, body.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task GetUnexpectedError_ReturnsSafeInternalServerError()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/__tests/foundation/unexpected", TestContext.Current.CancellationToken);

        // Assert
        var body = await ApiResponseAssertions.AssertErrorAsync(
            response,
            HttpStatusCode.InternalServerError,
            "INTERNAL_SERVER_ERROR",
            "An unexpected error occurred.");

        Assert.Equal(JsonValueKind.Null, body.GetProperty("errors").ValueKind);

        var json = body.GetRawText();
        Assert.DoesNotContain(FoundationTestController.UnexpectedExceptionMessage, json, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(InvalidOperationException), json, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(FoundationTestController), json, StringComparison.Ordinal);
        Assert.DoesNotContain("stackTrace", json, StringComparison.OrdinalIgnoreCase);
    }
}
