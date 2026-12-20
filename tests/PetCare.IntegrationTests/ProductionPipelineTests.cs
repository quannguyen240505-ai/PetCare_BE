using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.IntegrationTests.Infrastructure;
using Xunit;

namespace PetCare.IntegrationTests;

public sealed class ProductionPipelineTests(PetCareApiFactory factory)
    : IClassFixture<PetCareApiFactory>
{
    [Fact]
    public async Task GetHealth_ReturnsSuccessfulApiResponse()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ApiResponseAssertions.ReadAsync(response);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Equal("PetCare API is running.", body.GetProperty("message").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("errorCode").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("errors").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("traceId").ValueKind);

        var data = body.GetProperty("data");
        Assert.Equal("PetCare.API", data.GetProperty("service").GetString());
        Assert.Equal("Healthy", data.GetProperty("status").GetString());
        Assert.True(data.GetProperty("timestamp").TryGetDateTime(out var timestamp));
        Assert.Equal(DateTimeKind.Utc, timestamp.Kind);
    }

    [Theory]
    [InlineData("/api/nonexistent-foundation-route")]
    [InlineData("/__tests/foundation/status/400")]
    public async Task GetUnknownRoute_ReturnsNotFoundApiResponse(string path)
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        // Assert
        var body = await ApiResponseAssertions.AssertErrorAsync(
            response,
            HttpStatusCode.NotFound,
            "NOT_FOUND",
            "The requested resource was not found.");

        Assert.Equal(JsonValueKind.Null, body.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task PostHealth_ReturnsMethodNotAllowedAndPreservesAllowHeader()
    {
        // Arrange
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/health");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        var body = await ApiResponseAssertions.AssertErrorAsync(
            response,
            HttpStatusCode.MethodNotAllowed,
            "METHOD_NOT_ALLOWED",
            "The HTTP method is not allowed.");

        Assert.Equal(JsonValueKind.Null, body.GetProperty("errors").ValueKind);
        Assert.Contains("GET", response.Content.Headers.Allow);
    }

    [Fact]
    public async Task HttpRequest_RedirectsToHttpsWithoutAddingBody()
    {
        // Arrange
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });

        // Act
        using var response = await client.GetAsync("/api/health?probe=1", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal(new Uri("https://localhost/api/health?probe=1"), response.Headers.Location);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void TestHost_UsesTestConnectionStringAndHasNoDatabaseProvider()
    {
        // Arrange
        using var scope = factory.Services.CreateScope();

        // Act
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<PetCareDbContext>>();

        // Assert
        Assert.Equal(PetCareApiFactory.TestEnvironment, environment.EnvironmentName);
        Assert.Equal(PetCareApiFactory.TestConnectionString, configuration.GetConnectionString("DefaultConnection"));
        Assert.DoesNotContain(options.Extensions, extension => extension.Info.IsDatabaseProvider);
    }
}
