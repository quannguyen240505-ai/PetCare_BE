using System.Net;
using System.Text.Json;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests;

public sealed class HttpErrorResponseTests(FoundationTestApiFactory factory)
    : IClassFixture<FoundationTestApiFactory>
{
    [Theory]
    [InlineData(400, "BAD_REQUEST", "Bad request.")]
    [InlineData(401, "UNAUTHORIZED", "Authentication is required.")]
    [InlineData(403, "FORBIDDEN", "Access is forbidden.")]
    [InlineData(404, "NOT_FOUND", "The requested resource was not found.")]
    [InlineData(405, "METHOD_NOT_ALLOWED", "The HTTP method is not allowed.")]
    [InlineData(409, "CONFLICT", "The request conflicts with the current state.")]
    [InlineData(415, "UNSUPPORTED_MEDIA_TYPE", "The media type is not supported.")]
    [InlineData(429, "TOO_MANY_REQUESTS", "Too many requests.")]
    [InlineData(500, "INTERNAL_SERVER_ERROR", "An unexpected error occurred.")]
    [InlineData(503, "SERVICE_UNAVAILABLE", "The service is unavailable.")]
    [InlineData(422, "HTTP_ERROR", "The request failed.")]
    public async Task GetStatusOnlyMvcResult_ReturnsMappedApiResponse(
        int statusCode,
        string errorCode,
        string message)
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            $"/__tests/foundation/status/{statusCode}",
            TestContext.Current.CancellationToken);

        // Assert
        var body = await ApiResponseAssertions.AssertErrorAsync(
            response, (HttpStatusCode)statusCode, errorCode, message);

        Assert.Equal(JsonValueKind.Null, body.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task GetUnauthorizedStatus_PreservesWwwAuthenticateHeader()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/__tests/foundation/status/401", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = Assert.Single(response.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        Assert.Equal("realm=\"foundation-tests\"", challenge.Parameter);
    }

    [Theory]
    [InlineData(429)]
    [InlineData(503)]
    public async Task GetStatusWithRetryAfter_PreservesRetryAfterHeader(int statusCode)
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            $"/__tests/foundation/status/{statusCode}",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((HttpStatusCode)statusCode, response.StatusCode);
        Assert.NotNull(response.Headers.RetryAfter);
        Assert.Equal(TimeSpan.FromSeconds(120), response.Headers.RetryAfter.Delta);
    }
}
