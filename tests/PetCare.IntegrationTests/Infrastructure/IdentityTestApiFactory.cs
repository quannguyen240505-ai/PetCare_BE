using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetCare.API.Entities;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;
using PetCare.IntegrationTests.TestHost;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class IdentityTestApiFactory(params User[] users) : PetCareApiFactory
{
    public TestUserRepository Repository { get; } = new(users);

    public CapturedLogProvider Logs { get; } = new();

    public string IssueToken(User user) => Services.GetRequiredService<JwtTokenService>().CreateAccessToken(user);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserRepository>();
            services.AddSingleton<IUserRepository>(Repository);
            services.AddSingleton<ILoggerProvider>(Logs);

            services.AddControllers()
                .AddApplicationPart(typeof(IdentityTestController).Assembly);
        });
    }
}
