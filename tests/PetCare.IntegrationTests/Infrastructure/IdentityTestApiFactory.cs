using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetCare.API.Entities;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;
using PetCare.API.Services.Interfaces;
using PetCare.IntegrationTests.TestHost;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class IdentityTestApiFactory : PetCareApiFactory
{
    public IdentityTestApiFactory(params User[] users)
    {
        Repository = new TestUserRepository(users);
        Accounts = new TestAccountRepository(Repository);
        PetRecords = new TestPetRecordRepository(Pets);
    }

    public TestUserRepository Repository { get; }
    public TestAccountRepository Accounts { get; }
    public TestPetRepository Pets { get; } = new();
    public TestPetRecordRepository PetRecords { get; }
    public TestAccountEmailSender Email { get; } = new();
    public bool UseRealEmailSender { get; init; }
    public IGoogleIdentityVerifier? GoogleVerifier { get; init; }

    public CapturedLogProvider Logs { get; } = new();

    public string IssueToken(User user) => Services.GetRequiredService<JwtTokenService>().CreateAccessToken(user);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserRepository>();
            services.AddSingleton<IUserRepository>(Repository);
            services.RemoveAll<IAccountRepository>();
            services.AddSingleton<IAccountRepository>(Accounts);
            services.RemoveAll<IPetRepository>();
            services.AddSingleton<IPetRepository>(Pets);
            services.RemoveAll<IPetRecordRepository>();
            services.AddSingleton<IPetRecordRepository>(PetRecords);
            if (!UseRealEmailSender)
            {
                services.RemoveAll<IAccountEmailSender>();
                services.AddSingleton<IAccountEmailSender>(Email);
            }
            if (GoogleVerifier is not null)
            {
                services.RemoveAll<IGoogleIdentityVerifier>();
                services.AddSingleton(GoogleVerifier);
            }
            services.AddSingleton<ILoggerProvider>(Logs);

            services.AddControllers()
                .AddApplicationPart(typeof(IdentityTestController).Assembly);
        });
    }
}
