using System.Net;
using System.Text.Json;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests;

public sealed class ResponsePreservationTests(FoundationTestApiFactory factory)
    : IClassFixture<FoundationTestApiFactory>
{
    [Fact]
    public async Task GetExistingJsonError_PreservesResponseBody()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/__tests/foundation/error-body", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);

        var body = document.RootElement;
        Assert.Equal("controller", body.GetProperty("source").GetString());
        Assert.Equal("Original body.", body.GetProperty("detail").GetString());
        Assert.Equal(
            new[] { "detail", "source" },
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task GetExistingTextError_PreservesResponseBodyAndContentType()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/__tests/foundation/error-text", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Original plain text body.", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetStartedError_PreservesOriginalResponse()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/__tests/foundation/started", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((HttpStatusCode)418, response.StatusCode);
        Assert.Equal("Response started.", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(204)]
    public async Task GetEmptySuccessfulStatus_PreservesEmptyBody(int statusCode)
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            $"/__tests/foundation/status/{statusCode}",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((HttpStatusCode)statusCode, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetErrorWithExplicitZeroContentLength_PreservesDeclaredEmptyBody()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/__tests/foundation/explicit-empty", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0L, response.Content.Headers.ContentLength);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }
}
