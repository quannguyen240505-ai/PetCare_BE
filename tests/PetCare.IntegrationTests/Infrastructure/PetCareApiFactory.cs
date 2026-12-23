using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetCare.API.Data;

namespace PetCare.IntegrationTests.Infrastructure;

public class PetCareApiFactory : WebApplicationFactory<Program>
{
    internal const string TestEnvironment = "Testing";
    internal const string TestConnectionString =
        "Server=127.0.0.1,1;Database=PetCareFoundationTests;Integrated Security=True;Connect Timeout=1;";
    internal const string TestJwtIssuer = "PetCare.Tests";
    internal const string TestJwtAudience = "PetCare.Tests.Client";
    internal string TestJwtSecret { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    internal string TestOtpSecret { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public PetCareApiFactory()
    {
        ClientOptions.BaseAddress = new Uri("https://localhost");
        ClientOptions.AllowAutoRedirect = false;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment(TestEnvironment);

        // Program đọc connection string trước Build(), nên truyền cấu hình từ lúc khởi động host.
        builder.ConfigureHostConfiguration(configuration =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = TestConnectionString,
                ["JwtSettings:Issuer"] = TestJwtIssuer,
                ["JwtSettings:Audience"] = TestJwtAudience,
                ["JwtSettings:SecretKey"] = TestJwtSecret,
                ["JwtSettings:AccessTokenExpirationMinutes"] = "90",
                ["HTTPS_PORT"] = "443",
                ["AccountOtp:HmacKey"] = TestOtpSecret,
                ["AccountEmail:TimeoutSeconds"] = "30",
                ["AccountEmail:Host"] = "",
                ["GoogleSignIn:ClientId"] = ""
            });
        });

        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Giữ DbContext để HealthController khởi tạo được, loại bỏ cấu hình database provider.
            services.RemoveAll<IDbContextOptionsConfiguration<PetCareDbContext>>();
            services.AddSingleton<IStartupFilter>(new TraceIdStartupFilter());
        });
    }
}
