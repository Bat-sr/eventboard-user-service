using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace EventBoard.UserService.Tests;

/// <summary>
/// Starts the real app in memory. Settings are process environment variables because minimal hosting reads
/// configuration early, so UseSetting would be applied too late.
/// With TEST_PG_CONNECTION set, every factory gets its own fresh database and migrates it at startup.
/// Without it, the database is an unreachable port (enough for the tests that need no database).
/// </summary>
public class TestAppFactory : WebApplicationFactory<Program>
{
    public TestAppFactory()
    {
        var pg = Environment.GetEnvironmentVariable("TEST_PG_CONNECTION");
        if (!string.IsNullOrWhiteSpace(pg))
        {
            var builder = new NpgsqlConnectionStringBuilder(pg)
            {
                Database = "t_user_" + Guid.NewGuid().ToString("N")
            };
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", builder.ConnectionString);
            Environment.SetEnvironmentVariable("Database__MigrateOnStartup", "true");
        }
        else
        {
            // Port 1 is closed, so the readiness check fails fast.
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection",
                "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=1");
            Environment.SetEnvironmentVariable("Database__MigrateOnStartup", "false");
        }

        Environment.SetEnvironmentVariable("Jwt__PrivateKeyPath", TestKeys.PrivatePath);
        Environment.SetEnvironmentVariable("Jwt__PublicKeyPath", TestKeys.PublicPath);
        Environment.SetEnvironmentVariable("InternalAuth__Key", TestKeys.InternalKey);
        Environment.SetEnvironmentVariable("InternalAuth__ServiceName", "user-service");
        Environment.SetEnvironmentVariable("APP_VERSION", "test");
    }
}
