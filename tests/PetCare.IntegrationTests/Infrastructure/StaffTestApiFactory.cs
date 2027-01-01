using System.Net.Http.Headers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetCare.API.Entities;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class StaffTestApiFactory : PetCareApiFactory
{
    public StaffTestApiFactory(params User[] users)
    {
        Users = new TestUserRepository(users);
        Skills = new TestStaffSkillRepository(Users);
        Schedules = new TestStaffScheduleRepository(Users);
    }

    public TestUserRepository Users { get; }

    public TestStaffSkillRepository Skills { get; }

    public TestStaffScheduleRepository Schedules { get; }

    public string IssueToken(User user) =>
        Services.GetRequiredService<JwtTokenService>().CreateAccessToken(user);

    public HttpClient CreateAuthenticatedClient(User user)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", IssueToken(user));
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserRepository>();
            services.AddSingleton<IUserRepository>(Users);

            services.RemoveAll<IStaffSkillRepository>();
            services.AddSingleton<IStaffSkillRepository>(Skills);

            services.RemoveAll<IStaffScheduleRepository>();
            services.AddSingleton<IStaffScheduleRepository>(Schedules);
        });
    }
}
