using Microsoft.AspNetCore.TestHost;
using PetCare.IntegrationTests.TestHost;

namespace PetCare.IntegrationTests.Infrastructure;

public sealed class FoundationTestApiFactory : PetCareApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(FoundationTestController).Assembly);
        });
    }
}
