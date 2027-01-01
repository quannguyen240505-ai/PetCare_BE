using PetCare.API.Repositories.Implementations;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Extensions;

public static class StaffManagementServiceCollectionExtensions
{
    public static IServiceCollection AddStaffManagement(this IServiceCollection services)
    {
        services.AddScoped<IStaffSkillRepository, StaffSkillRepository>();
        services.AddScoped<IStaffScheduleRepository, StaffScheduleRepository>();
        services.AddScoped<IStaffSkillService, StaffSkillService>();
        services.AddScoped<IStaffScheduleService, StaffScheduleService>();

        return services;
    }
}
