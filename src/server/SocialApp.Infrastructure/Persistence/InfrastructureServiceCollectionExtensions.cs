using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SocialApp.Infrastructure.Persistence;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructurePersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var provider = NormalizeProvider(configuration["Database:Provider"]);

        string GetRequiredConnectionString()
        {
            var connectionString = configuration.GetConnectionString(provider);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException($"Connection string '{provider}' is missing.");
            }

            return connectionString;
        }

        switch (provider)
        {
            case DatabaseProviders.SqlServer:
                services.AddDbContext<SqlServerApplicationDbContext>(options =>
                    options.UseSqlServer(GetRequiredConnectionString()));
                services.AddScoped<ApplicationDbContext>(providerScope =>
                    providerScope.GetRequiredService<SqlServerApplicationDbContext>());
                break;
            case DatabaseProviders.PostgreSql:
                services.AddDbContext<PostgreSqlApplicationDbContext>(options =>
                    options.UseNpgsql(GetRequiredConnectionString()));
                services.AddScoped<ApplicationDbContext>(providerScope =>
                    providerScope.GetRequiredService<PostgreSqlApplicationDbContext>());
                break;
            case DatabaseProviders.Sqlite:
                services.AddDbContext<SqliteApplicationDbContext>(options =>
                    options.UseSqlite(GetRequiredConnectionString()));
                services.AddScoped<ApplicationDbContext>(providerScope =>
                    providerScope.GetRequiredService<SqliteApplicationDbContext>());
                break;
            default:
                throw new InvalidOperationException($"Unsupported database provider '{provider}'.");
        }

        return services;
    }

    public static string NormalizeProvider(string? provider)
    {
        return provider?.Trim().ToLowerInvariant() switch
        {
            null or "" or "sqlite" => DatabaseProviders.Sqlite,
            "sqlserver" or "mssql" => DatabaseProviders.SqlServer,
            "postgresql" or "postgres" or "npgsql" => DatabaseProviders.PostgreSql,
            _ => throw new InvalidOperationException($"Unsupported database provider '{provider}'.")
        };
    }
}
