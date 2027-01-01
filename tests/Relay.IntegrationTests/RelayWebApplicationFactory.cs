using Relay.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Relay.IntegrationTests;

public sealed class RelayWebApplicationFactory : WebApplicationFactory<Program>
{
    public string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("RELAY_TEST_CONNECTION")
        ?? "Server=.\\SQLEXPRESS;Database=RelayTestDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // UseSetting ensures configuration is available BEFORE Program.cs reads builder.Configuration.
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("Jwt:Issuer", "Relay.Api");
        builder.UseSetting("Jwt:Audience", "Relay.Client");
        builder.UseSetting("Jwt:SecretKey", "INTEGRATION_TEST_SIGNING_KEY_RELAY_32_BYTES_MINIMUM_2027");
        builder.UseSetting("Jwt:RequireHttpsCookie", "false");
        builder.UseSetting("Hangfire:Enabled", "false");
        builder.UseSetting("Hangfire:EnableDashboard", "false");
        builder.UseSetting("Caching:RedisConnectionString", "");

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<RelayDbContext>));
            if (descriptor is not null)
                services.Remove(descriptor);

            services.AddDbContext<RelayDbContext>(options =>
                options.UseSqlServer(ConnectionString, sql =>
                    sql.MigrationsAssembly(typeof(RelayDbContext).Assembly.FullName)));
        });
    }
}
