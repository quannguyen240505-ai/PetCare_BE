using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PetCare.API.Common;
using PetCare.API.Data.Seeders;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Repositories.Implementations;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;
using PetCare.API.Services.Interfaces;
using PetCare.API.Settings;

namespace PetCare.API.Extensions;

public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityFoundation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.Issuer) && !string.IsNullOrWhiteSpace(settings.Audience),
                "JwtSettings requires an issuer and audience.")
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.SecretKey) && Encoding.UTF8.GetByteCount(settings.SecretKey) >= 32,
                "JwtSettings:SecretKey must be configured with at least 32 bytes.")
            .Validate(settings => settings.AccessTokenExpirationMinutes > 0 && settings.AccessTokenExpirationMinutes <= int.MaxValue / 60,
                "JwtSettings:AccessTokenExpirationMinutes must be a valid positive value.")
            .ValidateOnStart();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<JwtTokenService>();
        services.AddScoped<AccountJwtBearerEvents>();
        services.AddScoped<DevelopmentUserSeeder>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtSettings>>((options, jwtOptions) =>
            {
                var settings = jwtOptions.Value;

                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.SaveToken = false;
                options.EventsType = typeof(AccountJwtBearerEvents);
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SecretKey)),
                    RequireSignedTokens = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = JwtClaims.Role
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("StaffOrManager", policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(nameof(UserRole.Staff), nameof(UserRole.Manager)));
        });
        services.AddSingleton<IAuthorizationHandler, PasswordChangeAuthorizationHandler>();

        return services;
    }
}
