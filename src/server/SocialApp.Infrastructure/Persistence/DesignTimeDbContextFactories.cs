using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SocialApp.Infrastructure.Persistence;

public class SqliteApplicationDbContextFactory : IDesignTimeDbContextFactory<SqliteApplicationDbContext>
{
    public SqliteApplicationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SqliteApplicationDbContext>();
        optionsBuilder.UseSqlite("Data Source=SocialAppDesign.db");
        return new SqliteApplicationDbContext(optionsBuilder.Options);
    }
}

public class SqlServerApplicationDbContextFactory : IDesignTimeDbContextFactory<SqlServerApplicationDbContext>
{
    public SqlServerApplicationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SqlServerApplicationDbContext>();
        optionsBuilder.UseSqlServer("Server=localhost;Database=SocialAppDesign;Trusted_Connection=True;TrustServerCertificate=True");
        return new SqlServerApplicationDbContext(optionsBuilder.Options);
    }
}

public class PostgreSqlApplicationDbContextFactory : IDesignTimeDbContextFactory<PostgreSqlApplicationDbContext>
{
    public PostgreSqlApplicationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlApplicationDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("SOCIALAPP_DESIGNTIME_POSTGRESQL")
            ?? "Host=localhost;Database=SocialAppDesign;Username=postgres";
        optionsBuilder.UseNpgsql(connectionString);
        return new PostgreSqlApplicationDbContext(optionsBuilder.Options);
    }
}
