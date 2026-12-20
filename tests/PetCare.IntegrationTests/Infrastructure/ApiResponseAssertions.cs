using System.Net;
using System.Text.Json;
using Xunit;

namespace PetCare.IntegrationTests.Infrastructure;

internal static class ApiResponseAssertions
{
    internal static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);

        var body = document.RootElement;
        Assert.Equal(JsonValueKind.Object, body.ValueKind);
        Assert.Equal(
            new[] { "data", "errorCode", "errors", "message", "success", "traceId" },
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));

        return body.Clone();
    }

    internal static async Task<JsonElement> AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode statusCode,
        string errorCode,
        string message)
    {
        Assert.Equal(statusCode, response.StatusCode);

        var body = await ReadAsync(response);

        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal(message, body.GetProperty("message").GetString());
        Assert.Equal(errorCode, body.GetProperty("errorCode").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("data").ValueKind);

        var traceId = body.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));
        Assert.Equal(Assert.Single(response.Headers.GetValues(TraceIdStartupFilter.HeaderName)), traceId);

        return body;
    }
}
