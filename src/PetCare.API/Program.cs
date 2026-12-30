using PetCare.API.Data.Seeders;
using PetCare.API.Extensions;
using PetCare.API.Middlewares;
using Microsoft.AspNetCore.RateLimiting;
using PetCare.API.Repositories.Implementations;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;

const string seedCommand = "--seed-development";
var seedDevelopment = args.Contains(seedCommand, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(argument => argument != seedCommand).ToArray());

// Đăng ký các dịch vụ nền tảng.
builder.Services.AddControllers()
    .ConfigureApiBehavior();
builder.Services.AddOpenApi();

// Đăng ký Infrastructure và Database.
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddIdentityFoundation(builder.Configuration);
builder.Services.AddScoped<PetCare.API.Repositories.Interfaces.IPetRepository, PetCare.API.Repositories.Implementations.PetRepository>();
builder.Services.AddScoped<PetCare.API.Services.Implementations.PetService>();
builder.Services.AddScoped<PetCare.API.Services.Implementations.PetPhotoService>();
builder.Services.AddSingleton<PetCare.API.Services.Implementations.PetPhotoProcessor>();
builder.Services.AddSingleton<PetCare.API.Services.Interfaces.IPetPhotoStorage, PetCare.API.Services.Implementations.LocalPetPhotoStorage>();
builder.Services.AddScoped<IPetRecordRepository, PetRecordRepository>();
builder.Services.AddScoped<PetRecordService>();
builder.Services.AddSingleton<PetDocumentProcessor>();
builder.Services.AddRateLimiter(options => options.AddConcurrencyLimiter("PetDocumentTransfer", limiter =>
{
    limiter.PermitLimit = 2;
    limiter.QueueLimit = 0;
}));

var app = builder.Build();

if (seedDevelopment)
{
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var seeder = scope.ServiceProvider.GetRequiredService<DevelopmentUserSeeder>();
        var createdCount = await seeder.SeedAsync(app.Lifetime.ApplicationStopping);
        app.Logger.LogInformation("Development user seeding created {CreatedCount} accounts.", createdCount);
    }

    await app.DisposeAsync();
    return;
}

// Xử lý ngoại lệ và HTTP error tập trung.
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseApiErrorResponses();

app.UseHttpsRedirection();

// Tài liệu API chỉ sử dụng trong môi trường Development.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "PetCare API");

        options.RoutePrefix = "swagger";
        options.DocumentTitle = "PetCare API Documentation";
    });
}

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program
{
}
