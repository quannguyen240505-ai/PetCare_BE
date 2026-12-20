using PetCare.API.Extensions;
using PetCare.API.Middlewares;

var builder = WebApplication.CreateBuilder(args);

// Đăng ký các dịch vụ nền tảng.
builder.Services.AddControllers()
    .ConfigureApiBehavior();
builder.Services.AddOpenApi();

// Đăng ký Infrastructure và Database.
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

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

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program
{
}
