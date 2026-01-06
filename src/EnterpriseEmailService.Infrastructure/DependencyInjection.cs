using EnterpriseEmailService.Infrastructure.Data;
using EnterpriseEmailService.Infrastructure.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseEmailService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // EF Core (Postgres)
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        // Dapper Connection Factory
        services.AddScoped<IDbConnectionFactory, DbConnectionFactory>();

        // MongoDB
        services.AddSingleton<IMongoDbService, MongoDbService>();

        // We will configure MassTransit here or in the host projects (Api/Worker).
        // It's often better to configure MassTransit in the host to allow specific consumers/producers,
        // but we can register the Outbox/EF integration here if we want shared config.
        // For now, let's leave MassTransit config to the host but ensure the DbContext is ready for it.
        
        return services;
    }
}
