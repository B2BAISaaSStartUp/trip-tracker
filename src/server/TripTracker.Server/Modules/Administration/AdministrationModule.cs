using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Administration.Application;
using TripTracker.Administration.Contracts;

namespace TripTracker.Administration;

/// <summary>Registers the Administration module: the administrator's panel (FR-21).</summary>
public static class AdministrationModule
{
    /// <summary>
    /// Registers Administration services. The module owns no data, so it reads nothing from
    /// <paramref name="configuration"/> and needs no connection string. The host must also register the Identity
    /// and Trips modules and an <see cref="IStorageStatisticsSource"/>.
    /// </summary>
    public static IServiceCollection AddAdministrationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IAdminService, AdminService>();

        return services;
    }
}
