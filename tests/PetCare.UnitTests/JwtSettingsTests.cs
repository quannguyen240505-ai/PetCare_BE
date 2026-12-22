using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PetCare.API.Extensions;
using PetCare.API.Settings;
using Xunit;

namespace PetCare.UnitTests;

public sealed class JwtSettingsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("too-short")]
    public void JwtSettings_RejectsMissingOrShortSecret(string? secret)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JwtSettings:Issuer"] = "PetCare.Tests",
                ["JwtSettings:Audience"] = "PetCare.Tests.Client",
                ["JwtSettings:SecretKey"] = secret
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIdentityFoundation(configuration);
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<JwtSettings>>().Value);
    }
}
